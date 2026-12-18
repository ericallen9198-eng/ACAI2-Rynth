using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using ACAI2.Protocol;

namespace ACAI2.Rynth.Core.Keyfer;

// One lifetime per verified login. No native game calls occur in this class's workers.
public sealed class KeyferSession : IDisposable
{
    private readonly SessionLease lease;
    private readonly KeyferSettings settings;
    private readonly KeyferConversation conversation;
    private readonly CancellationTokenSource stop;
    private readonly ReadOnlyBridgeClient registration;
    private readonly ConcurrentQueue<(string Raw,DateTime Utc)> incoming=new();
    private int queued,disposed,ready;
    private readonly FileStream ownership;
    private readonly Task connection;
    public Task Shutdown { get; private set; }=Task.CompletedTask;
    private TelemetryFrame? perception;
    public void UpdatePerception(TelemetryFrame frame){if(frame.Session==lease&&!lease.Token.IsCancellationRequested)Volatile.Write(ref perception,frame);}
    private string? chestControlJson;
    private DateTime nextChestStart,chestControlAt;
    private string connectionStatus="Registering with Bridge";
    public bool Ready=>Volatile.Read(ref ready)!=0&&!stop.IsCancellationRequested;
    public string Status=>connectionStatus+" | queued "+Volatile.Read(ref queued);
    public KeyferSession(KeyferSettings settings,SessionLease lease)
    {
        var original=settings;
        settings=new KeyferJson().Deserialize<KeyferSettings>(new KeyferJson().Serialize(original));
        settings.DataRoot=original.DataRoot;settings.HandlerFactory=original.HandlerFactory;settings.Clock=original.Clock;
        settings.Validate();if(!settings.Matches(lease.Identity))throw new InvalidOperationException("Keyfer identity is not enabled.");
        this.settings=settings;this.lease=lease;
        string guards=Path.Combine(settings.DataRoot,"KeyferLocks");Directory.CreateDirectory(guards);
        string key=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(lease.Identity.RuntimeId.ToUpperInvariant())));
        ownership=new FileStream(Path.Combine(guards,key+".lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        stop=CancellationTokenSource.CreateLinkedTokenSource(lease.Token);
        settings.SessionToken=stop.Token;settings.InstanceId=lease.InstanceId;
        conversation=new(settings);
        registration=new(new PilotSettings {BridgeEnabled=true,BridgeUrl=settings.bridgeUrl},settings.HandlerFactory?.Invoke());
        connection=Task.Run(ConnectAsync);
    }
    private async Task ConnectAsync()
    {
        try
        {
            while(!stop.IsCancellationRequested)
            {
                try
                {
                    var snapshot=Volatile.Read(ref perception)?.Snapshot;
                    var frame=new TelemetryFrame(lease,new(lease.InstanceId,lease.Identity,lease.StartedUtc,DateTime.UtcNow,0,0,0,snapshot?.Objects??[],[]));
                    await registration.SendAsync(frame,stop.Token);
                    if(!stop.IsCancellationRequested){Volatile.Write(ref ready,1);connectionStatus="Bridge registered";}
                }
                catch(OperationCanceledException) when(stop.IsCancellationRequested){break;}
                catch(Exception ex) {Volatile.Write(ref ready,0);connectionStatus="Bridge unavailable: "+ex.GetType().Name+(ex is MissingMethodException?": "+new string(ex.Message.Where(c=>!char.IsControl(c)).Take(1024).ToArray()):"");}
                await Task.Delay(TimeSpan.FromSeconds(10),stop.Token);
            }
        }
        catch(OperationCanceledException) { }
        finally { registration.Dispose(); }
    }
    // Called from chat callbacks; bounded memory only, no parsing, disk I/O or HTTP.
    public void Capture(string? raw,int nativeType,DateTime utc)
    {
        if(stop.IsCancellationRequested||string.IsNullOrWhiteSpace(raw)||raw.Length>4096)return;
        if(Interlocked.Increment(ref queued)>128){Interlocked.Decrement(ref queued);return;}
        incoming.Enqueue((raw.Trim(),utc));
    }
    public void Pump(Action<string> send,Action<string> local,Func<HandoffRequest,string>? handoff=null,Action<string,DateTime>? nativeResult=null,Func<bool>? handoffBusy=null,ItemHandoff? book=null)
    {
        if(!Ready)return;
        for(int i=0;i<8&&incoming.TryDequeue(out var line);i++)
        {
            Interlocked.Decrement(ref queued);
            if(DateTime.UtcNow-line.Utc>TimeSpan.FromSeconds(60))continue;
            nativeResult?.Invoke(line.Raw,line.Utc);
            if(book!=null&&GameChat.Parse(line.Raw) is {} sender&&
                book.DeliveryChat(sender,line.Utc,DateTime.UtcNow,conversation.DeliveryTopic(sender)) is {} response)
            {
                foreach(string reply in GameChat.ReplyCommands(sender.Channel,sender.Speaker,response))send(reply);
                continue;
            }
            if(ItemHandoff.TryRequest(line.Raw,out var gift))
            {
                if(DateTime.UtcNow-line.Utc>TimeSpan.FromSeconds(5))continue;
                conversation.RememberInventoryTopic(gift.Channel,gift.Speaker,gift.Item);
                string result=handoff?.Invoke(gift)??"Native item handoff is unavailable on this client.";
                foreach(string reply in GameChat.ReplyCommands(gift.Channel,gift.Speaker,result))send(reply);
                continue;
            }
            if(ChestControl.TryRequest(line.Raw,out var owner,out var verb))
            {
                if(DateTime.UtcNow-line.Utc>TimeSpan.FromSeconds(5))continue;
                var decision=ChestControl.Decide(verb,DateTime.UtcNow-chestControlAt<TimeSpan.FromSeconds(2)?chestControlJson:null);
                if(verb=="pull keys"&&handoffBusy?.Invoke()==true)decision=(null,"An item handoff is still settling; wait before starting chest pulling.");
                if(verb=="pull keys"&&DateTime.UtcNow<nextChestStart)decision=(null,"A recent start request is still settling; ask for pull status.");
                if(decision.Command!=null)
                {
                    if(!Ready||lease.Token.IsCancellationRequested)continue;
                    send(decision.Command);
                    if(verb=="pull keys")nextChestStart=DateTime.UtcNow.AddSeconds(2);
                }
                foreach(string reply in ACAI2.Protocol.GameChat.ReplyCommands(owner.Channel,owner.Speaker,decision.Reply))send(reply);
                continue;
            }
            conversation.Capture(line.Raw,lease.InstanceId,lease.Identity.Server,lease.Identity.Character,
                book!=null&&GameChat.Parse(line.Raw) is {} source?book.ReceiptFor(source,DateTime.UtcNow):"");
        }
        if(book!=null&&queued==0&&conversation.CanOffer)book.OfferNearby(DateTime.UtcNow,send);
        conversation.Drain(lease.Identity.Server,lease.Identity.Character,lease.InstanceId,command=>
        {
            if(!Ready||!AllowedCommand(command,settings))throw new InvalidOperationException("Keyfer command is unavailable or outside the fixed command catalog.");
            send(command);
        },local);
    }
    public void Appraise(DateTime now,bool idle,Func<CarriedItem,bool> identify)
    {
        if(!Ready||!conversation.Fresh(now))return;
        bool stopped=false;
        if(now>=nextChestStart&&now-chestControlAt<TimeSpan.FromSeconds(2)&&chestControlJson is {Length:>0 and <=32768})
        {
            using var doc=System.Text.Json.JsonDocument.Parse(chestControlJson);
            stopped=!doc.RootElement.GetProperty("chest").GetProperty("running").GetBoolean();
        }
        conversation.Appraiser.Tick(now,idle&&stopped,identify);
    }
    public void ForgetItem(uint id,DateTime now){if(!stop.IsCancellationRequested)conversation.ForgetItem(id,now);}
    public void ForgetItemOrigins(DateTime now){if(!stop.IsCancellationRequested)conversation.ForgetItemOrigins(now);}
    public void ObserveInventory(CarriedItem[] items,DateTime now){if(!stop.IsCancellationRequested)conversation.Inventory(items,now);}
    public void InventoryUnavailable(DateTime now){if(!stop.IsCancellationRequested)conversation.InventoryUnavailable(now);}
    public void ObserveItemOrigin(CarriedItem item,uint sourceId,string source,string location,DateTime now){if(!stop.IsCancellationRequested)conversation.ItemOrigin(item,sourceId,source,location,now);}
    public void ObserveChest(string? json){chestControlJson=json;chestControlAt=DateTime.UtcNow;if(!stop.IsCancellationRequested&&json!=null)conversation.ChestSnapshot(json);}
    public void ObserveChestReceipt(uint id,string name,string chest){if(!stop.IsCancellationRequested)conversation.ChestReceipt(id,name,chest);}
    public string Control(string option)
    {
        if(stop.IsCancellationRequested)return "Keyfer session ended.";
        string server=lease.Identity.Server,character=lease.Identity.Character;
        return option switch {
            "appraise status" or "appraise auto" or "appraise manual" or "appraise on" or "appraise off"=>conversation.Appraiser.Control(option),
            "quiet on"=>conversation.SetQuiet(server,character,true),
            "quiet off"=>conversation.SetQuiet(server,character,false),
            "emotes test"=>conversation.TestGesture(server,character),
            "emotes on"=>conversation.SetEmotes(server,character,true),
            "emotes off"=>conversation.SetEmotes(server,character,false),
            "treasure"=>conversation.TreasureStatus(false),
            "standings"=>conversation.TreasureStatus(true),
            "status"=>conversation.Status(server,character)+" | "+Status,
            _=>"Use /acai2r keyfer [status|reload|quiet on/off|emotes on/off/test|treasure|standings|give status|give clear]."
        };
    }
    public static bool AllowedCommand(string command,KeyferSettings settings)
    {
        if(string.IsNullOrEmpty(command)||command.Length>240||command.Any(char.IsControl))return false;
        if(command.StartsWith("/say ",StringComparison.Ordinal)||command.StartsWith("/a ",StringComparison.Ordinal)||command.StartsWith("/cg ",StringComparison.Ordinal))return true;
        if(Regex.IsMatch(command,@"^/t [\p{L}\p{N} .'\-]+, .+$",RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(50)))return true;
        if(DreamWeaveLeaderboards.Ids.Any(id=>command==DreamWeaveLeaderboards.Command(id)))return true;
        if(new[]{"laugh","cheer","shrug","sad","nod","wave","clap","sigh","think"}.Any(e=>command==ConversationEmotes.Command(e)))return true;
        const string prefix="/b t p 250000 ";
        return command.StartsWith(prefix,StringComparison.Ordinal)&&TreasureReports.PrizeCommand(settings.treasurePrizeCommand,command[prefix.Length..])==command;
    }
    public void Dispose()
    {
        if(Interlocked.Exchange(ref disposed,1)!=0)return;
        stop.Cancel();Volatile.Write(ref ready,0);conversation.Dispose();
        while(incoming.TryDequeue(out _))Interlocked.Decrement(ref queued);
        // Retain ownership until workers complete so reload can't replay an outbox concurrently.
        Shutdown=connection.ContinueWith(_=>{ownership.Dispose();stop.Dispose();},TaskScheduler.Default);
    }
}

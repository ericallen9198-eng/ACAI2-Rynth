using System.Text.Json;
using System.Text.RegularExpressions;
using ACAI2.Protocol;
namespace ACAI2.Rynth.Core.Keyfer;

public sealed record HandoffRequest(string Channel,string Speaker,string Item);
public sealed record HandoffPosition(uint Cell,double X,double Y,double Z)
{
    public static double Distance(HandoffPosition a,HandoffPosition b)
    {
        if(a.Cell==0||b.Cell==0||(a.Cell>>16)!=(b.Cell>>16))return double.PositiveInfinity;
        if((a.Cell&65535)>255||(b.Cell&65535)>255)if(a.Cell!=b.Cell)return double.PositiveInfinity;
        double d=Math.Sqrt(Math.Pow(a.X-b.X,2)+Math.Pow(a.Y-b.Y,2)+Math.Pow(a.Z-b.Z,2));
        return double.IsFinite(d)?d:double.PositiveInfinity;
    }
}
public sealed record HandoffPlayer(uint Id,string Name,HandoffPosition Position);
public sealed record HandoffFrame(string Blocker,HandoffPosition Position,CarriedItem[] Items,HandoffPlayer[] Players,bool RecipientOwnsItem=false);
public interface IItemHandoffNative
{
    HandoffFrame Read(uint itemId=0,uint recipientId=0);
    void Acquire();
    bool HeldAndIdle();
    bool RenewHold();
    bool Give(uint item,uint recipient);
    void Release(bool resume);
}

// Native actions are pump-owned. No Bridge/model text can create a request.
public sealed partial class ItemHandoff
{
    private sealed record Checkpoint(string Server,string Character,string Instance,HandoffRequest Request,CarriedItem Item,uint Recipient,DateTime SentUtc);
    private readonly string path,server,character,instance;
    private readonly IItemHandoffNative native;
    private HandoffRequest? request;
    private CarriedItem? item;
    private uint recipient;
    private HandoffPosition? anchor;
    private DateTime started,sent;
    private bool acquired,issued,ack,blocked;
    private DateTime nextRequest;
    public string Status{get;private set;}="No item handoff pending.";
    public bool Active=>request!=null;
    public ItemHandoff(string root,string server,string character,string instance,IItemHandoffNative native)
    {
        this.server=server;this.character=character;this.instance=instance;this.native=native;
        path=Path.Combine(root,"KeyferInventory",IdentityPaths.SafeSegment(server),IdentityPaths.SafeSegment(character),"handoff-pending.json");
        LoadJobs();
        blocked=File.Exists(path);if(blocked)Status="Previous handoff needs review. No automatic retry; inspect packs before /acai2r keyfer give clear.";
    }
    public static bool TryRequest(string raw,out HandoffRequest request)
    {
        request=null!;var chat=GameChat.Parse(raw);
        if(chat==null||chat.Channel is not ("Tell" or "Allegiance")||!(chat.Speaker.Equals("Toe",StringComparison.OrdinalIgnoreCase)||chat.Speaker.Equals("Samm",StringComparison.OrdinalIgnoreCase)))return false;
        string text=chat.Message.Trim();
        var addressed=Regex.Match(text,@"^Keyfer[ ,]+",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        if(chat.Channel=="Allegiance"&&!addressed.Success)return false;
        if(addressed.Success)text=text[addressed.Length..];
        var match=Regex.Match(text,@"^(?:please\s+)?(?:give|hand)\s+me\s+(?:the\s+)?(.+?)(?:\s+please)?[.!?]?\s*$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        if(!match.Success)return false;
        string name=match.Groups[1].Value.Trim().Trim('"');
        if(!CarriedInventoryLedger.Text(name,160)||name.Contains(';')||name.Contains('/')||name.Contains('\\'))return false;
        request=new(chat.Channel,chat.Speaker,name);return true;
    }
    public string Begin(HandoffRequest incoming,DateTime now)=>BeginCore(incoming,now,null,0);
    private string BeginCore(HandoffRequest incoming,DateTime now,Job? delivery,uint expected)
    {
        if(incoming.Channel is not ("Tell" or "Allegiance")||!(delivery==null?Owner(incoming.Speaker):delivery.State=="sending"&&Owner(delivery.Owner)&&expected!=0&&delivery.To.Equals(incoming.Speaker,StringComparison.OrdinalIgnoreCase))||!CarriedInventoryLedger.Text(incoming.Item,160))return "That handoff request is not authorized.";
        if(unavailable)return "My delivery book needs review.";
        if(blocked||Active)return Status;
        if(now<nextRequest)return "Let the last handoff settle before asking again.";
        nextRequest=now.AddSeconds(5);
        try
        {
            var frame=native.Read();
            if(frame.Blocker.Length>0)return frame.Blocker;
            var matches=frame.Items.Where(x=>(delivery==null||delivery.Same(x,instance))&&x.Name.Equals(incoming.Item,StringComparison.OrdinalIgnoreCase)).ToArray();
            if(matches.Length!=1)return matches.Length==0?"I couldn't find that exact item in my current packs.":"I have more than one with that name. I need a unique exact name; please handle this one manually.";
            var chosen=matches[0];
            if(delivery==null&&jobs.Any(x=>x.Reserved&&x.Id==chosen.Id))return "That item is reserved.";
            if(!CarriedInventoryLedger.Valid(chosen)||chosen.Equipped||(chosen.ItemType&512)!=0)return "I won't hand over equipped items or containers.";
            // One explicitly requested object, never a whole stack or unknown quantity.
            // Weapon/armor/clothing/jewelry types are intrinsically single objects.
            bool single=(chosen.ItemType&(1u|2u|4u|8u|256u|32768u))!=0;
            if(chosen.Count!=1||chosen.Stackable==true||!single&&(!chosen.QuantityKnown||chosen.Stackable!=false))return "This handoff supports a single item, not stacks or unknown quantities.";
            var people=frame.Players.Where(p=>p.Id!=0&&p.Name.Equals(incoming.Speaker,StringComparison.OrdinalIgnoreCase)).ToArray();
            if(people.Length!=1||expected!=0&&people[0].Id!=expected||HandoffPosition.Distance(frame.Position,people[0].Position)>2.75)return "Come within 3 yards of me and ask again; I only hand it to the actual requester.";
            request=incoming;item=chosen;recipient=people[0].Id;anchor=frame.Position;started=now;issued=ack=false;
            native.Acquire();acquired=true;Status="Waiting for actions to settle before handing over "+chosen.Name+".";
            return Status;
        }
        catch{request=null;item=null;anchor=null;try{native.Release(false);}catch{}return Status="I couldn't safely prepare that handoff. No item was sent.";}
    }
    public void ObserveNative(string raw,DateTime received)
    {
        if(!issued||request==null||item==null||received<sent||received-sent>TimeSpan.FromSeconds(20)||GameChat.Parse(raw)!=null)return;
        // Anchored server result; quoted player text and name-only matches are not acknowledgments.
        ack|=Regex.IsMatch(raw,@"^You give "+Regex.Escape(request.Speaker)+@" (?:1 )?"+Regex.Escape(item.Name)+@"\.$",RegexOptions.CultureInvariant);
    }
    public (HandoffRequest Request,string Reply)? Tick(DateTime now)
    {
        if(request==null||item==null)return null;
        try
        {
            var frame=native.Read(item.Id,recipient);
            if(frame.Blocker.Length>0)return Finish(frame.Blocker,issued,false);
            if(issued&&(ack||frame.RecipientOwnsItem)&&!frame.Items.Any(x=>x.Id==item.Id))return Finish("Handed you the "+item.Name+".",false,true);
            // A native give may take a short approach step. It is not a route runner.
            if(HandoffPosition.Distance(anchor!,frame.Position)>(issued?3:.5))return Finish("I moved beyond the handoff area; check the item before asking again.",issued,false);
            if(!issued)
            {
                if(now-started>TimeSpan.FromSeconds(10))return Finish("Actions didn't settle in time. No item was sent.",false,true);
                var people=frame.Players.Where(p=>p.Id==recipient&&p.Name.Equals(request.Speaker,StringComparison.OrdinalIgnoreCase)).ToArray();
                if(people.Length!=1||HandoffPosition.Distance(frame.Position,people[0].Position)>2.75)return Finish("You moved out of handoff range. No item was sent.",false,true);
                if(!frame.Items.Any(x=>x.Id==item.Id&&x.Template==item.Template&&x.Created==item.Created&&x.Name==item.Name&&!x.Equipped&&x.Count==1&&x.Stackable!=true))return Finish("The requested item changed or left my packs. No item was sent.",false,true);
                if(!native.HeldAndIdle()||now-started<TimeSpan.FromSeconds(1))return null;
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                // Durable checkpoint comes BEFORE the native request, even when its return value is uncertain.
                using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {JsonSerializer.Serialize(file,new Checkpoint(server,character,instance,request,item,recipient,now));file.Flush(true);}
                issued=true;sent=now;Status="Waiting for the native handoff result.";
                if(!native.Give(item.Id,recipient))return Finish("The handoff wasn't confirmed. Check your packs; I won't automatically send it again.",true,false);
                return null;
            }
            if(now-sent>TimeSpan.FromSeconds(15))return Finish("I couldn't confirm the handoff. Check both packs before /acai2r keyfer give clear; I won't retry it.",true,false);
            if(!native.RenewHold())return Finish("The handoff hold was interrupted. Check both packs; no automatic retry.",true,false);
        }
        catch{bool checkpoint=issued||File.Exists(path);return Finish(issued?"Handoff result uncertain. Check both packs; no automatic retry.":"Handoff stopped before dispatch. No item was sent.",checkpoint,false);}
        return null;
    }
    private (HandoffRequest Request,string Reply) Finish(string message,bool unresolved,bool resume)
    {
        var owner=request!;blocked=unresolved;
        if(sending is {} job)
        {
            sending=null;
            try{Save(job,unresolved?"review":issued?"delivered":"held",DateTime.UtcNow);}
            catch{blocked=true;message+=" Delivery record needs local review.";}
        }
        if(!unresolved&&issued)try{File.Delete(path);}catch{blocked=true;message+=" Local handoff record needs review.";}
        request=null;item=null;anchor=null;
        if(acquired){acquired=false;try{native.Release(resume&&!blocked);}catch{message+=" RynthAi pause could not be restored.";}}
        Status=message;return(owner,message);
    }
    public string Clear()
    {
        if(Active)return "Wait for the active handoff to settle first.";
        try{File.Delete(path);blocked=false;return Status="Handoff review cleared locally. This does not resend anything or resume a macro.";}
        catch{return "Could not clear the local handoff record; nothing was sent.";}
    }
    public void Stop()
    {if(Active)Finish("Handoff interrupted; review before retrying.",issued,false);}
}

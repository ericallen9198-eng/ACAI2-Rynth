using System.Collections.Concurrent;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using ACAI2.Rynth.MapHunt.Core;
using ACAI2.Rynth.Ui;
using RynthCore.PluginCore;
using RynthCore.PluginSdk;
namespace ACAI2.Rynth.MapHunt.Plugin;

public sealed class MapHuntPlugin:RynthPluginBase
{
    public const string Version="0.3.10";
    internal static readonly ToolbarWindow Toolbar=new("maphunt","MapHunt","\uEDE2",430,415);
    private readonly ToolbarVisibility toolbar=new(Toolbar);
    public override uint MinimumApiVersion=>92;
    private sealed record Request(long Epoch,string Command,MapHuntPreferences? Preferences=null,bool Visible=true,float X=0,float Y=0,string Folder="");
    private readonly ConcurrentQueue<Request> requests=new();
    private readonly ConcurrentQueue<(long Epoch,string Text)> recoveryChat=new();
    private readonly MapHuntPanel panel=new();
    private MapHuntDiagnostics diagnostics=new();
    private MapHuntProfile? profile;
    private NativeMapHuntBot? bot;
    private MapHuntController? controller;
    private MapHuntView view=MapHuntView.Idle;
    private string character="Waiting for login",notice="Log into DreamWeave with RynthAi and RynthNav enabled.",path="";
    private long epoch;
    private uint player;
    private int lifecycle;
    private volatile bool waiting;
    private volatile bool profileReadable=true;
    private bool ready,renderFailed,deferredStop;
    private double nextProbe,nextStep;
    private static double Now=>System.Diagnostics.Stopwatch.GetTimestamp()/(double)System.Diagnostics.Stopwatch.Frequency;
    private string Root=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ACAI2-MapHunt");
    public override int Initialize(){Host.Log("[ACAI2 MapHunt] v"+Version+". Use the treasure chest toolbar icon or /acai2maphunt to open the panel. Stop the old MapHunt Lua script before starting this app.");return 0;}
    public override void OnLoginComplete(){waiting=false;Interlocked.Exchange(ref lifecycle,1);}
    public override void OnLogout(){waiting=true;Interlocked.Exchange(ref lifecycle,1);}
    public override void OnChatBarEnter(string? text,ref int eat)
    {
        string s=(text??"").Trim();const string prefix="/acai2maphunt";
        if(s.Equals("/ra stop",StringComparison.OrdinalIgnoreCase)){Enqueue("native-stop");return;}
        if(!s.Equals(prefix,StringComparison.OrdinalIgnoreCase)&&!s.StartsWith(prefix+" ",StringComparison.OrdinalIgnoreCase))return;
        eat=1;Enqueue(s.Length>prefix.Length?s[(prefix.Length+1)..].Trim().ToLowerInvariant():"show");
    }
    public override void OnChatWindowText(string? text,int type,ref int eat)
    {
        if(text==null||text.Length>384||recoveryChat.Count>=32)return;
        if(text.StartsWith("[RynthAi] Own corpse:",StringComparison.Ordinal)||
            text.StartsWith("[RynthAi] Your corpse is at ",StringComparison.Ordinal)||
            text.StartsWith("[RynthAi] Recover My Corpse:",StringComparison.Ordinal)||
            text=="[RynthAi] You died — macro stopped (Stop Macro On Death is on)."||
            text.Contains("You do not need to recover your corpse",StringComparison.OrdinalIgnoreCase))
            recoveryChat.Enqueue((Volatile.Read(ref epoch),text));
    }
    private void Enqueue(string command)
    {if(requests.Count<32)requests.Enqueue(new(Volatile.Read(ref epoch),command));}
    private void Reset()
    {
        // A Stop click arriving at logout still clears only that old character's intent, without native calls.
        while(requests.TryDequeue(out var r))if(r.Epoch==epoch&&r.Command=="stop"&&profile!=null&&profileReadable){profile.Active=false;profile.Event=null;try{Save();}catch{}}
        toolbar.Reset();
        diagnostics=new MapHuntDiagnostics();
        Interlocked.Increment(ref epoch);controller=null;bot=null;profile=null;player=0;ready=false;deferredStop=false;path="";nextStep=0;nextProbe=0;renderFailed=false;
        Volatile.Write(ref view,MapHuntView.Idle);character="Waiting for login";
    }
    private void Save(){if(profileReadable&&profile!=null&&path.Length>0)profile.Save(path);}
    private void PrepareMeta()
    {
        if(bot==null||profile==null)throw new InvalidOperationException("No character is bound.");
        if(Host.GetPluginInterface("RynthNav","RynthNav.Path",2)==IntPtr.Zero)throw new InvalidOperationException("Rynth Outdoor Hunt needs RynthNav. Enable it before starting MapHunt.");
        string folder=MapHuntWorkflow.Folder(profile.RynthAiFolder,bot.Setting("CurrentMetaPath"),bot.Setting("CurrentNavPath"));
        using var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("MapHunt.App.af")??throw new InvalidDataException("Bundled MapHunt workflow is missing.");
        using var reader=new StreamReader(stream);MapHuntWorkflow.Install(folder,reader.ReadToEnd());
        if(profile.RynthAiFolder!=folder){profile.RynthAiFolder=folder;Save();panel.Load(profile);}
    }
    public override void OnTick()
    {
        if(Interlocked.Exchange(ref lifecycle,0)!=0)Reset();
        if(waiting)return;
        double time=Now;
        if(time>=nextProbe)
        {
            nextProbe=time+1;uint id=Host.GetPlayerId();
            if(id==0||!Host.TryGetWorldName(out string world)||!Host.TryGetObjectName(id,out string name))return;
            if(!world.Equals("DreamWeave",StringComparison.OrdinalIgnoreCase)){notice="This app handles DreamWeave treasure maps. Log into DreamWeave to start.";return;}
            if(player!=id||profile?.Server!=world||profile?.Character!=name)
            {
                Reset();player=id;character=name;
                string key=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(world+"\n"+name)));
                path=Path.Combine(Root,key,"maphunt.json");profileReadable=true;
                try{profile=MapHuntProfile.Load(path,world,name);}
                catch(Exception ex){profileReadable=false;profile=new(){Server=world,Character=name};notice="Saved settings could not be read; existing file preserved. "+ex.Message;}
                panel.Load(profile);bot=new(Host);controller=new(bot,profile,PrepareMeta,Save,RecordDiagnostic);
            }
        }
        if(player!=0&&Host.GetPlayerId()==player&&Host.TryGetPlayerVitals(out uint hp,out uint maxHp,out _,out _,out _,out _)&&maxHp>0)
            controller?.ObserveVitals(hp==0);
        while(recoveryChat.TryDequeue(out var line))if(line.Epoch==epoch)controller?.ObserveRecovery(line.Text,time);
        if(controller!=null&&profileReadable&&!ready&&time>=nextStep&&Host.GetPlayerId()==player&&Host.HasIsPortaling&&!Host.IsPortaling())
        {
            try{nextStep=time+.5;controller.ImportPreferences();ready=true;notice="";if(profile?.Active==true)controller.Begin(time,automatic:true);}
            catch(Exception ex){controller.Fault(ex.Message);Volatile.Write(ref view,controller.View);notice=ex.Message;}
        }
        while(requests.TryDequeue(out var request))
        {
            if(request.Command is "show" or "hide")
            {
                bool open=request.Command=="show";
                if(open)renderFailed=false;
                if(Host.HasSetPanelOpen)toolbar.Request(open);
                else SetPanelVisibility(open);
                continue;
            }
            if(request.Epoch!=epoch||controller==null||profile==null)continue;
            if(request.Command=="export"){ExportDiagnostics();continue;}
            if(request.Command=="status")
            {
                string status=profileReadable?controller.View.Phase+": "+controller.View.Detail:"Saved profile unreadable. Open MapHunt to rebuild it.";
                Host.WriteToChat("[ACAI2 MapHunt] v"+Version+" | "+status,1);
                continue;
            }
            try
            {
                bool safe=Host.GetPlayerId()==player&&Host.HasIsPortaling&&!Host.IsPortaling();
                if(request.Command=="recover-profile")
                {
                    if(!profileReadable&&safe)RecoverProfile();
                    else if(!safe)notice="Wait for login or portal travel to finish, then try again.";
                    continue;
                }
                if(!profileReadable)continue;
                if(!safe&&request.Command is "start" or "preferences"){notice="Wait for login or portal travel to finish, then try again.";continue;}
                if(!safe&&request.Command=="stop"){profile.Active=false;profile.Event=null;deferredStop=true;Save();continue;}
                switch(request.Command)
                {
                    case "native-stop":controller.ObserveManualStop();break;
                    case "start":controller.Begin(time);break;
                    case "stop":controller.Stop();break;
                    case "preferences":controller.Preferences(request.Preferences!);Volatile.Write(ref view,controller.View);break;
                    case "appearance":profile.Visible=request.Visible;profile.X=request.X;profile.Y=request.Y;profile.RynthAiFolder=request.Folder;Save();break;
                }
            }
            catch(Exception ex){controller.Fault(ex.Message);notice=ex.Message;}
        }
        if(Host.HasSetPanelOpen)
            toolbar.Sync((title,mode)=>Host.SetPanelOpen(title,(RynthPanelOpen)mode),SetPanelVisibility);
        if(controller==null||!profileReadable||!ready||time<nextStep)return;
        nextStep=time+.5;
        // Invalid native identity/portal frames must not run an old character's controller.
        if(Host.GetPlayerId()!=player||!Host.HasIsPortaling||Host.IsPortaling())return;
        try
        {
            if(deferredStop){controller.Stop();deferredStop=false;}
            controller.Tick(time);Volatile.Write(ref view,controller.View);
        }
        catch(Exception ex){controller.Fault(ex.Message);Volatile.Write(ref view,controller.View);notice=ex.Message;}
    }
    private void RecoverProfile()
    {
        if(profile==null||bot==null)return;
        var replacement=new MapHuntProfile{Server=profile.Server,Character=profile.Character,Visible=panel.Visible};
        var recovered=new MapHuntController(bot,replacement,PrepareMeta,Save,RecordDiagnostic);
        recovered.ImportPreferences(); // Read per-character RynthAi settings before touching the file.
        string backup=replacement.BackUpAndRebuild(path);
        profile=replacement;
        controller=recovered;
        panel.Load(replacement);
        ready=true;
        profileReadable=true;
        Volatile.Write(ref view,recovered.View);
        notice="Profile rebuilt. Review the settings before starting. Backup: "+Path.GetFileName(backup);
        RecordDiagnostic("Profile rebuilt. Original saved to "+backup);
    }

    private void RecordDiagnostic(string line)
    {
        diagnostics.Add(line);
        Host.Log("[ACAI2 MapHunt] "+line);
    }
    private void ExportDiagnostics()
    {
        try
        {
            string exported=diagnostics.Export(Path.GetDirectoryName(path)!,Version);
            notice="Diagnostics exported to "+exported;
            Host.WriteToChat("[ACAI2 MapHunt] "+notice,1);
        }
        catch(Exception ex){notice="Diagnostics export failed: "+ex.Message;}
    }
    private void SetPanelVisibility(bool open)
    {
        panel.Visible=open;
        if(profile==null||profile.Visible==open)return;
        profile.Visible=open;
        try{Save();}catch(Exception ex){Host.Log("[ACAI2 MapHunt] Could not save panel visibility: "+ex.Message);}
    }
    internal int RenderEmbedded(string? surface,float width,float height)
    {
        if(waiting||renderFailed)return 0;
        return Toolbar.Draw(surface,width,height,()=>DrawPanel(hosted:true));
    }
    public override void OnRender()
    {
        if(renderFailed||Host.HasSetPanelOpen)return;
        DrawPanel(hosted:false);
    }
    private void DrawPanel(bool hosted)
    {
        try
        {
            var snapshot=Volatile.Read(ref view);
            long bound=Volatile.Read(ref epoch);
            panel.Draw(character,snapshot,notice,profileReadable,
                cmd=>{if(requests.Count<32)requests.Enqueue(new(bound,cmd));},
                p=>{if(requests.Count<32)requests.Enqueue(new(bound,"preferences",p));},
                (visible,x,y,folder)=>{if(requests.Count<32)requests.Enqueue(new(bound,"appearance",Visible:visible,X:x,Y:y,Folder:folder));},
                hosted);
        }
        catch(Exception ex)
        {
            renderFailed=true;
            Host.Log("[ACAI2 MapHunt] Panel hidden after rendering error: "+ex.Message);
        }
    }
    public override void Shutdown()
    {
        // Unloading while online clears owned movement; a completed logout never invokes another session's API.
        if(!waiting&&player!=0&&Host.GetPlayerId()==player){try{controller?.Stop();}catch{}}
        Reset();
    }
}

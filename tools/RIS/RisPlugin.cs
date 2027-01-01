using System.Collections.Concurrent;
using System.Numerics;
using RynthCore.PluginCore;
using ImGuiNET;
namespace RynthIntelligence;

public sealed partial class RisPlugin:RynthPluginBase {
    public const string Version="0.17.1";
    sealed record Session(uint Id,string Name){public bool Full=>(Id,Name) is (Frame.Toe,"Toe") or (Frame.Samm,"Samm");}
    sealed record Line(Session Owner,string Text,int Type,DateTime At);
    sealed record Snapshot(Session Owner,Notice[] Events,int Duplicates,int Drops,bool Dead,int Deaths,string Opening,string Leg);
    readonly ConcurrentQueue<Line> inbox=new();
    volatile Session? owner;
    volatile Snapshot? view;
    NetworkGuide guide=new();
    Director director=new(); Opening openings=new(); string opening="";
    int dropped,deaths;
    bool dead;
    long next,nextPosition; string leg="";
    Notice? mapped; Route? hint; volatile bool show=true;
    bool incomingEnabled;
    volatile IncomingFire incoming=new();
    volatile int fire;
    internal void Incoming(ReadOnlySpan<byte> body,bool evade){
        if(incomingEnabled&&owner!=null)incoming.Record(body,Environment.TickCount64,evade);
    }
    Spot LocateAttacker(uint id,string name){
        if(!Host.TryGetObjectPosition(id,out var cell,out var x,out var y,out var z)||
           !Host.TryGetObjectName(id,out var current)||!name.Equals(current,StringComparison.OrdinalIgnoreCase)||
           !Host.TryGetObjectBitfield(id,out var flags)||(flags&(8|16|0x2000))!=16||
           !Host.ObjectIsAttackable(id)||(Host.TryGetObjectInstanceIdProperty(id,44,out var pet)&&pet!=0))return default;
        return new(cell,x,y,z);
    }
    void UpdateFire(Spot here,float w,float z,long now,World? sample){
        try{
            int flags=incoming.Step(new(here,w,z,now),sample,LocateAttacker);
            fire=incomingEnabled?flags:flags&~IncomingFire.Enabled;
        }catch{fire=0;incoming=new();}
    }
    public override int Initialize(){
        try{incomingEnabled=Host.HasServerMessages&&Host.SetServerMessageInterest(ReadOnlySpan<uint>.Empty,new uint[]{0x01B2,0x01B4})==1;}catch{incomingEnabled=false;}
        Host.Log("[RIS] Physical hit and evade stream | "+(incomingEnabled?"on":"unavailable"));
        Host.Log("[RIS] Event Director "+Version+" | /ris arm | /ris cancel");return 0;}
    WorldScan scanner=new();
    volatile Telemetry? telemetry;
    long bridgeRetry,bridgeLog;
    string bridgeState="";
    Totals totals;
    Totals SnapshotTotals(uint id,BowEvidence bow){
        var data=totals;
        data.Xp=-1;
        try{if(Host.HasGetObjectQuadProperty&&Host.TryGetObjectQuadProperty(id,1,out long xp)&&xp>0)data.Xp=xp;}catch{}
        data.Deaths=deaths;data.Arrows=bow.Outcomes;data.Misses=bow.Misses;
        data.Hits=incoming.Hits;data.Evaded=incoming.Evaded;data.Spells=incoming.Spells;
        data.Resists=incoming.Resists;data.RearHits=incoming.RearHits;data.RearEvades=incoming.RearEvades;
        data.LastMob=incoming.LastMob;
        return data;
    }
    long scheduledAt,scheduledUntil;
    bool scheduledArm;
    void Schedule(Session who){
        scheduledAt=scheduledUntil=0;scheduledArm=false;
        if(!who.Full)return;
        var line=Orders.Get(Orders.FileFor(who.Name,"defense-window")).Trim();
        if(line.Split('|') is [var player,var start,var end]&&player==who.Id.ToString()&&
           long.TryParse(start,out long a)&&long.TryParse(end,out long b)&&b>a&&b-a<=1800&&
           b>DateTimeOffset.UtcNow.ToUnixTimeSeconds()){
            scheduledAt=a;scheduledUntil=b;
            Host.Log("[RIS] Scheduled world defense "+DateTimeOffset.FromUnixTimeSeconds(a).LocalDateTime.ToString("HH:mm"));
        }
    }
    void ScheduledDefense(Session who){
        if(scheduledAt==0&&!scheduledArm)return;
        long utc=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if(scheduledArm){
            if(!travel.Armed){scheduledArm=false;return;}
            if(utc>=scheduledUntil){
                scheduledArm=false;
                if(pending==null&&travel.Armed&&!travel.Live&&trial==null)Request(who,"cancel");
            }
            return;
        }
        if(pending?.Op=="cancel"||utc>=scheduledUntil){scheduledAt=0;return;}
        if(utc<scheduledAt||pending!=null||travel.Live||trial!=null||watch!=null||travel.Armed)return;
        scheduledAt=0;
        try{
            var path=Orders.FileFor(who.Name,"defense-window");
            if(!File.Exists(path))return;
            File.Move(path,path+".used",true);
            Request(who,"defend");scheduledArm=true;
        }catch(IOException){Host.Log("[RIS] Schedule unavailable");}
    }
    void Clear(){
        observation=null;daily?.ReleaseCamp();daily=null;
        totals=default;
        incoming=new();fire=0;telemetry?.Dispose();telemetry=null;scanner=new();bridgeRetry=bridgeLog=0;bridgeState="";
        watch=null;avatarHud="";muted=false;avatarQueue.Clear();
        trial=null;trialHud="";defend=false;owner=null;view=null;travel=new();pending=null;engaged=false;message="";inbox.Clear();director=new();guide=new();openings=new();opening="";leg="";nextPosition=0;dead=false;deaths=0;dropped=0;next=0;
    }
    public override void OnLogout(){
        try{if(owner is Session who&&trial is {} t&&Host.GetPlayerId()==who.Id)Release(t,who);}finally{Clear();}
    }
    public override void Shutdown(){
        try{if(owner is Session who&&Host.GetPlayerId()==who.Id)EndTrial(who,"Unloaded");}finally{Clear();}
    }
    public override void OnChatBarEnter(string? text,ref int eat){
        if(owner is not Session who||text==null||eat!=0||dispatching)return;
        var cmd=text.Trim().ToLowerInvariant();
        if(!who.Full){if(cmd is "/ris" or "/ris show" or "/ris hide"){show=cmd!="/ris hide";eat=1;}return;}
        if(cmd.StartsWith("/facet")||cmd.StartsWith("/abilities"))telemetry?.Sync.Command(cmd,Environment.TickCount64);
        if(cmd=="/rnav stop"||cmd.StartsWith("/rnav go ")||cmd.StartsWith("/rnav goto "))daily?.ManualNav();
        if(engaged&&(cmd=="/rnav stop"||cmd.StartsWith("/rnav go ")||cmd.StartsWith("/rnav goto ")))Request(who,"override");
        if(engaged&&cmd=="/ra stop")Request(who,"cancel");
        switch(text.Trim().ToLowerInvariant()){
            case "/ris avatar":case "/ris avatar off":case "/ris avatar auto":
                avatarQueue.Clear();avatarQueue.Enqueue((who,cmd=="/ris avatar"?"manual":cmd[12..]));show=true;eat=1;break;
            case "/ris":case "/ris show":show=true;eat=1;break;
            case "/ris defend":case "/ris join":case "/ris arm":case "/ris cancel":case "/ris go":Request(who,cmd[5..]);eat=1;break;
            case "/ris hide":show=false;eat=1;break;
        }
    }
    public override void OnChatWindowText(string? text,int type,ref int eat){
        var who=owner;
        if(who==null||string.IsNullOrEmpty(text)||text.Length>12000)return;
        incoming.MagicLine(text,Environment.TickCount64);
        if(!who.Full)return;
        if(who.Id==Frame.Toe)telemetry?.Bow.Chat(text,Environment.TickCount64);
        Receipt(text);
        daily?.Hit(text);
        telemetry?.Listen(text,Environment.TickCount64);
        if(text.Length<=512&&avatarQueue.Count<32&&
           (text.TrimStart().StartsWith("[Allegiance",StringComparison.OrdinalIgnoreCase)||
            (watch!=null&&(text.StartsWith("[Fellowship]")||text.StartsWith("You cast ")||text.StartsWith("You receive ")||text.StartsWith("You acquire ")||text.StartsWith("You obtain "))))){
            var cue=AvatarWatch.Signal(text,watch!=null);
            if(cue.Length>0)avatarQueue.Enqueue((who,cue));
        }
        if(!Announcements.Candidate(text.TrimStart())){if(trial!=null&&text.Length<=350)Hit(who,text);return;}
        if(inbox.Count>=64){Interlocked.Increment(ref dropped);return;}
        inbox.Enqueue(new(who,text,type,DateTime.UtcNow));
    }
    public override void OnTick(){
        long now=Environment.TickCount64;
        if(now<next)return;
        next=now+250;
        uint id=Host.GetPlayerId();
        if(owner?.Id!=id){
            if(owner!=null)Clear();
            if(id==0||!Host.TryGetWorldName(out var world)||!string.Equals(world,"DreamWeave",StringComparison.OrdinalIgnoreCase)||
               !Host.TryGetObjectName(id,out string name)|| string.IsNullOrWhiteSpace(name)){next=now+1000;return;}
            owner=new(id,name);Schedule(owner);
        }
        var who=owner;
        if(who==null)return;
        if(!who.Full){
            view??=new(who,[],0,0,false,0,"","");
            try{
                bool good=Host.TryGetPlayerPose(out var cell,out var x,out var y,out var z,out var w,out _,out _,out var q);
                Spot here=good&&Host.HasIsPortaling&&!Host.IsPortaling()&&Host.TryGetPlayerVitals(out var health,out _,out _,out _,out _,out _)&&health>0?new(cell,x,y,z):default;
                var sample=scanner.Step(Host,id,here,now,true);
                UpdateFire(here,w,q,now,sample);
                telemetry??=new Telemetry(0,Frame.Passive);
                telemetry.Publish(new Frame{Flags=fire});
            }catch{fire=0;}
            return;
        }
        bool changed=view==null||view.Drops!=dropped;
        ScheduledDefense(who);
        Control(who,now);
        try{(daily??=new DailyRun(this,who)).Tick(now);}catch(Exception ex){Host.Log("[RIS] Order suspended "+ex.GetType().Name);try{daily?.ReleaseCamp();}finally{daily=null;}}
        bool haveVitals=Host.TryGetPlayerVitals(out var hp,out var max,out var st,out var sm,out var mp,out var mm)&&max>0;
        if(haveVitals&&(hp==0)!=dead){
            dead=hp==0;if(dead)deaths++;changed=true;
        }
        try{AvatarTick(who,now,haveVitals);}catch(Exception ex){EndWatch(who,"Observer error "+ex.GetType().Name);}
        for(int i=0;i<8&&inbox.TryDequeue(out var msg);i++){
            if(!ReferenceEquals(msg.Owner,who))continue;
            foreach(string line in msg.Text.Split('\n',StringSplitOptions.RemoveEmptyEntries).Take(12)){
                try{
                    if(Announcements.Parse(line,msg.At,msg.Type) is Notice n){RecordSignal(n,now);if(director.Add(n)&&n.Phase!=Phase.Review){
                        opening=openings.Observe(n,()=>ActivityReader.Capture(Host));
                        if(!msg.Text.Trim().Contains('\n')&&!msg.Text.Trim().Contains('\r'))Observe(n,line,DateTime.UtcNow,now);
                    }changed=true;}
                }catch(System.Text.RegularExpressions.RegexMatchTimeoutException){dropped++;changed=true;}
            }
        }
        try{ObserveField(who,now);}catch(Exception ex){observation=null;Host.Log("[RIS] Observation paused "+ex.GetType().Name);}
        try{
            Defend(who,now,haveVitals);
            Drive(who,now,haveVitals);
        }catch(Exception ex){
            Host.Log("[RIS] Event error | "+ex.Message);
            EndTrial(who,"Event error | take control");Report();
        }
        if(changed||now>=nextPosition){
            nextPosition=now+1000;
            var current=director.Current(DateTime.UtcNow);
            Pose pose=default;
            if(current is {Terminal:false} && !dead &&
                Host.TryGetPlayerPose(out uint cell,out float x,out float y,out _,out _,out _,out _,out _))
                pose=new(cell,x,y);
            string update=guide.Describe(current,pose,dead);
            if(!dead && Approach.Local(current,pose,out var offset)){
                Pose Locate(uint key)=>Host.TryGetObjectPosition(key,out uint c,out float px,out float py,out _)?new(c,px,py):default;
                update=Approach.Label(pose,offset,ActivityReader.Portals(Host),Locate);
            }
            changed|=leg!=update;
            leg=update;
        }
        if(haveVitals&&now>=bridgeRetry&&ReferenceEquals(who,owner)){
            try{
                bool transit=Host.HasIsPortaling&&Host.IsPortaling();
                bool position=Host.TryGetPlayerPose(out uint loc,out float px,out float py,out float pz,out float qw,out _,out _,out float qz);
                telemetry??=new Telemetry(who.Id);
                if(now>=bridgeLog){
                    var health=telemetry.Sending?"sending":telemetry.Transport;
                    if(health!=bridgeState)Host.Log("[RIS] "+who.Name+" telemetry | "+health);
                    bridgeState=health;bridgeLog=now+5000;
                    if(telemetry.Completion.IsCompleted){telemetry.Dispose();telemetry=new Telemetry(who.Id);}
                }
                telemetry.Sync.Expire(now);
                var worldSample=scanner.Step(Host,who.Id,position&&!transit?new Spot(loc,px,py,pz):default,now,telemetry.Connected);
                UpdateFire(position&&!transit&&!dead?new Spot(loc,px,py,pz):default,qw,qz,now,worldSample);
                telemetry.Publish(new Frame{
                    Player=who.Id,Hp=(int)hp,MaxHp=(int)max,Stamina=(int)st,MaxStamina=(int)sm,Mana=(int)mp,MaxMana=(int)mm,
                    Cell=position&&!transit?loc:0,X=position&&!transit?px:0,Y=position&&!transit?py:0,Z=position&&!transit?pz:0,
                    Flags=fire|(who.Id==Frame.Toe?telemetry.Bow.Flags(position&&!transit&&!dead&&Host.HasGetCurrentCombatMode&&Host.GetCurrentCombatMode()==4,qw,qz,now):0)|(dead?1:0)|(transit?2:0)|(travel.Armed?4:0)|(travel.Live?8:0)|(trial!=null?16:0)|(watch!=null?32:0)
                },worldSample,SnapshotTotals(id,telemetry.Bow));
            }catch(Exception ex){
                bridgeRetry=now+10000;scanner=new();
                Host.Log("[RIS] Telemetry unavailable | "+ex.GetType().Name);
            }
        }
        if(changed)view=new(who,director.History,director.Duplicates,dropped,dead,deaths,opening,leg);
    }
    static readonly Vector4 Mint=new(.22f,.92f,.78f,1),Gold=new(1,.77f,.33f,1),Soft=new(.63f,.73f,.81f,1);
    readonly RynthHud.DashboardStack stack=new();
    bool details;
    public override void OnRender(){
        var snap=view;
        if(!show||snap==null||!ReferenceEquals(owner,snap.Owner))return;
        stack.Prepare(snap.Owner.Name,Host.PanelTextSize("RynthAi",0),true);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding,stack.Radius);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding,stack.Padding);
        ImGui.PushStyleColor(ImGuiCol.WindowBg,new Vector4(.033f,.056f,.078f,.96f));
        ImGui.PushStyleColor(ImGuiCol.Border,new Vector4(.13f,.29f,.34f,1));
        bool visible=ImGui.Begin("RIS Event Director###RIS01",stack.Flags);
        try{
            if(!visible)return;
            stack.BeginBody(false);
            float w=ImGui.GetContentRegionAvail().X;
            if(ImGui.GetFontSize()>w/24f)ImGui.SetWindowFontScale(stack.Scale*w/(24f*ImGui.GetFontSize()));
            DateTime now=DateTime.UtcNow;
            var n=snap.Events.FirstOrDefault(x=>x.Phase!=Phase.Review&&now>=x.At&&now-x.At<TimeSpan.FromMinutes(30));
            RookMark.Header(w,watch!=null?"Avatar":trial is {} currentTrial?(currentTrial.Rewards.Ended?"Rewards":"Defense"):engaged?(defend?"Armed":"Travel"):n==null?"Listening":n.Phase.ToString(),engaged||n!=null?Gold:Soft,Mint,()=>details=!details,()=>show=false,details);
            int evidence=fire;
            int level=IncomingFire.Level(evidence);
            if(level!=0)ImGui.TextColored(level switch{3=>new Vector4(1,.28f,.33f,1),2=>new Vector4(1,.53f,.15f,1),_=>new Vector4(1,.88f,.22f,1)},IncomingFire.Alert(evidence));
            if(IncomingFire.Magic(evidence) is {Length:>0} magic)ImGui.TextColored(Mint,magic);
            if(!snap.Owner.Full){if(details)ImGui.TextWrapped(snap.Owner.Name+" | threats only");return;}
            if(details&&telemetry?.Sync.Status is {Length:>0} sync)ImGui.TextWrapped(sync);
            if(details)ImGui.TextColored(Soft,telemetry?.Connected==true?"Director | connected":"Director | offline");
            if(watch!=null){
                if(details){
                    ImGui.TextWrapped(avatarHud);
                    if(ImGui.SmallButton("End observation"))avatarQueue.Enqueue((snap.Owner,"off"));
                }
                return;
            }
            if(engaged||details||message.Length>0){
                if(message.Length>0)ImGui.TextWrapped(message);
                if(ImGui.SmallButton(engaged?"Cancel":"Travel only"))Request(snap.Owner,engaged?"cancel":"arm");
                if(!engaged){ImGui.SameLine();if(ImGui.SmallButton("Arm defense"))Request(snap.Owner,"defend");}
                if(!engaged&&message.Length>0){ImGui.SameLine();if(ImGui.SmallButton("Dismiss"))Request(snap.Owner,"dismiss");}
            }
            if(n==null&&!details)return;
            ImGui.Separator();
            if(n!=null){
                if(details)ImGui.TextColored(Gold,$"{n.Channel}  /  {(int)(now-n.At).TotalSeconds}s ago");
                ImGui.TextWrapped(n.Objective.Length==0?"Objective pending":n.Objective);
                ImGui.TextColored(Mint,n.Coordinates);ImGui.SameLine();ImGui.TextUnformatted(n.Place);
                if(!ReferenceEquals(mapped,n)){hint=Dereth.Suggest(n);mapped=n;} if(hint?.Hint.Length>0&&(details||snap.Leg==""||hint.Review))ImGui.TextWrapped(hint.Hint);
                if(snap.Leg!=""&&!n.Terminal)ImGui.TextWrapped(snap.Leg);
                if(details&&snap.Opening!="")ImGui.TextWrapped("At announcement | "+snap.Opening);
                if(n.Timing!="")ImGui.TextColored(Soft,"Announced: "+n.Timing);
                if(!string.IsNullOrEmpty(n.Directions))ImGui.TextWrapped(n.Directions);
                if(trial==null&&(details||n.Terminal))ImGui.TextWrapped(n.SpeakToCaptain?"Verify personal receipt after speaking to the Captain.":n.Terminal?"Check shared reward and personal receipt. Keep crate sealed.":
                    n.Phase==Phase.Rally?"Special route. Portal coordinates are only a waypoint.":snap.Dead?"Recovery candidate: Town Network if event still active.":"Plan: arrive, deal damage, hold position.");
            }
            if(!details)return;
            ImGui.TextColored(Soft,snap.Owner.Name+"  /  "+(engaged?(defend?"DEFENSE":"TRAVEL"):"OBSERVE"));
            if(ImGui.CollapsingHeader("Recent signals")){
                foreach(var e in snap.Events.Take(6)){
                    ImGui.TextColored(e.Phase==Phase.Review?Gold:Mint,$"{e.At.ToLocalTime():HH:mm:ss}  {e.Channel} / {e.Phase}  {e.Coordinates}");
                    ImGui.TextWrapped(e.Objective);
                }
            }
            ImGui.Separator();
            ImGui.TextColored(Soft,$"Recent {snap.Events.Length}/64    Repeats {snap.Duplicates}    Dropped {snap.Drops}");
        }finally{ImGui.End();ImGui.PopStyleColor(2);ImGui.PopStyleVar(2);}
    }
}

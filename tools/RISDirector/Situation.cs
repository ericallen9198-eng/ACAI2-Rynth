using System.Diagnostics;
using RynthIntelligence;

sealed partial class StreamState {
    internal volatile Situation.Problem? Issue;
    volatile string context="";
    internal sealed record Scene(Frame F,Nearby[] Objects);
    internal Scene? SceneNow(){
        lock(times){
            if(!online||last.Cell==0||last.Hp<=0||Stopwatch.GetElapsedTime(last.At).TotalSeconds>2||(last.Flags&2)!=0)return null;
            return new(last,world!=null&&Stopwatch.GetElapsedTime(observed).TotalSeconds<=4?world.Items.ToArray():[]);
        }
    }
    internal void PublishScene(string text)=>context=text;
}

internal sealed class Situation {
    LocalSignals signals=new();
    Guid login;
    Spot anchor,previous,probed;
    long since,seen,drop,landing,alert;
    int hp;
    string task="",area="",lastNotice="";
    Ground.Shape? shape;
    internal static bool Pit(Ground.Shape s)=>s.Matched&&s.Higher>=8&&s.Lanes<=2&&s.Depth>=3;
    internal static bool Travel(string s)=>s.StartsWith("To",StringComparison.Ordinal)&&s.EndsWith("Wait")||s.EndsWith("Road")||s=="ThroughNexusWait";
    static string Place(Spot q)=>q.Cell switch{
        0x0110028A=>"Nexus gateway pit",0x0110028B=>"Nexus second hazard",
        0x56550120=>"Rescue jump approach",0x56550115=>"Rescue shaft",0x5655010B=>"Rescue landing",
        0x56550108=>"Dravann approach",0x56550390=>"First jailor door",
        _=>(q.Cell>>16) switch{0x0007=>"Town Network",0x5655=>"Research Facility",0x0110=>"Nexus",0x7F02=>"Nexus lever route",0x5951=>"Presk bunker",0x79E9=>"Bloodstone Factory",_=>q.Outside?"Outdoors":"Interior"}
    };
    static string ReadState(string who,long utc){
        string file=Orders.FileFor(who,"status");
        if(DateTime.UtcNow-File.GetLastWriteTimeUtc(Orders.FileFor(who,"bridge"))>TimeSpan.FromSeconds(10)||!File.Exists(file)||DateTime.UtcNow-File.GetLastWriteTimeUtc(file)>TimeSpan.FromMinutes(45))return "";
        var line=Orders.Get(file);
        int cut=line.IndexOf(" | ",StringComparison.Ordinal);
        if(cut<0||!line.Contains(" / ")||line.Length>145)return "";
        var label=line[(cut+3)..];
        if(label.StartsWith("review prolonged state "))label=label["review prolonged state ".Length..];
        return QuestClock.Groups.Take(4).Any(g=>label.StartsWith(g[0]+" / ",StringComparison.Ordinal))?label:"";
    }
    internal static int Hits(string data,string session,string stage,long now){
        if(stage==""||data.Split('|') is not [var key,var target,var time,var count]||key!=session||target!=stage||
           !long.TryParse(time,out var t)||now-t is <0 or >12||!int.TryParse(count,out var n)||n<=0)return 0;
        return n;
    }
    long assistAfter;
    internal static string Camp(string stage,Spot pos,bool blocked){
        if(blocked||stage!="Lugian Assault Drift / AwaitCamp"||!pos.Valid)return "";
        if(pos.Cell>>16==7&&(pos.Cell&65535)>=256)return "camp-go";
        if(!pos.Outside)return "camp-tn";
        var north=(((pos.Cell>>16)&255)*192.0+pos.Y-24468)/240;
        var east=((pos.Cell>>24)*192.0+pos.X-24468)/240;
        return Math.Pow(north+61.578333346,2)+Math.Pow(east+63.202916654,2)<=0.04?"":"camp-go";
    }
    internal static string Assist(string stage,string who,int life,int max,long elapsed,bool blocked){
        if(blocked||life<=0||max<=0)return "";
        if(stage=="Nexus Crawl Solo / UseGatewayWait"&&life*100L<=max*75L)return "kit";
        if(who=="Toe"&&stage=="Lugian Assault Drift / RecallGear"&&elapsed is >=11 and <21)return "gear";
        return "";
    }
    internal string Evaluate(StreamState.Scene snap,Ground? map,long now){
        var f=snap.F;
        string who=Frame.Name(f.Player);
        var q=new Spot(f.Cell,f.X,f.Y,f.Z);
        string stage=ReadState(who,now);
        var state=stage.Split(" / ")[^1];
        bool reset=login!=f.Login||now-seen>3||now<seen||previous.Range(q)>48;
        if(reset){signals=new();Incident=null;}
        if(stage.Length>0)signals.Read(f.Pid,now);
        if(reset){previous=q;hp=f.Hp;drop=landing=0;probed=default;lastNotice="";login=f.Login;}
        if(reset||task!=stage||q.Cell!=anchor.Cell||q.Range(anchor)>2||signals.Progress(now)){anchor=q;since=now;Incident=null;lastNotice="";}
        if(!reset&&previous.Z-q.Z>3&&!q.Outside)drop=now;
        if(q.Cell==0x5655010B&&Math.Abs(q.Z+18)<1&&drop>0&&now-drop<=5)landing=now;
        bool losing=f.Hp<hp;
        previous=q;hp=f.Hp;seen=now;task=stage;
        if(q.Cell!=probed.Cell||q.Range(probed)>4||Math.Abs(q.Z-probed.Z)>1||shape is {Matched:false}&&q.Range(probed)>0.3){
            shape=q.Outside?null:map?.Measure(q);probed=q;
            area=Place(q);
        }
        var nearby=snap.Objects.Where(o=>o.Type is Kind.Portal or Kind.Event or Kind.Npc).Select(o=>(o.Label,d:o.Point.Range(q))).Where(o=>o.d<=12).OrderBy(o=>o.d).Take(3).ToArray();
        bool gate=nearby.Any(k=>k.Label=="Apostate Nexus Gateway"&&k.d<=6);
        bool moving=Travel(state),hazard=shape?.Hazard==true;
        bool planned=state=="ToDravannWait"&&q.Cell is 0x56550120 or 0x56550115 or 0x5655010B;
        bool stall=moving&&now-since>=20;
        bool pit=shape!=null&&Pit(shape);
        int damage=stage.Length>0&&!moving?Hits(Orders.Get(Orders.FileFor(who,"hits")),Orders.Get(Orders.FileFor(who,"bridge")).Split(' ')[0],stage,now):0;
        if(now>=assistAfter && stage.Length!=0){
            var request=Assist(stage,who,f.Hp,f.MaxHp,now-since,(f.Flags&56)!=0||signals.Stopped(now));
            if(request=="")request=Camp(stage,q,(f.Flags&56)!=0||signals.Stopped(now)||f.Hp<=0);
            if(request!=""){
                var nonce=Orders.Get(Orders.FileFor(who,"bridge")).Split(' ')[0];
                if(nonce.Length==32){
                    Orders.Put(Orders.FileFor(who,"assist"),$"{nonce}|{stage}|{now}|{request}");
                    assistAfter=now+(request.StartsWith("camp-")?5:2);
                }
            }
        }
        string action=(f.Flags&56)!=0?"Event priority | defer daily intervention":
            stage=="Lugian Assault Drift / AwaitCamp"?"Raksaa recovery | "+(q.Outside?"overland":q.Cell>>16==7?"Town Network portal route":"Town Network recall"):
            damage>0?$"Damage confirmed | {damage} matching hits this stage | stay on objective":
            signals.Stopped(now)?"Macro stopped | no override":
            signals.Avoiding(now)&&stage.Length>0?"Hazard escape holds macro | check immediate objective and health":
            hazard&&state.StartsWith("UseGateway")?(losing||f.Hp*100L<f.MaxHp*80L?"Health risk | prioritize healing and gateway":"Intentional hazard | prioritize gateway")+(gate?" in reach":" | verify target"):
            planned&&now-since<18?(landing>0&&now-landing<12?"Planned landing | continue":"Planned descent | allow jump"):
            moving&&signals.Door(now)?"Door interaction | allow native retry":
            moving&&signals.Attacking(now)?"Travel combat | check required target before clearing":
            stall&&(pit||hazard)?"Possible trap | check exit and health before rerouting":
            stall?"No travel progress | check targeting, doors and route":
            moving?"Travelling | avoid unnecessary attacks":stage.Length==0?"Observing":"Objective active";
        if(!stall||(f.Flags&56)!=0||signals.Door(now)||signals.Stopped(now)||signals.Attacking(now)||signals.Avoiding(now))Incident=null;
        if(stall&&!signals.Stopped(now)&&!signals.Door(now)&&!signals.Attacking(now)&&!signals.Avoiding(now)&&now-since>=90&&now-alert>=300&&stage.Length>0&&(f.Flags&56)==0){
            alert=now;
            string note=pit?"Travel stalled in a possible depression":hazard?"Travel stalled on a marked hazard":"Travel stalled with unknown obstruction";
            if(lastNotice!=stage){
                Incident=new(now,note,(int)(now-since),(int)(f.Hp*100L/Math.Max(1,(int)f.MaxHp)),shape?.Lanes??-1);
                lastNotice=stage;
            }
        }
        string floor=shape is {Matched:true} m?$"{(pit?"possible pit":"floor")} | {m.Lanes}/12 open probes | {m.Higher}/12 raised sides":q.Outside?"outdoor":"floor uncertain";
        return $"{area} {q.Cell:X8} Z {q.Z:F1} | {floor}{(hazard?" | recorded hazard":"")} | {now-since}s since progress | {action}"+(moving&&signals.Navigating(now)&&signals.Index>=0?$" | waypoint {signals.Index}":"")+(nearby.Length>0?" | near "+string.Join(", ",nearby.Select(n=>$"{n.Label} {n.d:F0}m")):"");
    }
    internal record Problem(long At,string Label,int Seconds,int HealthPercent,int OpenProbes);
    internal Problem? Incident;
    public static async Task Run(StreamState[] sessions,CancellationToken stop){
        var workers=sessions.Select(_=>new Situation()).ToArray();
        Ground? geo=null;
        try{
            try{geo=new Ground();}catch(Exception){/* Position-only mode. */}
            while(!stop.IsCancellationRequested){
                for(int i=0;i<sessions.Length;i++){
                    var stream=sessions[i];
                    try{
                        var snap=stream.SceneNow();
                        stream.PublishScene(snap==null?"":workers[i].Evaluate(snap,geo,DateTimeOffset.UtcNow.ToUnixTimeSeconds()));
                        stream.Issue=snap==null?null:workers[i].Incident;
                    }catch(Exception ex){stream.Issue=null;stream.PublishScene("Map unavailable | "+ex.GetType().Name);}
                }
                await Task.Delay(1000,stop);
            }
        }catch(OperationCanceledException)when(stop.IsCancellationRequested){}
        finally{geo?.Dispose();}
    }
}

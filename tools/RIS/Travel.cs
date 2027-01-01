using RynthCoordLinks;

namespace RynthIntelligence;

public record Destination(string Name,double North,double East,bool Valley=false){
    public string Coords=>FormattableString.Invariant($"{Math.Abs(North):0.0##}{(North<0?'S':'N')}, {Math.Abs(East):0.0##}{(East<0?'W':'E')}");
    public double Distance(Pose p)=>p.Outdoor?240*Math.Sqrt(Math.Pow(p.North-North,2)+Math.Pow(p.East-East,2)):double.PositiveInfinity;
    public static Destination? From(Notice n){
        if(n.Channel!="World"||n.Terminal||n.Phase==Phase.Review)return null;
        // RynthNav locations.json, portal 39409. The landing is not the Captain's position.
        if(n.Place=="Patriarch's Valley"&&n.Directions.Length>0)return new(n.Place,58.5,-10.3,true);
        if(!n.Attend||Dereth.Suggest(n).Review||n.Objective.StartsWith("Open event",StringComparison.Ordinal))return null;
        var coords=ChatCoords.Find(n.Coordinates);
        return coords.Count==1?new(n.Place,coords[0].Ns,coords[0].Ew):null;
    }
}
public enum Move { None,Pause,Recall,Portals,Go,Stop }
public sealed class Travel {
    public bool Arrived {get;private set;}
    int arrival=8;
    public void Return(Notice n,Destination center,long now,int limit){
        Target=center;Site=n.Site;Armed=Arrived=false;arrival=Math.Min(6,Math.Max(1,limit-1));
        paused=enabled=ended=wasDead=recalling=OwnsWalk=false;recalls=walks=0;
        deadline=now+180000;due=now+750;Status="Returning | "+center.Name;
    }
    public bool Armed {get;private set;}
    public Destination? Target {get;private set;}
    public bool Live=>Target!=null;
    public string Status {get;private set;}="";
    public string Site {get;private set;}="";
    public bool OwnsWalk {get;private set;}
    DateTime armedAt;
    long deadline,due,lastProgress;
    int recalls,walks;
    bool paused,enabled,ended,wasDead,recalling;
    Pose last;
    public void Arm(DateTime now){
        if(Live)return;
        armedAt=now;Armed=true;Status="Armed for one new world event";
    }
    public void Signal(Notice n,DateTime utc,long now,bool manual=false){
        if(Live){
            if(n.Site==Site&&n.Terminal)ended=true;
            return;
        }
        var age=utc-n.At;
        if(age<TimeSpan.Zero||age>TimeSpan.FromSeconds(manual?180:10))return;
        if(!manual&&(!Armed||n.At<armedAt||n.Phase is not (Phase.Rally or Phase.Warning or Phase.Started)))return;
        var dest=Destination.From(n);
        if(dest==null)return;
        arrival=8;Arrived=false;Target=dest;Site=n.Site;Armed=false;
        paused=enabled=ended=wasDead=recalling=OwnsWalk=false;recalls=walks=0;
        deadline=now+180000;due=now;
        Status="Preparing | "+dest.Name;
    }
    public Move Finish(string reason){
        bool stop=OwnsWalk;
        Armed=OwnsWalk=false;Target=null;Status=reason;
        return stop?Move.Stop:Move.None;
    }
    public bool StayAtCaptain(Pose pose,float z,bool nearby=false){
        if(Target is not { Valley:true,Name:"Patriarch's Valley" }||OwnsWalk||ended||!pose.Outdoor)return false;
        if(!nearby&&!(ValleyRoute.Floor(pose,z)&&ValleyRoute.Hold.Distance(pose)<=20))return false;
        Arrived=true;Finish("At Tulmada | staying on site");return true;
    }
    public Move Tick(long ms,Pose p,bool portal,bool dead,bool? running,bool? walking){
        var target=Target;
        if(target==null)return Move.None;
        if(ended)return Finish("Event ended | travel cancelled");
        if(ms>=deadline)return Finish("Travel timed out | take control");
        if(dead){
            wasDead=true;Status="Waiting for respawn";
            if(OwnsWalk){OwnsWalk=false;return Move.Stop;}
            return Move.None;
        }
        if(portal||p.Cell==0){Status="In transit | "+target.Name;return Move.None;}
        if(wasDead){wasDead=false;due=ms+1500;enabled=false;recalls=walks=0;paused=false;}
        if(recalling&&p.Network){recalling=false;due=ms;}
        if(ms<due)return Move.None;
        double distance=target.Distance(p);
        if(distance<=arrival){Arrived=true;return Finish(target.Valley?"Valley landing | locate Captain":"Arrived | "+target.Name+" | take control");}
        if(running==null||walking==null)return Finish("Travel unavailable | check RynthAi and RynthNav");
        if(!OwnsWalk&&walking.Value)return Finish("Existing RynthNav trip | take control");
        if(running.Value){
            if(paused)return Finish("Macro running | travel cancelled");
            paused=true;due=ms+1250;Status="Pausing RynthAi";return Move.Pause;
        }
        paused=true;
        if(OwnsWalk){
            if(walking.Value){
                if((p.Cell>>16)!=(last.Cell>>16)||Math.Abs(last.X-p.X)+Math.Abs(last.Y-p.Y)>=2){
                    last=p;lastProgress=ms;
                }
                if(ms-lastProgress>25000)return Finish("No movement for 25s | take control");
                Status="Walking | "+target.Name;return Move.None;
            }
            OwnsWalk=false;
            if(walks>=2)return Finish("Walk ended short | take control");
            due=ms+1250;Status="Rechecking route";return Move.None;
        }
        if(!p.Network&&distance>240){
            if(recalls>=2)return Finish("Town Network recall failed | take control");
            recalling=true;recalls++;due=ms+18000;Status="Recalling to Town Network";return Move.Recall;
        }
        if(p.Network&&!enabled){
            enabled=true;due=ms+500;Status="Town Network | "+target.Name;return Move.Portals;
        }
        walks++;OwnsWalk=true;last=p;lastProgress=ms;due=ms+4000;
        Status="Routing to "+target.Name;return Move.Go;
    }
}

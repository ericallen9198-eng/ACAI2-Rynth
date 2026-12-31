using System.Collections.Concurrent;
namespace RynthIntelligence;

public sealed partial class RisPlugin {
    readonly ConcurrentQueue<(Session Who,string Cue)> avatarQueue=new();
    volatile AvatarWatch? watch;
    volatile string avatarHud="";
    bool muted;
    void EndWatch(Session who,string reason){
        if(watch is {} a)Host.Log($"[RIS Avatar] {who.Name} | {reason} | deaths={a.Deaths} transits={a.Ports} uniqueCasts={a.Casts.Count} objects={a.Objects}");
        watch=null;avatarHud="";
    }
    void AvatarTick(Session who,long now,bool haveVitals){
        void Log(string s){if(watch?.ReserveLine()!=false)Host.Log($"[RIS Avatar] {who.Name} | {s}");}
        if(watch is {} old&&now>=old.Until)EndWatch(who,"Observation complete");
        for(int i=0;i<16&&avatarQueue.TryDequeue(out var item);i++){
            if(!ReferenceEquals(item.Who,who))continue;
            var cue=item.Cue;
            if(cue=="off"){muted=true;EndWatch(who,"Disabled");continue;}
            if(cue=="auto"){muted=false;Log("Automatic listening enabled");continue;}
            if(cue=="manual")muted=false;
            if(muted)continue;
            if(watch==null){
                if(cue is not (AvatarWatch.Call or AvatarWatch.Notice or "manual"))continue;
                if(travel.Live||trial!=null){Log("Already on world trip | cancel it before /ris avatar");continue;}
                if(travel.Armed){travel.Finish("");defend=false;Log("World arm cleared for Avatar observation");}
                totals.Avatar++;watch=new AvatarWatch{Until=now+45*60000};
                Log("Observation started | "+ActivityReader.Capture(Host));
            }
            if(cue.StartsWith("Cast on Avatar | ")&&watch.Casts.Contains(cue))continue;
            if(cue=="Crate receipt cue")totals.Crates++;
            watch.Cue(cue,now);Log(cue);
        }
        if(watch is not {} a)return;
        bool portal=Host.HasIsPortaling&&Host.IsPortaling();
        bool pose=Host.TryGetPlayerPose(out var cell,out var x,out var y,out var z,out _,out _,out _,out _);
        var prior=a.Block;
        a.Sample(haveVitals?dead:null,portal,pose?cell>>16:0,s=>{a.Latest=s;Log(s);});
        if(a.Block!=prior){Log(FormattableString.Invariant($"Arrival 0x{cell:X8} [{x:F1} {y:F1} {z:F1}]"));a.Next=0;}
        if(now>=a.Next&&pose&&!portal&&haveVitals&&!dead){
            a.Next=now+2000;
            var api=new EventHost(Host);
            int count=api.PartySize();
            if(count!=a.Fellows){a.Fellows=count;Log("Fellowship count "+count);}
            foreach(var id in api.Objects("wobjectfindallbynamerx[`avatar|vault|chest|coffer|reward|crate|cache|treasure`]")
                .Concat(api.Objects("wobjectfindallbyobjectclass[14]"))){
                if(a.Seen.Count>=256)break;
                if(a.Seen.Contains(id)||!Host.TryGetObjectName(id,out var label)
                    ||label.Length is 0 or >100||label.Any(char.IsControl)
                    ||!Host.TryGetObjectBitfield(id,out var flags)||(flags&(8|0x2000))!=0)continue;
                bool owned=Host.TryGetObjectOwnershipInfo(id,out var bag,out var wielder,out _)&&(bag!=0||wielder!=0);
                bool crate=label.Contains("crate",StringComparison.OrdinalIgnoreCase);
                if(owned&&!crate)continue;
                if(!Host.TryGetObjectPosition(id,out var c,out var ox,out var oy,out var oz)&&!owned)continue;
                if(!Host.TryGetObjectWcid(id,out var template))continue;
                a.Seen.Add(id);a.Objects++;
                var kind=owned?"Inventory crate seen":(flags&0x40000)!=0?"Portal":label.Equals("Allegiance Avatar",StringComparison.OrdinalIgnoreCase)?"Avatar":"Object candidate";
                if(!owned)a.Latest=kind+" | "+label;
                Log(FormattableString.Invariant($"{kind} | {label} | id=0x{id:X8} wcid={template} flags=0x{flags:X} cell=0x{c:X8} [{ox:F1} {oy:F1} {oz:F1}]"));
            }
        }
        avatarHud=$"Avatar observation | {(a.Until-now+59999)/60000}m\n{a.Latest}\nFellows {(a.Fellows<0?"?":a.Fellows)} | Casts {a.Casts.Count} | Deaths {a.Deaths} | Ports {a.Ports}";
    }
}

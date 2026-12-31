using System.Diagnostics;
using System.Text;
using RynthIntelligence;

// One instance per character stream. Only accessed under StreamState's existing lock.
internal sealed class WorldMemory {
    sealed class Track(Nearby row,long now){
        public Nearby Last=row;
        public long Seen=now,First=now,LevelAt=now;
        public int Level=row.Level,Misses;
        public float Step;
    }
    readonly Dictionary<uint,Track> tracks=new();
    readonly Queue<(long At,string Line)> changes=new();
    const int MaxTracks=256;
    public int Count=>tracks.Count;
    public void Clear(){tracks.Clear();changes.Clear();}
    static double Age(long at,long now)=>Stopwatch.GetElapsedTime(at,now).TotalSeconds;
    void Record(long now,Nearby o,string state){
        if(changes.Count>=64)changes.Dequeue();
        changes.Enqueue((now,$"{state} {o.Type} #{o.Id:X8} {o.Label}"));
    }
    public void Expire(long now){
        while(changes.TryPeek(out var e)&&Age(e.At,now)>=60)changes.Dequeue();
        foreach(var (id,t) in tracks)if(Age(t.Seen,now)>=60)tracks.Remove(id);
    }
    public void Observe(World world,long now){
        Expire(now);
        foreach(var o in world.Items){
            if(!tracks.TryGetValue(o.Id,out var t)||t.Last.Type!=o.Type||
               (o.Template!=0&&t.Last.Template!=0&&o.Template!=t.Last.Template)||
               (o.Type==Kind.Mob&&t.Last.Label!=o.Label)){
                if(tracks.Count>=MaxTracks)tracks.Remove(tracks.MinBy(pair=>pair.Value.Seen).Key);
                tracks[o.Id]=new Track(o,now);
                Record(now,o,"first seen");
                continue;
            }
            if(t.Misses>=2)Record(now,o,"seen again");
            t.Step=t.Misses==0&&Age(t.Seen,now)<=5?o.Point.Range(t.Last.Point):0;
            if(!float.IsFinite(t.Step))t.Step=0;
            if(o.Level>0){t.Level=o.Level;t.LevelAt=now;}
            t.Seen=now;t.Last=o;t.Misses=0;
        }
        // A partial sweep or eviction from the nearest lists cannot establish absence.
        if(world.Inspected!=world.Total||world.Total==0||world.Matches!=world.Items.Count)return;
        foreach(var t in tracks.Values){
            if(t.Seen!=now&&t.Misses<2&&++t.Misses==2)Record(now,t.Last,"out of view");
        }
    }
    public string Level(Nearby o,long now){
        if(o.Level>0)return o.Level.ToString();
        if(o.Type!=Kind.Mob)return "?";
        if(tracks.TryGetValue(o.Id,out var t)&&t.Level>0&&Age(t.LevelAt,now)<60)return t.Level+" (remembered)";
        if(o.Template==0)return "?";
        int hint=0;
        foreach(var v in tracks.Values){
            if(v.Last.Type!=Kind.Mob||v.Last.Template!=o.Template||v.Last.Label!=o.Label||
               v.Level<=0||Age(v.LevelAt,now)>=60)continue;
            if(hint!=0&&hint!=v.Level)return "?";
            hint=v.Level;
        }
        return hint==0?"?":hint+" (template estimate)";
    }
    public string Movement(Nearby o,long now){
        if(!tracks.TryGetValue(o.Id,out var t))return "";
        return $" tracked {Age(t.First,now):F0}s"+(t.Step>=0.5?$" moved {t.Step:F1}yd":"");
    }
    public string Describe(bool detail,long now){
        var sb=new StringBuilder($"\n  Memory | {tracks.Count} tracked | {changes.Count} recent changes");
        if(detail)foreach(var e in changes.Reverse().Take(12))sb.Append($"\n    {Age(e.At,now):F0}s ago {e.Line}");
        return sb.ToString();
    }
}

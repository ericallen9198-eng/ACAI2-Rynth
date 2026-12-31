using System.Text.RegularExpressions;
namespace RynthIntelligence;
internal sealed class BowEvidence {
    // Upper flag bits carry yaw bin + 1 and two four-bit outcome counters.
    static readonly Regex result=new(@"^(?:(?<target>[^""\[\]\r\n]{1,90}?) evaded your attack[.!]?|(?:(?:Critical hit!|Sneak Attack!)\s+)*You [a-z]+ (?<hit>[^""\[\]\r\n]{1,90}?) for [1-9][0-9,]* points? of [a-z]+ damage[.!])$",RegexOptions.CultureInvariant|RegexOptions.NonBacktracking);
    readonly Queue<(long At,bool Miss)> recent=new(12);
    string name="";
    bool missile;
    public int Outcomes,Misses;
    public void Chat(string line,long now){
        if(line.Length>240||line.StartsWith('[')||(!line.Contains(" evaded your attack")&&!line.EndsWith("damage!")&&!line.EndsWith("damage.")))return;
        lock(recent){
            if(!missile)return;
            var match=result.Match(line.Trim());
            if(!match.Success)return;
            bool miss=match.Groups["target"].Success;
            string label=match.Groups[miss?"target":"hit"].Value;
            if(label!=name){recent.Clear();name=label;}
            if(recent.Count>=12)recent.Dequeue();
            recent.Enqueue((now,miss));Outcomes++;if(miss)Misses++;
        }
    }
    public int Flags(bool active,float w,float z,long now){
        lock(recent){
            missile=active;
            if(!active){recent.Clear();name="";return 0;}
            while(recent.Count>0&&now-recent.Peek().At>30000)recent.Dequeue();
            if(recent.Count==0)name="";
            int angle=float.IsFinite(w)&&float.IsFinite(z)&&w*w+z*z>0.5f?
                1+(((int)Math.Round(Math.Atan2(z,w)*128/Math.PI))&127):0;
            return (angle<<8)|(recent.Count<<16)|(recent.Count(r=>r.Miss)<<20);
        }
    }
}

using System.Text.RegularExpressions;
namespace RynthIntelligence;

// One collector per verified login. Only user-requested reports can enter the bridge.
internal sealed class FacetSync {
    public const int Flag=128,Max=16384;
    readonly List<string> slots=new(),rows=new();
    long facetUntil,abilityUntil,slotTime,rankTime;
    bool facetHeader,abilityHeader;
    string? facets,abilities;
    public volatile string Status="";
    public void Command(string cmd,long now){
        lock(this){
            if(cmd.StartsWith("/facet ")||cmd.StartsWith("/abilities ")){
                facets=abilities=null;facetUntil=abilityUntil=0;slots.Clear();rows.Clear();
                Status="Refresh /facet and /abilities";return;
            }
            if(cmd=="/facet"){
                facets=null;slots.Clear();facetHeader=false;facetUntil=now+15000;
                Status="Listening for facets";
            }
            if(cmd=="/abilities"){
                abilities=null;rows.Clear();abilityHeader=false;abilityUntil=now+15000;
                Status="Listening for abilities";
            }
        }
    }
    public string? Feed(string text,long now){
        lock(this){
            if(now>facetUntil&&now>abilityUntil)return null;
            if(text.StartsWith('[')&&text.Contains(" says, \""))return null;
            string? send=null;
            foreach(var raw in text.Split('\n')){
                var s=raw.Trim();
                if(s.Length==0||s.Length>1000||s.StartsWith('[')||s.Contains('"'))continue;
                if(now<=facetUntil){
                    if(s=="Facets:"){facetHeader=true;slots.Clear();continue;}
                    if(facetHeader&&s.StartsWith("Facet ")){
                        if(slots.Count>=4||!Regex.IsMatch(s,@"^Facet [1-4]( \(active\))? - [A-Za-z ,'-]+$")){
                            facetUntil=0;Status="Unrecognized facet format";continue;
                        }
                        slots.Add(s);continue;
                    }
                    if(facetHeader&&(s.StartsWith("PK facet")||s.StartsWith("Turn to one with /facet"))){
                        facetUntil=0;
                        if(slots.Count(x=>x.Contains("(active)"))!=1||slots.Select(x=>x[6]).Distinct().Count()!=slots.Count){
                            Status="No unique active numbered facet";continue;
                        }
                        facets=string.Join("\n",slots);slotTime=now;slots.Clear();
                        send=facets;Status="Facets queued | use /abilities";
                    }
                }
                if(now<=abilityUntil){
                    if(s.StartsWith("Your class abilities:")){abilityHeader=true;rows.Clear();continue;}
                    if(!abilityHeader||s.StartsWith("limits:"))continue;
                    if(Regex.IsMatch(s,@"^Points: \d+ available, \d+ lifetime earned\.$")){
                        abilityUntil=0;
                        if(rows.Count==0){Status="Empty ability report";continue;}
                        abilities="Your class abilities:\n"+string.Join("\n",rows)+"\n"+s;rankTime=now;rows.Clear();
                        Status="Abilities held | use /facet";
                    }else if(Regex.IsMatch(s,@"^[A-Za-z][A-Za-z0-9 '’_-]{0,70} +\d+/\d+")){
                        if(rows.Count>=130||!Regex.IsMatch(s,@"^[A-Za-z][A-Za-z0-9 '’_-]{0,70} +\d+/\d+( +[+\d.-][\w /%.,:+\[\]()'-]*)?$")){
                            abilityUntil=0;Status="Unexpected rank format";continue;
                        }
                        rows.Add(s);
                    }
                }
                if(facets!=null&&abilities!=null&&now-slotTime<=120000&&now-rankTime<=120000){
                    send=facets+"\n"+abilities;abilities=null;Status="Facet + abilities queued";
                }
            }
            if(send!=null&&System.Text.Encoding.UTF8.GetByteCount(send)>Max){Status="Report too large";return null;}
            return send;
        }
    }
    public void Expire(long now){
        lock(this){
            if(facetUntil!=0&&now>facetUntil){facetUntil=0;slots.Clear();Status="Incomplete /facet";}
            if(abilityUntil!=0&&now>abilityUntil){abilityUntil=0;rows.Clear();Status="Incomplete /abilities";}
            if(now-slotTime>120000)facets=null;
            if(now-rankTime>120000)abilities=null;
        }
    }
}

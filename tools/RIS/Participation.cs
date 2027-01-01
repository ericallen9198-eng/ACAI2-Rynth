using System.Text.RegularExpressions;
namespace RynthIntelligence;

// Only alter values we can read back. A manual change made during the event wins.
internal sealed class DefenseSettings {
    readonly List<(string Key,string Before,string Applied)> changed=new();
    public bool Applied=>changed.Count>0;
    public static Dictionary<string,string> Plan(string name)=>new(){
        ["EnableMeta"]="0",["EnableNavigation"]="0",["EnableLooting"]="0",
        ["TravelToOwnCorpse"]="0",["KeepHuntingAfterDeath"]="0",["TargetLock"]="0",
        ["MonsterRange"]=name=="Toe"?"28":"22",["ApproachRange"]="1",
        ["EnableCombat"]="0"
    };
    public string Apply(string name,Func<string,string> read,Func<string,string,bool> write){
        var desired=Plan(name);
        var baseline=desired.Keys.ToDictionary(k=>k,read);
        foreach(var (k,v) in baseline)
            if(!int.TryParse(v,out _))return "Unavailable setting "+k;
        foreach(var (k,v) in desired){
            if(baseline[k]==v){if(k=="EnableCombat")changed.Add((k,v,v));continue;}
            changed.Add((k,baseline[k],v));
            if(!write(k,v)||read(k)!=v)return "Could not verify "+k;
        }
        return "";
    }
    public void Expect(string key,string applied){
        int index=changed.FindIndex(x=>x.Key==key);
        if(index>=0)changed[index]=(key,changed[index].Before,applied);
    }
    public string Restore(Func<string,string> read,Func<string,string,bool> write){
        var failed=new List<string>();
        for(int i=changed.Count-1;i>=0;i--){
            var (key,before,applied)=changed[i];
            var current=read(key);
            if(current.Length==0||(current!=before&&current==applied&&(!write(key,before)||read(key)!=before))){
                failed.Add(key);continue;
            }
            changed.RemoveAt(i);
        }
        return string.Join(", ",failed);
    }
}
internal static class Participation {
    static readonly Regex Hit=new(@"^You gain [1-9][\d,]* points? of health due to casting Drain Health Other [IVX]+ on (?<target>.{1,100}?)[.!]?$|^(?:(?:Critical hit!|Sneak Attack!)\s+)*You (?!heal |restore |receive |gain |lose |cast |give |suffer )[a-z]+ (?<target>.{1,110}?) for [1-9][\d,]* points? (?:of (?:[a-z]+ ){0,3}damage|with .{1,100})[.!]?$|^With .{1,100} you drain [1-9][\d,]* points? of health from (?<target>.{1,100})\.$",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase,TimeSpan.FromMilliseconds(20));
    public static bool Damage(string text,string focus){
        if(text.Length>350||text.Contains('\n')||text.Contains('"'))return false;
        try{var m=Hit.Match(text.Trim());return m.Success&&m.Groups["target"].Value.Equals(focus,StringComparison.OrdinalIgnoreCase);}catch(RegexMatchTimeoutException){return false;}
    }
    public const int Leash=18;
    public static bool Outside(Destination center,Pose p)=>p.Outdoor&&center.Distance(p)>Leash;
    public static bool Near(Destination center,Pose p)=>p.Outdoor&&center.Distance(p)<=Leash;
}
internal record Candidate(uint Id,uint Template,string Name,double Yards,bool Late);
internal sealed class RewardWatch {
    readonly HashSet<uint> baseline=new(),reported=new();
    public bool Ended;
    public bool BaselineReady;
    public bool Eligible(uint id,string name,double distance,uint flags){
        if(!Ended||!BaselineReady||baseline.Count>=512||baseline.Contains(id)||id==0||
           !double.IsFinite(distance)||distance>22||(flags&(8|16|0x2000|0x40000))!=0||name.Length>80)return false;
        return Regex.IsMatch(name,@"^(?:(?:[\w'’-]+ ){0,6}(?:Chest|Vault|Tree|Coffer|Strongbox)|(?:World )?Event (?:Rewards?|Cache|Spoils))$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    }
    public long Until;
    public string Latest="";
    public int Count=>reported.Count;
    public void MarkEnd(long now){if(!Ended){Ended=true;Until=now+90000;}}
    public Candidate? See(uint id,uint type,string name,double distance,uint flags,bool owned){
        if(id==0||owned||!double.IsFinite(distance)||distance>55||name.Length is 0 or >100||
           (flags&(8|0x40000))!=0||((flags&(16|0x2000))!=0&&!(Ended&&name=="Captain Tulmada"&&type is 39387 or 1008758))||name.Any(char.IsControl))return null;
        if(!Ended&&baseline.Count<512)baseline.Add(id);
        if(!Ended||reported.Count>=32||!reported.Add(id))return null;
        var c=new Candidate(id,type,name,distance,!baseline.Contains(id));
        Latest=$"{(c.Late?"Newly seen":"Present earlier")} | {name} | {distance:F0} yd";
        return c;
    }
}

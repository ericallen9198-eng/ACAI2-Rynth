using ACAI2.Protocol;
using RynthCoordLinks;
using System.Text.RegularExpressions;

namespace RynthIntelligence;

public enum Phase { Review, Rally, Warning, Started, Progress, Completed, Failed }
public record Notice(string Channel, Phase Phase, string Place, string Coordinates, string Objective,
                     string Timing, string Directions, DateTime At, int ChatType) {
    public string Site => Channel+"|"+(Coordinates.Length>0?Coordinates:Place);
    public bool SpeakToCaptain => Objective=="Defend Captain Tulmada" && Phase==Phase.Completed;
    public bool Terminal => Phase is Phase.Completed or Phase.Failed;
    public bool Attend => !Terminal && Phase!=Phase.Review && (Coordinates.Length>0 || Objective=="Defend Captain Tulmada");
}

public static class Announcements {
    const string World="[World Event] ", Alliance="[Allegiance Event] ";
    public static bool Candidate(string line)=>line.StartsWith(World,StringComparison.OrdinalIgnoreCase)
        || line.StartsWith(Alliance,StringComparison.OrdinalIgnoreCase);
    static Regex Rx(string pattern)=>new(pattern,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(40));
    static readonly Regex Quote=Rx(@"\b(?:says|tells you|whispers|asks),?\s*[""“]|\[(?:Allegiance|General|World Event|Tell)\]");
    static readonly Regex Terminal=Rx(@"\b(?:completed?|won|defeated|repelled|shattered|slain|failed|victory|ended|rewards?|time ran out|over at)\b");
    static readonly Regex Active=Rx(@"\b(?:gather|defend|assemble|rally|fight|join|travel|under attack|begins?|has begun|started|now active|pour in|invading|minutes? out|waves? \d+)\b");
    static readonly Regex Place=Rx(@"\b(?:at|near|from|over|in|to)\s+(?<place>[\p{L}][\p{L}'’ .-]{1,64})\s*[(,:-]?\s*$");
    static readonly Regex SitePattern=Rx(@"^(?<lead>.+?)\s+(?:at|near|over|around|from|direction of)\s+(?<town>[\p{L}][\p{L}'’ .-]{0,63})\s*$");
    static readonly Regex Countdown=Rx(@"\bRoughly (?<time>a minute|\d+ minutes?) out[.!]?$");
    static readonly Regex Begin=Rx(@"^\s*[-–—]\s*.+? pour in!$");
    static readonly Regex Valley=Rx(@"^The Drift tears open over Patriarch['’]s Valley! Captain Tulmada has gone down to the valley floor to hold the rift closed [-–—] defend him!$");
    static readonly Regex Victory=Rx(@"^The Drift portals over Patriarch['’]s Valley collapse\. Captain Tulmada stands victorious [-–—] speak with him for your reward\.$");
    const string Captain="Defend Captain Tulmada";
    static Notice? Extension(string line,string text,List<ChatCoord> points,DateTime utc,int type){
        bool victory=Victory.IsMatch(text);
        if(victory||Valley.IsMatch(text))return new("World",victory?Phase.Completed:Phase.Started,
            "Patriarch's Valley","",Captain,"",victory?"Speak with Captain Tulmada for your reward.":DreamWeaveEventParser.TulmadaDirections,utc,type);
        if(points.Count!=1)return null;
        var c=points[0];
        var m=SitePattern.Match(line[World.Length..c.Start].TrimEnd(' ','('));
        if(!m.Success)return null;
        string town=m.Groups["town"].Value, lead=m.Groups["lead"].Value;
        string suffix=line[(c.Start+c.Length)..].TrimStart(' ',')');
        var time=Countdown.Match(suffix);
        Notice Make(Phase p,string objective,string timing="")=>new("World",p,town,c.Text,objective,timing,"",utc,type);
        if(time.Success)return Make(Phase.Warning,"",time.Groups["time"].Value);
        if(Begin.IsMatch(suffix)&&!Terminal.IsMatch(lead))return Make(Phase.Started,lead);
        if(lead.Equals("Both warlords have fallen",StringComparison.OrdinalIgnoreCase))return Make(Phase.Completed,"The Battle");
        if(lead.Equals("Asheron's envoys",StringComparison.OrdinalIgnoreCase)&&suffix.StartsWith("held the field!",StringComparison.OrdinalIgnoreCase))
            return Make(Phase.Completed,"Defend Asheron's Envoys");
        return null;
    }


    public static Notice? Parse(string raw,DateTime utc,int type=0) {
        if(raw.Length>3000)return null;
        string line=raw.Trim();
        if(!Candidate(line)||line.Contains('\n')||line.Contains('\r'))return null;
        bool world=line.StartsWith(World,StringComparison.OrdinalIgnoreCase);
        string text=line[(world?World.Length:Alliance.Length)..].Trim();
        if(text.Length==0||Quote.IsMatch(text))return null;
        var known=world?DreamWeaveEventParser.Parse(line,utc):null;
        var coords=ChatCoords.Find(line);
        string channel=world?"World":"Allegiance";
        if(known!=null && Enum.TryParse<Phase>(known.Phase,out var phase)){
            var site=ChatCoords.Find(known.Coordinates??"");
            if(phase==Phase.Rally || (site.Count==1 && coords.Count==1))
                return new(channel,phase,known.Place,site.Count==1?site[0].Text:"",
                    known.Objective, string.Join(" ",new[]{known.Countdown,known.Wave>0?"Wave "+known.Wave:"",known.Remaining}.Where(x=>!string.IsNullOrEmpty(x))),
                    known.TravelDirections,utc,type);
        }
        // Unknown terminal wording, multiple sites and unverified channels stay advisory.
        if(world && Extension(line,text,coords,utc,type) is Notice extra)return extra;
        string point=coords.Count==1?coords[0].Text:"";
        string place=point.Length==0?"":Place.Match(line[..coords[0].Start]).Groups["place"].Value.Trim();
        bool invite=world && point.Length>0 && !Terminal.IsMatch(text) && Active.IsMatch(text);
        string reason=coords.Count>1?"Several destinations":point.Length==0?"No destination":
            !world?"Check allegiance format":invite?"Open event • objective unknown":"Check phase";
        return new(channel,invite?Phase.Started:Phase.Review,place,point,reason,"","",utc,type);
    }
}

// Recommendations only. A complete server announcement is not a personal reward receipt.
public enum Step { Observe, Travel, ReturnViaTown, Participate, Defend, InspectReward, SpeakToCaptain, ClaimShared, VerifyClaim, Resume }
public record Evidence(bool AtSite=false,bool Dead=false,bool DamageObserved=false,
    bool RewardVerified=false,bool ClickSent=false,bool CrateReceived=false,bool XpReceived=false,bool CaptainReceipt=false);
public static class Plan {
    public static Step Next(Notice n,Evidence e) {
        if(n.Phase==Phase.Review)return Step.Observe;
        if(n.Terminal&&(n.SpeakToCaptain?e.CaptainReceipt:e.CrateReceived&&e.XpReceived))return Step.Resume;
        if(e.ClickSent||e.CrateReceived)return Step.VerifyClaim;
        
        if(n.Terminal)return e.RewardVerified&&e.AtSite&&!e.Dead?(n.SpeakToCaptain?Step.SpeakToCaptain:Step.ClaimShared):Step.InspectReward;
        if(!n.Attend)return Step.Observe;
        if(e.Dead)return Step.ReturnViaTown;
        if(!e.AtSite)return Step.Travel;
        return e.DamageObserved?Step.Defend:Step.Participate;
    }
}
public sealed class Director {
    readonly List<Notice> events=new();
    public int Duplicates {get;private set;}
    public Notice[] History=>events.ToArray();
    public Notice? Current(DateTime now)=>events.FirstOrDefault(e=>e.Phase!=Phase.Review&&now>=e.At&&now-e.At<TimeSpan.FromMinutes(30));
    public bool Add(Notice n){
        var prior=events.FirstOrDefault(x=>x.Site==n.Site&&x.Phase!=Phase.Review);
        if(events.Any(x=>n.At>=x.At && n.At-x.At<TimeSpan.FromSeconds(10) && (x with{At=n.At,ChatType=n.ChatType})==n)){
            Duplicates++;return false;
        }
        if(prior!=null&&n.At<prior.At)return false;
        if(prior!=null && n.At-prior.At<TimeSpan.FromMinutes(2) &&
           ((prior.Terminal && n.Phase is Phase.Progress or Phase.Started) ||
            (prior.Phase is Phase.Started or Phase.Progress && n.Phase==Phase.Warning)))return false;
        events.Insert(0,n);
        if(events.Count>64)events.RemoveAt(64);
        return true;
    }
}




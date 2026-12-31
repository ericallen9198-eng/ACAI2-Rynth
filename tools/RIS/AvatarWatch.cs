using System.Text.RegularExpressions;
namespace RynthIntelligence;

internal sealed class AvatarWatch {
    public const string Call="Gones call", Notice="Avatar announcement";
    static Regex Rx(string s)=>new(s,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(20));
    static readonly Regex avatar=Rx(@"\bavatars?\b");
    static readonly Regex gones=Rx(@"^\[Allegiance\]\s+Gones\s+says,?\s*[""“]?(?<body>.*)$");
    static readonly Regex negative=Rx(@"\b(cancel(?:led|ed)?|tomorrow|yesterday|not|no|later|finished|over|don't)\b");
    static readonly Regex start=Rx(@"\b(now|mansion|portal|summon\w*|start\w*|gather|join|come|up|minutes?|mins?|soon|rally|fellow\w*|time)\b");
    static readonly Regex finish=Rx(@"\b(won|slain|defeated|failed|ended|victory|reward\w*|complete\w*|over)\b");
    static readonly Regex buff=Rx(@"^You cast (?<spell>[\p{L} '\-]{1,80}) on (?:the )?Allegiance Avatar(?:[,.!]|$)");
    static readonly Regex party=Rx(@"^\[(Fellowship|Allegiance)\] [^""]{1,40} says,?\s*[""“]");
    public static string Signal(string line,bool active){
        if(line.Length is 0 or >512||line.Contains('\n')||line.Contains('\r'))return "";
        try{
            line=line.Trim();
            if(active&&line.StartsWith("You cast ",StringComparison.OrdinalIgnoreCase)&&!line.Contains("Allegiance Avatar",StringComparison.OrdinalIgnoreCase))return "";
            if(line.StartsWith("[Allegiance Event] ",StringComparison.OrdinalIgnoreCase)&&avatar.IsMatch(line))
                return finish.IsMatch(line)?(active?"Event end cue":""):Notice;
            var m=gones.Match(line);
            if(m.Success){
                string body=m.Groups["body"].Value.Trim('“','”','"',' ','!', '.');
                if(avatar.IsMatch(body)&&!negative.IsMatch(body)&&!body.Contains('?')&&
                   (start.IsMatch(body)||body.Equals("avatar",StringComparison.OrdinalIgnoreCase)))return Call;
            }
            if(!active)return "";
            if(party.IsMatch(line)){
                if(line.Contains("stam",StringComparison.OrdinalIgnoreCase))return "Stamina mention";
                if(line.Contains("portal",StringComparison.OrdinalIgnoreCase))return "Portal mention";
                return "";
            }
            var cast=buff.Match(line);
            if(cast.Success)return "Cast on Avatar | "+cast.Groups["spell"].Value;
            if(line.StartsWith("You ",StringComparison.Ordinal)&&line.Contains("crate",StringComparison.OrdinalIgnoreCase)
               &&(line.StartsWith("You receive ")||line.StartsWith("You acquire ")||line.StartsWith("You obtain ")))return "Crate receipt cue";
            return "";
        }catch(RegexMatchTimeoutException){return "";}
    }
    public long Until,Next=0;
    int lines;
    public bool ReserveLine()=>lines<160&&++lines<=160;
    public int Deaths,Ports,Fellows=-1,Objects=0;
    public bool Waiting,InPortal,WasDead;
    public uint Block,Arena;
    public string Latest="Assembly";
    public readonly HashSet<string> Casts=new();
    public readonly HashSet<uint> Seen=new();
    public void Cue(string cue,long now){
        Latest=cue;
        if(cue.StartsWith("Cast on Avatar | ")&&Casts.Count<100)Casts.Add(cue);
        if(cue=="Crate receipt cue")Until=Math.Min(Until,now+90000);
    }
    public void Sample(bool? dead,bool portal,uint block,Action<string> log){
        if(dead==true&&!WasDead){
            WasDead=Waiting=true;Deaths++;Arena=Block;log("Death | watching for automatic return");
        }
        if(dead==false)WasDead=false;
        if(portal&&!InPortal){Ports++;log(Waiting?"Transit after death":"Transit");}
        InPortal=portal;
        if(portal||block==0||dead!=false)return;
        if(block!=Block){
            Block=block;log($"Location | block 0x{block:X4}");
            if(Waiting&&block==Arena){Waiting=false;log("Back in pre-death block | return candidate");}
        }
    }
}

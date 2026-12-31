using System.Text.Json;
using RynthCoordLinks;
namespace RynthIntelligence;

public record Route(string Hint,bool Review);
public static class Dereth {
    record Drop(string Town,double N,double E);
    static readonly Drop[] drops=Read();
    static Drop[] Read(){
        using var stream=typeof(Dereth).Assembly.GetManifestResourceStream("RIS.TownNet")!;
        using var doc=JsonDocument.Parse(stream);
        var result=new List<Drop>();
        foreach(var x in doc.RootElement.GetProperty("exits").EnumerateArray()){
            var d=x.GetProperty("dest");
            if(d.TryGetProperty("ns",out var n)&&d.TryGetProperty("ew",out var e))
                result.Add(new(x.GetProperty("label").GetString()!,n.GetDouble(),e.GetDouble()));
        }
        return result.ToArray();
    }
    public static Route Suggest(Notice n){
        if(n.Terminal||n.Phase==Phase.Review)return new("",true);
        if(n.Place=="Patriarch's Valley"&&n.Directions.Length>0)return new("Town Network > Eastham > valley portal",false);
        var coords=ChatCoords.Find(n.Coordinates);
        if(coords.Count!=1)return new("Check special route",true);
        var p=coords[0];
        double Distance(Drop d)=>Math.Sqrt(Math.Pow(p.Ns-d.N,2)+Math.Pow(p.Ew-d.E,2));
        var nearest=drops.MinBy(Distance)!;
        bool match=nearest.Town.Equals(n.Place,StringComparison.OrdinalIgnoreCase);
        if(!match||Distance(nearest)>1)
            return new($"Check route | nearest drop {nearest.Town}",true);
        return new($"Town Network > {nearest.Town} > local approach",false);
    }
}

// In-memory rehearsal only. Session is a fresh token for each login.
public record Activity(string Character,Guid Session,string Mode,string Checkpoint);
public sealed class Outing {
    readonly Activity saved;
    Notice current;
    bool resumed;
    public Outing(Activity activity,Notice first){
        if(!first.Attend && first.Phase!=Phase.Rally)throw new ArgumentException("Expected an opening");
        saved=activity;current=first;
    }
    public bool Update(Notice n){
        if(resumed||current.Terminal||n.Site!=current.Site||n.At<current.At||n.Phase<current.Phase)return false;
        current=n;return true;
    }
    public Activity? Resume(string character,Guid session,Evidence receipt){
        if(resumed||saved.Character!=character||saved.Session!=session||!current.Terminal||
           Plan.Next(current,receipt)!=Step.Resume)return null;
        resumed=true;
        return saved;
    }
}

public sealed class Opening {
    readonly Dictionary<string,(DateTime At,string Text)> active=new();
    public static string Label(string meta,string state){
        if(meta.Length==0||meta=="0")return "Running | meta unknown";
        var label=meta+(state is "" or "0"?"":" / "+state);
        return new string(label.Where(c=>!char.IsControl(c)).Take(80).ToArray());
    }
    public string Observe(Notice n,Func<string> read){
        if(n.Phase==Phase.Review)return "";
        foreach(var key in active.Where(x=>n.At-x.Value.At>=TimeSpan.FromMinutes(30)).Select(x=>x.Key).ToArray())active.Remove(key);
        if(n.Terminal)return active.Remove(n.Site,out var prior)?prior.Text:"";
        if(active.TryGetValue(n.Site,out var found))return found.Text;
        if(active.Count>=64)active.Remove(active.MinBy(x=>x.Value.At).Key);
        string text=read();
        active[n.Site]=(n.At,text);
        return text;
    }
}

public readonly record struct Pose(uint Cell,float X,float Y){
    public bool Network => Cell>>16==7 && (Cell&65535)>=256;
    public bool Outdoor => (Cell&65535) is >=1 and <=64 && float.IsFinite(X)&&float.IsFinite(Y);
    public double North => (((Cell>>16)&255)*8.0+Y/24.0-1019.5)/10;
    public double East => ((Cell>>24)*8.0+X/24.0-1019.5)/10;
}
public static class Guidance {
    public static string Describe(Notice n,Pose p,bool dead){
        if(n.Phase==Phase.Review)return "";
        if(n.Terminal)return n.SpeakToCaptain?"Confirm Captain reward":"Check personal payout";
        if(dead)return "Recheck event after respawn";
        if(p.Cell==0)return "Waiting for position";
        if(Dereth.Suggest(n).Review)return "Verify destination before departure";
        bool valley=n.Place=="Patriarch's Valley";
        string town=valley?"Eastham":n.Place;
        if(p.Network)return "Town Network | take "+town+" portal";
        if(!p.Outdoor)return "Interior | verify exit before travel";
        if(valley&&n.Phase!=Phase.Rally)return "Defend Captain | confirm valley arrival";
        var target=ChatCoords.Find(valley?ACAI2.Protocol.DreamWeaveEventParser.TulmadaDirections:n.Coordinates);
        if(target.Count!=1)return "Verify destination";
        var dn=target[0].Ns-p.North;var de=target[0].Ew-p.East;
        var yards=Math.Sqrt(dn*dn+de*de)*240;
        if(yards>240)return "Distant | consider Town Network via "+town;
        string label=valley?"Valley portal":"Event center";
        return $"{label} | {yards:F0} yd straight line";
    }
}

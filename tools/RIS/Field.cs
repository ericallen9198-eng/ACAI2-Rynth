using System.Text.RegularExpressions;
namespace RynthIntelligence;

internal record Enemy(uint Id,string Name,int Level,double Range,double Center);
internal sealed class Field {
    public int Limit {get;private set;}=12;
    public int Wisps {get;private set;}
    public double GuardRadius {get;private set;}=40;
    public bool Outside(double distance)=>distance>(Valley?Limit:GuardRadius);
    public bool ShouldFight(bool preferred)=>!Valley||preferred;
    public void Boundary(List<(double E,double N)> points){
        Wisps=0; Limit=Math.Min(Limit,12);
        // Require markers around the announcement, not a cluster on one side.
        var ring=points.Select(p=>(r:Math.Sqrt(p.E*p.E+p.N*p.N),a:Math.Atan2(p.N,p.E)))
            .Where(p=>p.r>=5&&p.r<=100).OrderBy(p=>p.r).ToArray();
        if(ring.Length<4)return;
        double median=ring[ring.Length/2].r;
        var good=ring.Where(p=>Math.Abs(p.r-median)<=median*.25).OrderBy(p=>p.a).ToArray();
        if(good.Length<4)return;
        double edge=100;
        for(int i=0;i<good.Length;i++){
            var x=good[i];var y=good[(i+1)%good.Length];
            double gap=y.a-x.a+(i==good.Length-1?2*Math.PI:0);
            if(gap>Math.PI*.72)return;
            edge=Math.Min(edge,Math.Min(x.r,y.r)*Math.Cos(gap/2));
        }
        GuardRadius=good.Max(p=>p.r)+1;
        Limit=Math.Clamp((int)Math.Floor(edge-3),2,Participation.Leash);
        Wisps=good.Length;
    }
    static readonly Regex words=new(@"[a-z]{3,}",RegexOptions.CultureInvariant);
    static string Singular(string word)=>word.EndsWith("ies")?word[..^3]+"y":word.TrimEnd('s');
    public static string[] Families(string line){
        var s=line.ToLowerInvariant();
        int i=s.LastIndexOf(')');
        if(i<0||!s.EndsWith("pour in!"))return [];
        return words.Matches(s[(i+1)..]).Select(m=>m.Value)
            .Where(w=>w is not ("the" or "and" or "pour" or "with" or "from")).Select(Singular).Distinct().Take(12).ToArray();
    }
    public readonly HashSet<uint> Before=new();
    public string[] Factions=[];
    public bool Started,Valley;
    public void GuardCaptain(){Valley=true;Limit=8;}
    public int Score(Enemy m){
        if(!double.IsFinite(m.Range+m.Center)||!Started||m.Center>40||m.Range>32||m.Id==0||m.Level is >0 and <100)return -1;
        string s=m.Name.ToLowerInvariant();
        if(s.Contains("'s ")||s.Contains("mule")||s.Contains("avatar")||s.Contains("wisp")||s.Contains("tulmada")||s.Contains("envoy"))return -1;
        if(Valley)return s.StartsWith("drifted ",StringComparison.Ordinal)?1000-(int)(m.Range*3):-1;
        bool family=words.Matches(s).Any(w=>Factions.Contains(Singular(w.Value)));
        if((s.Contains("bunny")||s.Contains("rabbit")||s.Contains("chicken")||s.Contains("cow "))&&(!family||m.Level<100))return -1;
        if(Before.Contains(m.Id))return -1;
        if(!family&&(Factions.Length>0||m.Level<100)&&!s.Contains("drift")&&!s.Contains("event "))return -1;
        return (family?2000:0)+Math.Clamp(m.Level,0,1000)+(Before.Contains(m.Id)?0:300)-(int)(m.Range*3);
    }
    public Enemy? Pick(IEnumerable<Enemy> enemies,uint current,int range){
        Enemy? best=null;int score=-1;
        foreach(var e in enemies){
            if(e.Range>range||e.Center>(Valley?range+3:Limit+3))continue;
            var value=Score(e);if(value<0)continue;
            if(e.Id==current)value+=400;
            if(value>score){score=value;best=e;}
        }
        return best;
    }
}

using System.Text;

// Only local, specific diagnostics from the live frame PID. Never retain log lines.
internal sealed class LocalSignals {
    int pid;
    int index=-1;
    long waypoint;
    public bool Progress(long now)=>waypoint>0&&now-waypoint<=12;
    public int Index=>index;
    long offset,door,attack,hazard,nav,stop;
    public bool Door(long now)=>door>0&&now-door<=12;
    public bool Attacking(long now)=>attack>0&&now-attack<=5;
    public bool Avoiding(long now)=>hazard>0&&now-hazard<=45;
    public bool Navigating(long now)=>nav>0&&now-nav<=12;
    public bool Stopped(long now)=>stop>0&&now-stop<=20;
    public void Parse(string line,long now){
        if(!line.Contains("[engine] [Plugin] ",StringComparison.Ordinal))return;
        if(line.Contains("[RynthAi] Hazard: took "))hazard=now;
        if(line.Contains("[RynthAi] Hazard:")&&line.Contains("resuming"))hazard=0;
        if(line.Contains("[RynthAi] Door:"))door=line.Contains("reads open")?0:now;
        if(line.Contains("Combat: state "))attack=line.Contains("enableCombat=True")&&line.Contains("attack=recent")&&line.Contains("action='Combat'")?now:0;
        if(line.Contains("Nav: state ")){
            var pos=line.LastIndexOf(" idx=",StringComparison.Ordinal);
            if(pos>=0&&int.TryParse(line[(pos+5)..].Trim(),out var next)&&next>=0){
                if(index>=0&&next>index)waypoint=now;
                index=next;
            }
            nav=line.Contains("action='Navigating'")?now:0;
            stop=line.Contains("macro=False")?now:0;
        }
    }
    internal static void Test(){
        var s=new LocalSignals();
        s.Parse("[engine] [Plugin] [RynthAi] Hazard: took 17 acid damage",1);
        if(!s.Avoiding(40))throw new Exception("hazard hold");
        s.Parse("[engine] [Plugin] [RynthAi] Hazard: still hurt after 40 s - resuming.",41);
        s.Parse("[engine] [Plugin] [RynthAi] Door: no answer from the server",42);
        if(s.Avoiding(42)||!s.Door(49)||s.Door(60))throw new Exception("door expiry");
        s.Parse("[engine] [Plugin] Combat: state enableCombat=False attack=cold action='Navigating'",61);
        if(s.Attacking(62)||!Situation.Travel("ToJailorOneWait")||Situation.Travel("FightJailorOneWait"))throw new Exception("travel false positive");
        s.Parse("[engine] [Plugin] Combat: state enableCombat=True attack=recent action='Combat'",63);
        if(!s.Attacking(64))throw new Exception("combat");
        s.Parse("[engine] [Plugin] Nav: state macro=True action='Navigating' idx=15",70);
        s.Parse("[engine] [Plugin] Nav: state macro=True action='Navigating' idx=16",71);
        if(!s.Progress(73)||s.Progress(84))throw new Exception("waypoint advancement");
        const string camp="Lugian Assault Drift / AwaitCamp";
        var vault=new RynthIntelligence.Spot(0x01F50224,49,-131,0);
        if(Situation.Camp(camp,vault,false)!="camp-tn"||Situation.Camp(camp,vault,true)!=""||
           Situation.Camp(camp,new(0x00070145,0,0,0),false)!="camp-go"||
           Situation.Camp(camp,new(0x3032001C,83.3f,89.2f,0),false)!=""||
           Situation.Camp(camp,new(0x2C300008,5,182,165),false)!="camp-go"||
           Situation.Camp("Lugian Assault Drift / Fight",vault,false)!=""||Situation.Camp(camp,default,false)!="")throw new Exception("camp scope");
        const string pit="Nexus Crawl Solo / UseGatewayWait",orb="Lugian Assault Drift / RecallGear";
        if(Situation.Assist(pit,"Toe",70,100,0,false)!="kit"||Situation.Assist(pit,"Samm",80,100,0,false)!=""||Situation.Assist(pit,"Toe",50,100,1,true)!=""||Situation.Assist(orb,"Toe",50,100,12,false)!="gear"||Situation.Assist(orb,"Samm",50,100,12,false)!=""||Situation.Assist(orb,"Toe",50,100,4,false)!=""||Situation.Assist("Lugian Assault Drift / Fight","Toe",30,100,90,false)!="")throw new Exception("assist scope");
        if(Situation.Hits("a|job|42|7","a","job",45)!=7||Situation.Hits("a|job|42|7","b","job",45)!=0||Situation.Hits("a|job|42|7","a","job",60)!=0||Situation.Hits("a|job|42|7","a","other",45)!=0)throw new Exception("hit attribution");
        Console.WriteLine("PASS local hazard, native door retry and travel combat evidence");
    }
    public void Read(int process,long now){
        try{
            using var fs=new FileStream($@"C:\Games\RynthCore\Logs\RynthCore.{process}.log",FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
            long end=fs.Length;
            if(pid!=process){pid=process;offset=end;return;}
            if(end==offset)return;
            if(end<offset)offset=0;
            fs.Position=Math.Max(offset,end-32768);
            int count=(int)(end-fs.Position);
            var data=new byte[count];fs.ReadExactly(data);
            int n=Array.LastIndexOf(data,(byte)10)+1;
            if(n==0)return;
            offset=end-count+n;
            foreach(var line in Encoding.UTF8.GetString(data,0,n).Split('\n'))Parse(line,now);
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
}

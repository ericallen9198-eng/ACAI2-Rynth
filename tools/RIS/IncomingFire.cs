using System.Buffers.Binary;
using System.Text;
using System.Text.RegularExpressions;
namespace RynthIntelligence;

// Upper flag bits only. Names, damage amounts and raw messages stay in the client.
internal sealed class IncomingFire {
    public const int Enabled=1<<24, Physical=1<<25, Rear=1<<26, Evade=1<<27, RearEvade=1<<28,
        Spell=1<<29, Resist=1<<30, Watch=1<<31;
    public static int Level(int flags)=>(flags&Rear)!=0?3:(flags&RearEvade)!=0?2:(flags&Watch)!=0?1:0;
    public static string Alert(int flags)=>Level(flags) switch{
        3=>"Red | rear hit",2=>"Orange | rear evade",1=>"Yellow | rear ranged threat",_=>""
    };
    public static string Magic(int flags)=>(flags&(Spell|Resist)) switch{
        Spell=>"Spell hit",Resist=>"Spell resisted",Spell|Resist=>"Spell hit + resist",_=>""
    };
    public static string Describe(int f){
        string p=Alert(f);
        if(p=="")p=(f&Enabled)==0?"physical stream unavailable":"listening";
        if((f&Physical)!=0&&(f&Rear)==0)p+=" | hit, bearing unknown";
        if((f&Evade)!=0&&(f&RearEvade)==0)p+=" | evaded, bearing unknown";
        return Magic(f)==""?p:p+" | "+Magic(f);
    }
    static readonly Regex resist=new(@"^You resist the spell cast by \S.{0,126}$",RegexOptions.CultureInvariant|RegexOptions.NonBacktracking);
    static readonly Regex spell=new(@"^(?:(?:Critical hit!|Overpower!|Sneak Attack!)\s+)*(?:.{1,128} [a-z]+ you for [1-9][\d,.]*[KMBT]? points? with .{1,128}\.(?: Your augmentation allows you to avoid a critical hit!)?|.{1,128} casts .{1,128} and drains [1-9][\d,.]*[KMBT]? points? of your (?:health|stamina|mana)\.|You lose [1-9][\d,.]*[KMBT]? points? of (?:health|stamina|mana) due to .{1,128} casting .{1,128} on you\.?)$",RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(10));
    public int Hits,Evaded,Spells,Resists,RearHits,RearEvades;
    public uint LastMob;
    long spellUntil,resistUntil;
    public void MagicLine(string line,long now){
        if(line.Length>440||line.StartsWith('[')||line.Contains('"')||line.Contains('\n')||line.Contains(" says,"))return;
        line=line.Trim();
        if(line.StartsWith("You resist the spell cast by ")&&resist.IsMatch(line)){Interlocked.Increment(ref Resists);Interlocked.Exchange(ref resistUntil,now+4000);}
        else if(line.Contains(" you for ")||line.Contains(" and drains ")||line.StartsWith("You lose ")){
            try{if(spell.IsMatch(line)){Interlocked.Increment(ref Spells);Interlocked.Exchange(ref spellUntil,now+4000);}}catch(RegexMatchTimeoutException){}
        }
    }
    public readonly record struct PoseAt(Spot Point,float W,float Z,long At){
        public bool Behind(Spot p){
            if(!float.IsFinite(W)||!float.IsFinite(Z)||W*W+Z*Z is <0.8f or >1.2f||
               !(Point.Range(p)<=40))return false;
            double dx=p.X-Point.X+192*((int)(p.Cell>>24)-(int)(Point.Cell>>24));
            double dy=p.Y-Point.Y+192*((int)((p.Cell>>16)&255)-(int)((Point.Cell>>16)&255));
            double d=Math.Sqrt(dx*dx+dy*dy);
            double yaw=2*Math.Atan2(Z,W);
            return d>=10&&(-Math.Sin(yaw)*dx+Math.Cos(yaw)*dy)<-0.5*d;
        }
    }
    internal static string? Attacker(ReadOnlySpan<byte> body,bool evade=false){
        if(body.Length<2)return null;
        int n=BinaryPrimitives.ReadUInt16LittleEndian(body);
        int start=(n+5)&~3;
        if(n is <1 or >128||body.Length<start)return null;
        if(!evade&&(body.Length<start+32||
           BinaryPrimitives.ReadUInt32LittleEndian(body[(start+12)..])==0))return null;
        return Encoding.Latin1.GetString(body.Slice(2,n)).Trim();
    }
    readonly Queue<(string Name,long At,bool Avoided)> pending=new(8);
    PoseAt previous;
    World? radar;
    long scanned,hitUntil,rearUntil;
    uint source,avoidedSource;
    long evadeUntil,avoidedUntil;
    string avoidedLabel="";
    public void Record(ReadOnlySpan<byte> body,long now,bool evade=false){
        if(Attacker(body,evade) is not {Length:>0} name)return;
        lock(pending){
            if(pending.Count>=8)pending.Dequeue();
            pending.Enqueue((name,now,evade));
        }
    }
    public int Step(PoseAt pose,World? sample,Func<uint,string,Spot> locate){
        long now=pose.At;
        if(!pose.Point.Valid||previous.Point.Range(pose.Point)>6||now-previous.At>500){
            lock(pending)pending.Clear();
            radar=null;source=avoidedSource=0;hitUntil=rearUntil=evadeUntil=avoidedUntil=0;
            if(!pose.Point.Valid){Interlocked.Exchange(ref spellUntil,0);Interlocked.Exchange(ref resistUntil,0);}
        }
        if(sample!=null){radar=sample;scanned=now;}
        for(int i=0;i<8;i++){
            (string Name,long At,bool Avoided) e;
            lock(pending){if(!pending.TryDequeue(out e))break;}
            if(now-e.At is <0 or >400||e.At<previous.At)continue;
            if(e.Avoided)Evaded++;else{Hits++;LastMob=0;}
            if(e.Avoided)evadeUntil=now+4000;else hitUntil=now+4000;
            if(radar==null||now-scanned>2700||radar.Inspected<radar.Total||radar.MobOverflow)continue;
            uint found=0,template=0;
            foreach(var o in radar.Items){
                if(!o.Label.Equals(e.Name,StringComparison.OrdinalIgnoreCase))continue;
                if(found!=0||o.Type!=Kind.Mob||o.Template is 39387 or 1008758){found=0;break;}
                found=o.Id;template=o.Template;
            }
            if(found==0)continue;
            var point=locate(found,e.Name);
            if(!e.Avoided&&point.Valid)LastMob=template;
            if(!previous.Behind(point)||!pose.Behind(point))continue;
            if(e.Avoided){RearEvades++;avoidedSource=found;avoidedLabel=e.Name;avoidedUntil=now+4000;continue;}
            RearHits++;source=found;label=e.Name;rearUntil=now+4000;
        }
        previous=pose;
        if(source!=0&&(now>=rearUntil||!pose.Behind(locate(source,label)))){source=0;label="";}
        if(avoidedSource!=0&&(now>=avoidedUntil||!pose.Behind(locate(avoidedSource,avoidedLabel)))){avoidedSource=0;avoidedLabel="";}
        int result=Enabled|(now<hitUntil?Physical:0)|(source!=0?Rear:0)|
            (now<evadeUntil?Evade:0)|(avoidedSource!=0?RearEvade:0)|
            (now<Interlocked.Read(ref spellUntil)?Spell:0)|(now<Interlocked.Read(ref resistUntil)?Resist:0);
        if(radar!=null&&now-scanned<=2700){
            foreach(var o in radar.Items){
                if(o.Type!=Kind.Mob||!(o.Label.EndsWith("hurler",StringComparison.OrdinalIgnoreCase)||
                   o.Label.EndsWith(" Archer",StringComparison.OrdinalIgnoreCase)||o.Label.EndsWith(" Thrower",StringComparison.OrdinalIgnoreCase)))continue;
                if(pose.Behind(o.Point)&&pose.Behind(locate(o.Id,o.Label))){result|=Watch;break;}
            }
        }
        return result;
    }
    string label="";
}

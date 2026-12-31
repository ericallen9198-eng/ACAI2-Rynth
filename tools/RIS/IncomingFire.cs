using System.Buffers.Binary;
using System.Text;
namespace RynthIntelligence;

// Upper flag bits only. Names, damage amounts and raw messages stay in the client.
internal sealed class IncomingFire {
    public const int Enabled=1<<24, Physical=1<<25, Rear=1<<26;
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
    internal static string? Attacker(ReadOnlySpan<byte> body){
        if(body.Length<34)return null;
        int n=BinaryPrimitives.ReadUInt16LittleEndian(body);
        int start=(n+5)&~3;
        if(n is <1 or >128||body.Length<start+32||
           BinaryPrimitives.ReadUInt32LittleEndian(body[(start+12)..])==0)return null;
        return Encoding.Latin1.GetString(body.Slice(2,n)).Trim();
    }
    readonly Queue<(string Name,long At)> pending=new(8);
    PoseAt previous;
    World? radar;
    long scanned,hitUntil,rearUntil;
    uint source;
    public void Record(ReadOnlySpan<byte> body,long now){
        if(Attacker(body) is not {Length:>0} name)return;
        lock(pending){
            if(pending.Count>=8)pending.Dequeue();
            pending.Enqueue((name,now));
        }
    }
    public int Step(PoseAt pose,World? sample,Func<uint,string,Spot> locate){
        long now=pose.At;
        if(!pose.Point.Valid||previous.Point.Range(pose.Point)>6||now-previous.At>500){
            lock(pending)pending.Clear();
            radar=null;source=0;hitUntil=rearUntil=0;
        }
        if(sample!=null){radar=sample;scanned=now;}
        for(int i=0;i<8;i++){
            (string Name,long At) e;
            lock(pending){if(!pending.TryDequeue(out e))break;}
            if(now-e.At is <0 or >400||e.At<previous.At)continue;
            hitUntil=now+4000;
            if(radar==null||now-scanned>2700||radar.Inspected<radar.Total||radar.MobOverflow)continue;
            uint found=0;
            foreach(var o in radar.Items){
                if(!o.Label.Equals(e.Name,StringComparison.OrdinalIgnoreCase))continue;
                if(found!=0||o.Type!=Kind.Mob||o.Template is 39387 or 1008758){found=0;break;}
                found=o.Id;
            }
            if(found==0)continue;
            var point=locate(found,e.Name);
            if(!previous.Behind(point)||!pose.Behind(point))continue;
            source=found;label=e.Name;rearUntil=now+4000;
        }
        previous=pose;
        if(source!=0&&(now>=rearUntil||!pose.Behind(locate(source,label)))){source=0;label="";}
        return Enabled|(now<hitUntil?Physical:0)|(source!=0?Rear:0);
    }
    string label="";
}

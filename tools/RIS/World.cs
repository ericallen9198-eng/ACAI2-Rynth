using System.Buffers.Binary;
using System.Text;
namespace RynthIntelligence;

internal enum Kind { Mob, Player, Portal, Event, OwnMule, OtherMule, OwnPet, OtherPet, Npc, Avatar, Uncertain }
internal readonly record struct Spot(uint Cell,float X,float Y,float Z){
    public bool Valid=>Cell!=0&&float.IsFinite(X)&&float.IsFinite(Y)&&float.IsFinite(Z);
    public bool Outside=>(Cell&65535) is >=1 and <=64;
    public float Range(Spot b){
        if(!Valid||!b.Valid||Outside!=b.Outside||(!Outside&&Cell>>16!=b.Cell>>16))return float.PositiveInfinity;
        float dx=X-b.X+192*((int)(Cell>>24)-(int)(b.Cell>>24));
        float dy=Y-b.Y+192*((int)((Cell>>16)&255)-(int)((b.Cell>>16)&255));
        float dz=Z-b.Z;
        return MathF.Sqrt(dx*dx+dy*dy+dz*dz);
    }
}
internal readonly record struct Nearby(Kind Type,uint Id,uint Template,int Level,Spot Point,float Range,string Label);
internal sealed class World {
    public const int Flag=64,Header=24,Row=76,Max=72,Limit=Header+Max*Row;
    public static readonly int[] Caps=[20,10,8,10,1,3,4,4,8,1,3];
    static readonly string[] keywords=["avatar","wisp","chest","vault","reward","coffer","treasure","cache","tree","tulmada","pillar","rift","envoy","bounty","spoils","strongbox"];
    public readonly List<Nearby> Items=new(Max);
    public int Inspected,Total,ScanUs,PeakUs,Matches;
    // Names used to recognize companions are local only. Never transmit another player's name.
    public static (Kind? Kind,string Label) Identify(uint self,uint flags,uint item,string raw,bool attackable,uint owner){
        if((flags&0x2000)!=0)return (null,"");
        var name=raw.Replace('’','\'').Trim();
        bool player=(flags&8)!=0,creature=(item&16)!=0;
        if(name.EndsWith("'s Mule",StringComparison.OrdinalIgnoreCase)){
            bool mine=name.Equals(Frame.Name(self)+"'s Mule",StringComparison.OrdinalIgnoreCase);
            if(owner!=0&&mine!=(owner==self))return (Kind.Uncertain,"Mule ownership conflict");
            if(mine)return (Kind.OwnMule,owner==self?"Mule (name and owner)":"Mule (exact name)");
            return (Kind.OtherMule,"Other mule");
        }
        if(owner!=0)return owner==self?(Kind.OwnPet,"Own pet (owner ID)"):(Kind.OtherPet,"Other pet (owner ID)");
        if(name.Equals("Allegiance Avatar",StringComparison.OrdinalIgnoreCase))return (Kind.Avatar,"Allegiance Avatar");
        if(player)return (Kind.Player,"");
        if((flags&0x40000)!=0||(item&0x10000)!=0)return (Kind.Portal,name);
        if((flags&0x200)!=0)return (Kind.Npc,name);
        if((flags&0x1000)!=0)return (null,"");
        if((creature||attackable)&&name.Contains("'s ",StringComparison.OrdinalIgnoreCase))
            return (Kind.Uncertain,"Possessive name, owner unknown");
        var category=Classify(flags,name,attackable);
        if(category==Kind.Mob&&item!=0&&!creature)return (Kind.Uncertain,"Attackable non-creature");
        if(category==null&&creature)category=(flags&16)==0?Kind.Npc:Kind.Uncertain;
        return (category,name);
    }
    public static Kind? Classify(uint flags,string label,bool attackable){
        if((flags&0x2000)!=0)return null;
        if((flags&8)!=0)return Kind.Player;
        if((flags&0x40000)!=0)return Kind.Portal;
        if((flags&0x1200)!=0)return null;
        if((flags&16)!=0&&attackable&&!label.Equals("Allegiance Avatar",StringComparison.OrdinalIgnoreCase))return Kind.Mob;
        foreach(var key in keywords){
            int i=label.IndexOf(key,StringComparison.OrdinalIgnoreCase);
            if(i>=0&&(i==0||!char.IsLetter(label[i-1])))return Kind.Event;
        }
        return null;
    }
    readonly int[] counts=new int[Caps.Length];
    public bool MobOverflow;
    public void Add(Nearby obj){
        int k=(int)obj.Type;
        Matches++;
        if(counts[k]<Caps[k]){Items.Add(obj);counts[k]++;return;}
        if(obj.Type==Kind.Mob)MobOverflow=true;
        int replace=-1;float far=obj.Range;
        for(int i=0;i<Items.Count;i++)if(Items[i].Type==obj.Type&&Items[i].Range>far){far=Items[i].Range;replace=i;}
        if(replace>=0)Items[replace]=obj;
    }
    static void Put(Span<byte> b,int i,int v)=>BinaryPrimitives.WriteInt32LittleEndian(b[i..],v);
    static int Get(ReadOnlySpan<byte> b,int i)=>BinaryPrimitives.ReadInt32LittleEndian(b[i..]);
    static void Float(Span<byte> b,int i,float f)=>BinaryPrimitives.WriteSingleLittleEndian(b[i..],f);
    static float Read(ReadOnlySpan<byte> b,int i)=>BinaryPrimitives.ReadSingleLittleEndian(b[i..]);
    public int Encode(Span<byte> b){
        Put(b,0,Items.Count);Put(b,4,Inspected);Put(b,8,Total);Put(b,12,ScanUs);Put(b,16,PeakUs);Put(b,20,Matches);
        foreach(var o in Items){
            var r=b.Slice(Header,Row);r.Clear();
            Put(r,0,(int)o.Type);Put(r,4,(int)o.Id);Put(r,8,(int)o.Template);Put(r,12,o.Level);
            Put(r,16,(int)o.Point.Cell);Float(r,20,o.Point.X);Float(r,24,o.Point.Y);Float(r,28,o.Point.Z);Float(r,32,o.Range);
            if(o.Type!=Kind.Player){
                var label=o.Label.AsSpan();
                Encoding.ASCII.GetBytes(label[..Math.Min(40,label.Length)],r[36..]);
            }
            b=b[Row..];
        }
        return Header+Items.Count*Row;
    }
    public static int Size(ReadOnlySpan<byte> b)=>Get(b,0) is >=0 and <=Max?Get(b,0)*Row:-1;
    public static World? Decode(ReadOnlySpan<byte> b){
        if(b.Length<Header||Size(b)<0||b.Length!=Header+Size(b))return null;
        World w=new(){Inspected=Get(b,4),Total=Get(b,8),ScanUs=Get(b,12),PeakUs=Get(b,16)};
        int matched=Get(b,20);
        if(w.Inspected<0||w.Inspected>w.Total||matched<Get(b,0)||matched>w.Inspected||w.PeakUs<0||w.ScanUs<w.PeakUs)return null;
        for(int i=0;i<Get(b,0);i++){
            var r=b.Slice(Header+i*Row,Row);
            var kind=(Kind)Get(r,0);
            var p=new Spot((uint)Get(r,16),Read(r,20),Read(r,24),Read(r,28));
            float range=Read(r,32);
            if((uint)kind>=Caps.Length||!p.Valid||!(range is >=0 and <=96)||Get(r,4)==0)return null;
            var name=kind==Kind.Player?"Player":Encoding.ASCII.GetString(r[36..]).TrimEnd('\0');
            if(name.Any(char.IsControl))return null;
            w.Add(new(kind,(uint)Get(r,4),(uint)Get(r,8),Get(r,12),p,range,name));
        }
        if(w.Items.Count!=Get(b,0))return null;
        w.Matches=matched;return w;
    }
}

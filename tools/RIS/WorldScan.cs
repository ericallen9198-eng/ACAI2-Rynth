using System.Diagnostics;
using RynthCore.PluginSdk;
namespace RynthIntelligence;

internal sealed class WorldScan {
    uint[] ids=[];
    int cursor,slices;
    Spot origin;
    World? current;
    long next;
    bool failed;
    public World? Step(RynthCoreHost host,uint self,Spot here,long now,bool connected){
        if(failed||!host.HasGetLiveObjectIds)return null;
        if(!connected||!here.Valid||current!=null&&origin.Range(here)>48){
            current=null;ids=[];return null;
        }
        if(current==null&&now<next)return null;
        try{
            long start=Stopwatch.GetTimestamp();
            if(current==null){
                ids=host.GetLiveObjectIds();cursor=slices=0;origin=here;
                current=new World{Total=ids.Length};next=now+2000;
            }
            int end=Math.Min(cursor+384,ids.Length);
            while(cursor<end){
                uint id=ids[cursor++];
                if(id!=0&&id!=self)Inspect(host,self,id,here,current);
                if(cursor%16==0&&Stopwatch.GetElapsedTime(start).TotalMilliseconds>=0.75)break;
            }
            int us=(int)Stopwatch.GetElapsedTime(start).TotalMicroseconds;
            current.ScanUs+=us;current.PeakUs=Math.Max(current.PeakUs,us);
            if(++slices<8&&cursor<ids.Length)return null;
            var result=current;result.Inspected=cursor;
            current=null;ids=[];
            return result;
        }catch(Exception e){
            failed=true;current=null;ids=[];
            host.Log("[RIS] World scan disabled for login | "+e.GetType().Name);
            return null;
        }
    }
    static void Inspect(RynthCoreHost host,uint self,uint id,Spot here,World w){
        if(!host.TryGetObjectOwnershipInfo(id,out var bag,out var equipped,out _)||bag!=0||equipped!=0||
           !host.TryGetObjectPosition(id,out var c,out var x,out var y,out var z))return;
        Spot point=new(c,x,y,z);
        float distance=here.Range(point);
        if(!(distance<=96)||!host.TryGetObjectBitfield(id,out uint flags)||(flags&0x2000)!=0)return;
        host.TryGetObjectName(id,out var raw);
        if(raw.Length>128||raw.Any(char.IsControl))return;
        host.TryGetItemType(id,out var item);
        host.TryGetObjectInstanceIdProperty(id,44,out var owner);
        var (kind,label)=World.Identify(self,flags,item,raw,(flags&16)!=0&&host.ObjectIsAttackable(id),owner);
        if(kind==null)return;
        int level=0;uint template=0;
        if(kind!=Kind.Player)host.TryGetObjectWcid(id,out template);
        if(kind==Kind.Mob)host.TryGetObjectIntProperty(id,25,out level);
        w.Add(new(kind.Value,id,template,level,point,distance,label));
    }
}

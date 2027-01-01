using RynthCore.Plugin.Shared;
using RynthCore.PluginSdk;
using System.Text;
using System.Runtime.InteropServices;
namespace RynthIntelligence;

internal sealed unsafe class EventHost(RynthCoreHost host){
    RynthAiScriptApiV1* Table(){
        var api=(RynthAiScriptApiV1*)host.GetPluginInterface("RynthAi","RynthAi.Script",1);
        return api!=null&&api->Version==1&&api->StructSize>=sizeof(RynthAiScriptApiV1)?api:null;
    }
    string Read(string key,bool expression){
        var api=Table();
        if(api==null||api->GetSetting==null||api->Evaluate==null)return "";
        byte* result=null;
        fixed(byte* p=Encoding.UTF8.GetBytes(key+"\0")){
            int status=expression?api->Evaluate(p,&result):api->GetSetting(p,&result);
            return status==1&&result!=null?Marshal.PtrToStringUTF8((IntPtr)result)??"":"";
        }
    }
    public int PartySize()=>int.TryParse(Read("getfellowshipcount[]",true),out int n)?n:-1;
    public string Get(string key)=>Read(key,false);
    public bool Set(string key,string number)=>int.TryParse(number,out int value)&&
        Read($"rasetsetting[{key},{value}]",true)=="1";
    public bool Run(){
        var api=Table();
        if(api==null||api->SetMacroRunning==null)return false;
        api->SetMacroRunning(1);return true;
    }
    public IEnumerable<uint> Objects(string query){
        var list=Read("listmap["+query+",`wobjectgetid[$1]`]",true);
        if(list.Length<2||list.Length>32768)yield break;
        foreach(var s in list.Trim().Trim('[',']').Split(',',257))
            if(uint.TryParse(s.Trim(),out var id)&&id!=0)yield return id;
    }
    public void Markers(Field field,Destination center){
        List<(double,double)> points=new();
        foreach(uint id in Objects("wobjectfindallbynamerx[`wisp`]")){
            if(!host.TryGetObjectPosition(id,out var cell,out var x,out var y,out _)||
               !host.TryGetObjectName(id,out var label)||!label.Contains("wisp",StringComparison.OrdinalIgnoreCase)||
               !host.TryGetObjectBitfield(id,out var flags)||(flags&(8|16))!=0)continue;
            if(host.TryGetObjectOwnershipInfo(id,out var bag,out var wielder,out _)&&(bag!=0||wielder!=0))continue;
            Pose p=new(cell,x,y);
            if(p.Outdoor)points.Add(((p.East-center.East)*240,(p.North-center.North)*240));
        }
        field.Boundary(points);
    }
    public List<Enemy> Enemies(Destination center,Pose player){
        var result=new List<Enemy>();
        foreach(uint id in Objects("wobjectfindallbyobjectclass[5]")){
            if(!host.TryGetObjectPosition(id,out var cell,out var x,out var y,out _))continue;
            var p=new Pose(cell,x,y);
            double dist=center.Distance(p);
            if(dist>45||!host.TryGetObjectBitfield(id,out var flags)||(flags&(8|16|0x2000))!=16||
               !host.ObjectIsAttackable(id)||!host.TryGetObjectName(id,out var name))continue;
            if(host.TryGetObjectInstanceIdProperty(id,44,out var owner)&&owner!=0)continue;
            host.TryGetObjectIntProperty(id,25,out int level);
            double range=240*Math.Sqrt(Math.Pow(p.North-player.North,2)+Math.Pow(p.East-player.East,2));
            result.Add(new(id,name,level,range,dist));
        }
        return result;
    }
    public bool Select(Enemy e){
        if(!host.HasGetSelectedItemId||!host.HasSetSelectedObjectId||!host.ObjectIsAttackable(e.Id)
           ||!host.TryGetObjectName(e.Id,out var name)||name!=e.Name)return false;
        if(host.GetSelectedItemId()!=e.Id&&!host.SetSelectedObjectId(e.Id))return false;
        return host.GetSelectedItemId()==e.Id;
    }

    public void Survey(RisPlugin.Observation o){
        bool end=o.Stage=="Completed";
        var ids=Objects("wobjectfindallbynamerx[`chest|vault|tree|reward|cache|coffer|treasure|bounty|prize|spoils|strongbox|tulmada`]");
        if(o.Giver.Length>0)ids=Objects("wobjectfindallbynamerx[`^"+o.Giver+"$`]").Concat(ids);
        foreach(var id in ids.Prepend(o.Opened).Prepend(o.Selected).Distinct().Take(64)){
            if(id==0||!host.TryGetObjectPosition(id,out var cell,out var x,out var y,out _)||
               !host.TryGetObjectBitfield(id,out var flags)||(flags&(8|0x40000|0x2000))!=0||
               !host.TryGetObjectOwnershipInfo(id,out var bag,out var wearer,out _)||bag!=0||wearer!=0||
               !host.TryGetObjectWcid(id,out var type)||type==0||!host.TryGetObjectName(id,out var name)||
               name.Length is 0 or >64||name.Any(char.IsControl)||host.ObjectIsAttackable(id)||
               (flags&16)!=0&&name!="Captain Tulmada")continue;
            double d=o.Center.Distance(new(cell,x,y));
            if(!double.IsFinite(d)||d>55)continue;
            if(!end){if(o.Before.Count<128)o.Before.Add(id);continue;}
            if(o.Items.Count>=16||o.Items.ContainsKey(id))continue;
            o.Items[id]=new(id,type,name,o.Ready&&!o.Before.Contains(id),(int)d);o.Dirty=true;
        }
        if(!end)o.Ready=true;
    }
    public int Crates()=>int.TryParse(Read("getitemcountininventorybyname[`Event Crate`]",true),out var count)?count:-1;
    public uint SharedId;
    public uint CaptainId;
    public bool FightingCaptain;
    public string Scan(RewardWatch watch,Destination center,bool valley,out Destination? captain){
        captain=null;
        SharedId=0;int choices=0;uint verified=0;int known=0;
        // Constant expressions only. Inventory results from the name search are excluded below.
        string named=Read("listmap[wobjectfindallbynamerx[`chest|vault|tree|reward|cache|coffer|treasure|bounty|prize|spoils|strongbox|tulmada`],`wobjectgetid[$1]`]",true);
        string misc=Read("listmap[wobjectfindallbyobjectclass[8],`wobjectgetid[$1]`]",true);
        var seen=new HashSet<uint>();
        foreach(var group in new[]{named,misc}){
            foreach(var token in group.Trim().Trim('[',']').Split(',',100)){
                if(seen.Count>=96)break;
                if(!uint.TryParse(token.Trim(),out uint id)||id==0||!seen.Add(id))continue;
                if(!host.TryGetObjectPosition(id,out uint cell,out float x,out float y,out var elevation))continue;
                Pose pose=new(cell,x,y);
                if(!pose.Outdoor||!host.TryGetObjectBitfield(id,out uint flags)||(flags&8)!=0)continue;
                if(host.TryGetObjectOwnershipInfo(id,out uint pack,out uint wearer,out _)&&(pack!=0||wearer!=0))continue;
                if(!host.TryGetObjectName(id,out string name))continue;
                if(valley&&name.Equals("Captain Tulmada",StringComparison.OrdinalIgnoreCase)&&center.Distance(pose)<=180)
                    captain=new("Captain Tulmada",pose.North,pose.East,true);
                if(!host.TryGetObjectWcid(id,out var type))type=0;
                if(valley&&watch.Ended&&ValleyRoute.Contact(name,type,pose,elevation))CaptainId=id;
                if(valley&&type==1008758&&name=="Captain Tulmada"){FightingCaptain=true;if(!watch.Ended)continue;}
                bool cache=watch.Ended&&EventReceipt.Known(name,type)&&center.Distance(pose)<=22&&(flags&(8|16|0x2000|0x40000))==0;
                if(!valley&&(cache||watch.Eligible(id,name,center.Distance(pose),flags))&&!host.ObjectIsAttackable(id)
                   &&host.TryGetObjectOwnershipInfo(id,out var owner,out var equip,out _)&&owner==0&&equip==0){
                    choices++;SharedId=id;if(cache){verified=id;known++;}
                }
                var c=watch.See(id,type,name,center.Distance(pose),flags,false);
                if(c!=null)host.Log($"[RIS] Reward candidate | {c.Name} | id=0x{c.Id:X8} wcid={c.Template} flags=0x{flags:X} cell=0x{cell:X8} {pose.North:F3}N {pose.East:F3}E | {c.Yards:F0} yd from center | newlySeen={c.Late}");
            }
        }
        if(known==1)SharedId=verified;
        if((known!=1&&choices!=1)||seen.Count>=96)SharedId=0;
        if(!watch.Ended&&seen.Count is >0 and <96)watch.BaselineReady=true;
        return named.Length==0&&misc.Length==0?"Object scan unavailable":"";
    }
}

using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using RynthCore.Plugin.Shared;
using ACAI2.Rynth.MapHunt.Core;
using RynthCore.PluginSdk;
namespace ACAI2.Rynth.MapHunt.Plugin;

// The published RynthAi.Script v1 append-only ABI: uint version/size, then 12 Cdecl pointers.
// Offsets match the genuine RynthSuite Plugins/Shared/RynthAiScriptApi.cs (MIT).
internal sealed unsafe class NativeMapHuntBot(RynthCoreHost host):IMapHuntBot
{
    private const string MeshRoute="ACAI2-MapHunt-Step";
    private double recoveryUntil;
    private string? priorNavMin;
    private bool recovering;
    public bool Supported=>host.HasMoveItemExternal&&host.GetPluginInterface("RynthAi","RynthAi.Script",1)!=IntPtr.Zero&&
        host.GetPluginInterface("RynthNav","RynthNav.Path",2)!=IntPtr.Zero;
    public void ObserveRecovery(string text,double now)
    {
        if(text.StartsWith("[RynthAi] Own corpse: travelling",StringComparison.Ordinal)||
            text.StartsWith("[RynthAi] Your corpse is at ",StringComparison.Ordinal))
        {
            if(!recovering)recoveryUntil=now+930;
            recovering=true;
        }
        else if(recovering&&(text.StartsWith("[RynthAi] Own corpse: recovered everything",StringComparison.Ordinal)||
            text.StartsWith("[RynthAi] Own corpse: there was nothing",StringComparison.Ordinal)||
            text.StartsWith("[RynthAi] Own corpse: the server says nothing dropped",StringComparison.Ordinal)||
            text.StartsWith("[RynthAi] Own corpse: travel back ended:",StringComparison.Ordinal)||
            text=="You have retained all your items. You do not need to recover your corpse!"))
            recoveryUntil=now+6;
    }
    public bool RecoveryBusy(double time)
    {
        if(!host.HasIsPortaling||host.IsPortaling())return true;
        string hp=Evaluate("getcharvital_current[1]");
        if(hp=="0"){recovering=true;recoveryUntil=time+930;return true;}
        string? status=host.GetPluginExportJson("RynthNav","RynthNavGetStatusJson");
        if(status!=null)
        {
            using var nav=JsonDocument.Parse(status);
            if(nav.RootElement.TryGetProperty("goto",out var go)&&(go.ValueKind==JsonValueKind.True||
                go.ValueKind==JsonValueKind.Number&&go.TryGetInt32(out int active)&&active!=0))return true;
        }
        recovering&=time<recoveryUntil;
        return recovering;
    }
    public uint OpenContainer=>host.GetGroundContainerId();
    public uint Template(uint item)=>host.TryGetObjectWcid(item,out uint template)?template:0;
    public bool IsCache(uint container)=>host.TryGetObjectName(container,out var name)&&name=="Unearthed Cache";
    private bool? HasItem(uint container,uint item)
    {
        uint[] contents=new uint[256];
        int count=host.GetContainerContents(container,contents);
        return count>=0&&count<=contents.Length?contents.AsSpan(0,count).Contains(item):null;
    }
    public bool Contains(uint container,uint item)=>HasItem(container,item)==true;
    public bool SourceChanged(MapHuntPickup pickup)=>
        host.TryGetObjectIntProperty(pickup.Item,12,out int amount)&&amount>0&&amount<pickup.Amount||
        host.TryGetObjectInstanceIdProperty(pickup.Item,2,out uint owner)&&owner!=0&&owner!=pickup.Container||
        OpenContainer==pickup.Container&&HasItem(pickup.Container,pickup.Item)==false;
    public bool MoveCurrency(uint item)=>host.MoveItemExternal(item,host.GetPlayerId(),0);

    public string? MeshWalk(string folder,double north,double east)
    {
        if(Math.Abs(north)>102.85||Math.Abs(east)>102.85||
            !host.TryGetPlayerPose(out uint cell,out float x,out float y,out float z,out _,out _,out _,out _)||
            (cell&0xffff)>=0x100)return null;
        var api=(RynthNavPathApiV1*)host.GetPluginInterface("RynthNav","RynthNav.Path",2);
        if(api==null||api->Version<2||api->StructSize<sizeof(RynthNavPathApiV1)||api->FindPathEx==null)return null;
        const int max=128;
        double* points=stackalloc double[max*3];
        double* info=stackalloc double[RynthNavPathApiV1.InfoLength];
        int count=0;
        double gx=east*240+24468,gy=north*240+24468;
        int flags=RynthNavPathApiV1.PathAvoidPortals|RynthNavPathApiV1.PathWallClearance|RynthNavPathApiV1.PathQuiet;
        int result=api->FindPathEx((cell>>24)*192d+x,((cell>>16)&255)*192d+y,z,gx,gy,z,flags,25,points,max,&count,info);
        if(result!=RynthNavPathApiV1.ResultOk||count<2||count>max||info[1]!=0)return null;
        var route=new StringBuilder().AppendLine("uTank2 NAV 1.2").AppendLine("4").AppendLine((count-1).ToString());
        string end="";
        for(int i=1;i<count;i++)
        {
            double ns=(points[i*3+1]-24468)/240,ew=(points[i*3]-24468)/240,height=points[i*3+2]/240;
            end=MapHuntGeometry.Number(ns)+"|"+MapHuntGeometry.Number(ew)+"|"+MapHuntGeometry.Number(height);
            if(!MapHuntGeometry.TryCoordinates(end,out _,out _))return null;
            route.AppendLine("0").AppendLine(MapHuntGeometry.Number(ew)).AppendLine(MapHuntGeometry.Number(ns))
                .AppendLine(MapHuntGeometry.Number(height)).AppendLine("0");
        }
        double dx=points[(count-1)*3]-gx,dy=points[(count-1)*3+1]-gy;
        if(dx*dx+dy*dy>4)return null;
        string directory=Path.Combine(folder,"NavProfiles");
        Directory.CreateDirectory(directory);
        string file=Path.Combine(directory,MeshRoute+".nav");
        File.WriteAllText(file+".tmp",route.ToString());
        File.Move(file+".tmp",file,true);
        string? nearest=Setting("NavResumeNearest");
        if(nearest is not ("0" or "1"))return null;
        Evaluate("rasetsetting[NavResumeNearest,0]");
        try{Command("/ra nav load "+MeshRoute+".nav");}
        finally{Evaluate("rasetsetting[NavResumeNearest,"+nearest+"]");}
        if(!string.Equals(Path.GetFileNameWithoutExtension(Setting("CurrentNavPath")),MeshRoute,StringComparison.OrdinalIgnoreCase))return null;
        priorNavMin=Setting("FollowNavMin");
        Evaluate("rasetsetting[FollowNavMin,0.5]");
        Evaluate("rasetsetting[EnableNavigation,1]");
        return end;
    }
    public void FinishMeshWalk()
    {
        if(priorNavMin==null)return;
        string old=priorNavMin;
        priorNavMin=null;
        if(Setting("FollowNavMin")=="0.5"&&double.TryParse(old,System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture,out double radius)&&double.IsFinite(radius)&&radius>=0.5&&radius<=20)
            Evaluate("rasetsetting[FollowNavMin,"+MapHuntGeometry.Number(radius)+"]");
    }
    private byte* Table()
    {
        IntPtr p=host.GetPluginInterface("RynthAi","RynthAi.Script",1);
        if(p==IntPtr.Zero)throw new InvalidOperationException("Enable RynthAi first; its Script interface is unavailable.");
        uint* h=(uint*)p;
        if(h[0]!=1||h[1]<8+12*IntPtr.Size)throw new InvalidOperationException("RynthAi Script interface layout is unsupported.");
        return (byte*)p;
    }
    private IntPtr Function(int slot)
    {
        IntPtr p=*(IntPtr*)(Table()+8+slot*IntPtr.Size);
        if(p==IntPtr.Zero)throw new InvalidOperationException("Required RynthAi Script function is unavailable.");return p;
    }
    public string Evaluate(string expression)
    {
        if(expression.Length>4096)throw new InvalidOperationException("MapHunt expression exceeds its bound.");
        byte[] bytes=Encoding.UTF8.GetBytes(expression+'\0');byte* result=null;
        var f=(delegate* unmanaged[Cdecl]<byte*,byte**,int>)Function(0);
        fixed(byte* p=bytes){if(f(p,&result)!=1)throw new InvalidOperationException("RynthAi expression refused: "+(Marshal.PtrToStringUTF8((IntPtr)result)??"unknown"));}
        return Marshal.PtrToStringUTF8((IntPtr)result)??"";
    }
    public string? Setting(string name)
    {
        byte[] bytes=Encoding.UTF8.GetBytes(name+'\0');byte* result=null;
        var f=(delegate* unmanaged[Cdecl]<byte*,byte**,int>)Function(1);
        fixed(byte* p=bytes){return f(p,&result)==1?Marshal.PtrToStringUTF8((IntPtr)result):null;}
    }
    public bool Running=>((delegate* unmanaged[Cdecl]<int>)Function(4))()!=0;
    public void Command(string command)
    {
        if(!Allowed(command))throw new InvalidOperationException("MapHunt refused a command outside its fixed catalog.");
        byte[] bytes=Encoding.UTF8.GetBytes(command+'\0');var f=(delegate* unmanaged[Cdecl]<byte*,int>)Function(11);
        fixed(byte* p=bytes){if(f(p)!=1)throw new InvalidOperationException("RynthAi did not accept the MapHunt command.");}
    }
    private static bool Allowed(string s)=>s is "/ra stop" or "/ra start" or "/ra meta load MapHunt App.af" or "/ra nav load ACAI2-MapHunt-Step.nav" or "/ub clearmotion" or "/ub setmotion Forward 1" ||
        s.StartsWith("/ub face ",StringComparison.Ordinal)&&double.TryParse(s[9..],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out double n)&&double.IsFinite(n)&&n>=0&&n<360;
    public bool GoTo(double north,double east)
    {
        if(!double.IsFinite(north)||!double.IsFinite(east)||Math.Abs(north)>103||Math.Abs(east)>103)return false;
        return ((delegate* unmanaged[Cdecl]<double,double,int>)Function(6))(north,east)==1;
    }
}

using System.Runtime.InteropServices;
using System.Text;
using ACAI2.Rynth.Core.Keyfer;
using RynthCore.PluginSdk;
namespace ACAI2.Rynth.Plugin;

// Read-only, numeric-only spellname expressions through the stock Script v1 ABI.
// No player/item strings are evaluated and no identification is requested.
internal sealed unsafe class CachedSpellNames(RynthCoreHost host)
{
    private readonly Dictionary<uint,string> names=[];
    public int Budget{get;set;}
    public string? Name(uint id)
    {
        if(names.TryGetValue(id,out var name))return name;
        if(Budget<=0||names.Count>=1024||!host.HasGetPluginInterface)return null;
        Budget--;
        IntPtr table=host.GetPluginInterface("RynthAi","RynthAi.Script",1);
        if(table==IntPtr.Zero||((uint*)table)[0]!=1||((uint*)table)[1]<8+IntPtr.Size)return null;
        var evaluate=(delegate* unmanaged[Cdecl]<byte*,byte**,int>)(*(IntPtr*)((byte*)table+8));
        if(evaluate==null)return null;
        byte[] input=Encoding.UTF8.GetBytes("spellname["+id.ToString(System.Globalization.CultureInfo.InvariantCulture)+"]\0");
        byte* result=null;
        fixed(byte* text=input)
        {
            if(evaluate(text,&result)!=1||result==null)return null;
            int length=0;while(length<=400&&result[length]!=0)length++;
            if(length==0||length>400)return null;
            name=Encoding.UTF8.GetString(new ReadOnlySpan<byte>(result,length));
        }
        if(!CarriedInventoryLedger.Text(name,100))return null;
        names[id]=name;return name;
    }
}

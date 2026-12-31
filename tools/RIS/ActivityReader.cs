using RynthCore.Plugin.Shared;
using RynthCore.PluginSdk;
using System.Runtime.InteropServices;
namespace RynthIntelligence;

static unsafe class ActivityReader {
    static string Read(RynthAiScriptApiV1* api,ReadOnlySpan<byte> expression){
        byte* result=null;
        fixed(byte* key=expression){
            if(api->Evaluate(key,&result)!=1||result==null)return "";
            return Marshal.PtrToStringUTF8((IntPtr)result)?.Trim()??"";
        }
    }
    public static string Portals(RynthCoreHost host){
        var api=(RynthAiScriptApiV1*)host.GetPluginInterface("RynthAi","RynthAi.Script",1);
        if(api==null||api->Version!=1||api->StructSize<sizeof(RynthAiScriptApiV1)||api->Evaluate==null)return "";
        return Read(api,"listmap[wobjectfindallbyobjectclass[14],`wobjectgetid[$1]`]\0"u8);
    }
    public static bool? Running(RynthCoreHost host){
        var api=(RynthAiScriptApiV1*)host.GetPluginInterface("RynthAi","RynthAi.Script",1);
        if(api==null||api->Version!=1||api->StructSize<sizeof(RynthAiScriptApiV1)||api->IsMacroRunning==null||api->SetMacroRunning==null)return null;
        return api->IsMacroRunning() switch{1=>true,0=>false,_=>null};
    }
    public static bool Pause(RynthCoreHost host){
        if(Running(host)!=true)return false;
        var api=(RynthAiScriptApiV1*)host.GetPluginInterface("RynthAi","RynthAi.Script",1);
        if(api==null||api->SetMacroRunning==null)return false;
        api->SetMacroRunning(0);
        return true;
    }
    public static string Eval(RynthCoreHost host,string expression){
        var api=(RynthAiScriptApiV1*)host.GetPluginInterface("RynthAi","RynthAi.Script",1);
        if(api==null||api->Version!=1||api->StructSize<sizeof(RynthAiScriptApiV1)||api->Evaluate==null)return "";
        return Read(api,System.Text.Encoding.UTF8.GetBytes(expression+"\0"));
    }
    public static bool StartDaily(RynthCoreHost host){
        if(Running(host)==null)return false;
        var api=(RynthAiScriptApiV1*)host.GetPluginInterface("RynthAi","RynthAi.Script",1);
        if(api==null||api->SetMacroRunning==null)return false;
        api->SetMacroRunning(1);return true;
    }
    public static string Capture(RynthCoreHost host){
        var api=(RynthAiScriptApiV1*)host.GetPluginInterface("RynthAi","RynthAi.Script",1);
        if(api==null||api->Version!=1||api->StructSize<sizeof(RynthAiScriptApiV1)||
           api->IsMacroRunning==null||api->Evaluate==null)return "RynthAi unavailable";
        if(api->IsMacroRunning()!=1)return "Macro stopped";
        var meta=Read(api,"vtgetmeta[]\0"u8).Replace('\\','/').Split('/')[^1];
        var state=Read(api,"getmetastate[]\0"u8);
        return Opening.Label(meta,state);
    }
}

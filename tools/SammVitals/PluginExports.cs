using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using RynthCore.PluginCore;
using RynthCore.PluginSdk;

namespace SammVitals;

// Public RynthCore C ABI. Same exports can be discovered by the CoreCLR engine.
public static unsafe class PluginExports
{
    private static readonly RynthPluginRuntime<VitalsPlugin> Runtime = new();
    private static readonly IntPtr Name = Marshal.StringToHGlobalAnsi("SammVitals");
    private static readonly IntPtr Version = Marshal.StringToHGlobalAnsi(VitalsPlugin.Version);
    [UnmanagedCallersOnly(EntryPoint="RynthPluginInit",CallConvs=[typeof(CallConvCdecl)])]
    public static int Init(RynthCoreApiNative* api) { try { return Runtime.Init(api); } catch { return 1; } }
    [UnmanagedCallersOnly(EntryPoint="RynthPluginShutdown",CallConvs=[typeof(CallConvCdecl)])]
    public static void Shutdown() { try { Runtime.Shutdown(); } catch { } }
    [UnmanagedCallersOnly(EntryPoint="RynthPluginName",CallConvs=[typeof(CallConvCdecl)])]
    public static IntPtr GetName() => Name;
    [UnmanagedCallersOnly(EntryPoint="RynthPluginVersion",CallConvs=[typeof(CallConvCdecl)])]
    public static IntPtr GetVersion() => Version;
    [UnmanagedCallersOnly(EntryPoint="RynthPluginOnLoginComplete",CallConvs=[typeof(CallConvCdecl)])]
    public static void Login() { try { Runtime.OnLoginComplete(); } catch { } }
    [UnmanagedCallersOnly(EntryPoint="RynthPluginOnLogout",CallConvs=[typeof(CallConvCdecl)])]
    public static void Logout() { try { Runtime.OnLogout(); } catch { } }
    [UnmanagedCallersOnly(EntryPoint="RynthPluginTick",CallConvs=[typeof(CallConvCdecl)])]
    public static void Tick() { try { Runtime.OnTick(); } catch { } }

    [UnmanagedCallersOnly(EntryPoint="RynthPluginOnServerMessage",CallConvs=[typeof(CallConvCdecl)])]
    public static void Message(uint opcode,byte* data,int length)
    {
        try {
            var msg=RynthCore.PluginSdk.Net.ServerMessage.FromCallback(opcode,data,length);
            if(msg.IsGameEvent) Runtime.Plugin?.Receive(msg.EventType,msg.EventBody);
        } catch { }
    }
}
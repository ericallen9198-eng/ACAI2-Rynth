using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using RynthCore.PluginCore;
using RynthCore.PluginSdk;

namespace NavRecorder;

// Public RynthCore C ABI. Same exports can be discovered by the CoreCLR engine.
public static unsafe class PluginExports
{
    private static readonly RynthPluginRuntime<RecorderPlugin> Runtime = new();
    private static readonly IntPtr Name = Marshal.StringToHGlobalAnsi("NavRecorder");
    private static readonly IntPtr Version = Marshal.StringToHGlobalAnsi(RecorderPlugin.Version);
    [UnmanagedCallersOnly(EntryPoint="RynthPluginGetSectionsJson",CallConvs=[typeof(CallConvCdecl)])]
    public static IntPtr Sections() { try { return RecorderPlugin.Manifest; } catch { return IntPtr.Zero; } }
    [UnmanagedCallersOnly(EntryPoint="RynthPluginRenderEmbed",CallConvs=[typeof(CallConvCdecl)])]
    public static int Embed(byte* surface,float width,float height,float* wantWidth,float* wantHeight)
    {
        if(wantWidth!=null)*wantWidth=0;if(wantHeight!=null)*wantHeight=0;
        try { return Runtime.Plugin?.RenderEmbedded(Marshal.PtrToStringUTF8((IntPtr)surface),width,height)??0; } catch { return -2; }
    }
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
}

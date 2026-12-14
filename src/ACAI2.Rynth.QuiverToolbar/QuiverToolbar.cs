using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using RynthCore.PluginCore;
using RynthCore.PluginSdk;

namespace ACAI2.Rynth.QuiverToolbar;

public static unsafe class PluginExports
{
    private static readonly RynthPluginRuntime<QuiverLauncher> Runtime = new();
    private static readonly IntPtr Name = Marshal.StringToCoTaskMemUTF8("QuiverTender.Toolbar");
    private static readonly IntPtr Version = Marshal.StringToCoTaskMemUTF8("2.0.0");

    [UnmanagedCallersOnly(EntryPoint = "RynthPluginGetSectionsJson", CallConvs = [typeof(CallConvCdecl)])]
    public static IntPtr Sections() => QuiverLauncher.Window.Manifest;

    [UnmanagedCallersOnly(EntryPoint = "RynthPluginRenderEmbed", CallConvs = [typeof(CallConvCdecl)])]
    public static int Embed(byte* surface, float width, float height, float* wantWidth, float* wantHeight)
    {
        if (wantWidth != null) *wantWidth = 0;
        if (wantHeight != null) *wantHeight = 0;
        try
        {
            var launcher = Runtime.Plugin;
            return launcher == null ? 0 : QuiverLauncher.Window.Draw(
                Marshal.PtrToStringUTF8((IntPtr)surface), width, height, launcher.Draw);
        }
        catch { return -2; }
    }

    [UnmanagedCallersOnly(EntryPoint = "RynthPluginInit", CallConvs = [typeof(CallConvCdecl)])]
    public static int Init(RynthCoreApiNative* api)
    {
        try { return Runtime.Init(api); }
        catch { return 1; }
    }

    [UnmanagedCallersOnly(EntryPoint = "RynthPluginShutdown", CallConvs = [typeof(CallConvCdecl)])]
    public static void Shutdown() => Runtime.Shutdown();

    [UnmanagedCallersOnly(EntryPoint = "RynthPluginName", CallConvs = [typeof(CallConvCdecl)])]
    public static IntPtr GetName() => Name;

    [UnmanagedCallersOnly(EntryPoint = "RynthPluginVersion", CallConvs = [typeof(CallConvCdecl)])]
    public static IntPtr GetVersion() => Version;

    [UnmanagedCallersOnly(EntryPoint = "RynthPluginTick", CallConvs = [typeof(CallConvCdecl)])]
    public static void Tick() => Runtime.OnTick();

    [UnmanagedCallersOnly(EntryPoint = "RynthPluginRenderOverlay", CallConvs = [typeof(CallConvCdecl)])]
    public static void RenderOverlay() => Runtime.OnRender();

    [UnmanagedCallersOnly(EntryPoint = "RynthPluginRender", CallConvs = [typeof(CallConvCdecl)])]
    public static void Render() => Runtime.OnRender();


    [UnmanagedCallersOnly(EntryPoint = "RynthPluginOnLogout", CallConvs = [typeof(CallConvCdecl)])]
    public static void Logout() => Runtime.OnLogout();
    [UnmanagedCallersOnly(EntryPoint = "RynthPluginOnCombatDamage", CallConvs = [typeof(CallConvCdecl)])]
    public static void CombatDamage(uint damage, uint type, uint critical, uint attacker)
        => Runtime.OnCombatDamage(damage, type, critical, attacker);

    [UnmanagedCallersOnly(EntryPoint = "RynthPluginOnKillNotification", CallConvs = [typeof(CallConvCdecl)])]
    public static void Kill(IntPtr text) => Runtime.OnKillNotification(text);
}

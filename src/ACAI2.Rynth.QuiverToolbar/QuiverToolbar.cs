using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using ACAI2.Rynth.Ui;
using ImGuiNET;
using RynthCore.PluginCore;
using RynthCore.PluginSdk;

namespace ACAI2.Rynth.QuiverToolbar;

public sealed class QuiverLauncher : RynthPluginBase
{
    internal static readonly ToolbarWindow Window = new("quiver-tender", "Quiver Tender", "\uE532", 330, 245);
    public override uint MinimumApiVersion => 92;

    private int request;

    internal void Draw()
    {
        if (ImGui.Button("Open Quiver Tender"))
            Interlocked.Exchange(ref request, 1);
        if (ImGui.Button("Open arrow HUD"))
            Interlocked.Exchange(ref request, 2);
    }

    public override void OnLogout() => Interlocked.Exchange(ref request, 0);

    public override void OnTick()
    {
        int action = Interlocked.Exchange(ref request, 0);
        if (action == 0 || !Host.HasGetPlayerId || Host.GetPlayerId() == 0 || !Host.HasInvokeChatParser)
            return;

        Host.InvokeChatParser(action == 1 ? "/quiver" : "/quiverhud");
    }
}

public static unsafe class PluginExports
{
    private static readonly RynthPluginRuntime<QuiverLauncher> Runtime = new();
    private static readonly IntPtr Name = Marshal.StringToCoTaskMemUTF8("QuiverTender.Toolbar");
    private static readonly IntPtr Version = Marshal.StringToCoTaskMemUTF8("1.0.1");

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

    [UnmanagedCallersOnly(EntryPoint = "RynthPluginOnLogout", CallConvs = [typeof(CallConvCdecl)])]
    public static void Logout() => Runtime.OnLogout();
}

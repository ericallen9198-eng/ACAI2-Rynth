using System.Globalization;
using System.Numerics;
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

    private const string CountCommand = "/quiverhudcount ";
    private int request;
    private HudSample? sample;
    private sealed record HudSample(uint Character, int Count, long SeenAt);

    internal void Draw()
    {
        if (ImGui.Button("Open Quiver Tender"))
            Interlocked.Exchange(ref request, 1);
        if (ImGui.Button("Toggle quiver HUD"))
            Interlocked.Exchange(ref request, 2);
    }

    public override void OnLogout()
    {
        Interlocked.Exchange(ref request, 0);
        Volatile.Write(ref sample, null);
    }

    public override void OnChatBarEnter(string? text, ref int eat)
    {
        if (text == null || !text.StartsWith(CountCommand, StringComparison.Ordinal))
            return;
        eat = 1;
        uint character = Host.HasGetPlayerId ? Host.GetPlayerId() : 0;
        Volatile.Write(ref sample, character != 0
            && int.TryParse(text.AsSpan(CountCommand.Length), NumberStyles.None, CultureInfo.InvariantCulture, out int count)
            ? new HudSample(character, count, Environment.TickCount64)
            : null);
    }

    public override void OnRender()
    {
        var current = Volatile.Read(ref sample);
        if (current == null || Environment.TickCount64 - current.SeenAt > 8500)
            return;
        QuiverHud.Draw(current.Count);
    }

    public override void OnTick()
    {
        uint character = Host.HasGetPlayerId ? Host.GetPlayerId() : 0;
        var current = Volatile.Read(ref sample);
        if (current != null && current.Character != character)
            Interlocked.CompareExchange(ref sample, null, current);

        int action = Interlocked.Exchange(ref request, 0);
        if (action == 0 || character == 0 || !Host.HasInvokeChatParser)
            return;

        Host.InvokeChatParser(action == 1 ? "/quiver" : "/quiverhudnative");
    }
}

public static unsafe class PluginExports
{
    private static readonly RynthPluginRuntime<QuiverLauncher> Runtime = new();
    private static readonly IntPtr Name = Marshal.StringToCoTaskMemUTF8("QuiverTender.Toolbar");
    private static readonly IntPtr Version = Marshal.StringToCoTaskMemUTF8("1.0.4");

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

    [UnmanagedCallersOnly(EntryPoint = "RynthPluginOnChatBarEnter", CallConvs = [typeof(CallConvCdecl)])]
    public static void Chat(IntPtr text, IntPtr eat) => Runtime.OnChatBarEnter(text, eat);

    [UnmanagedCallersOnly(EntryPoint = "RynthPluginOnLogout", CallConvs = [typeof(CallConvCdecl)])]
    public static void Logout() => Runtime.OnLogout();
}

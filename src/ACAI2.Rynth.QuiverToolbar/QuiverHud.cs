using System.Globalization;
using System.Numerics;
using ImGuiNET;

namespace ACAI2.Rynth.QuiverToolbar;

internal static class QuiverHud
{
    private const uint Shadow = 0xB8000000;
    private const uint Leather = 0xFF3E3861;
    private const uint LeatherLight = 0xFF615489;
    private const uint Gold = 0xFF78B7E8;
    private const uint Edge = 0xFF47688C;
    private const uint Feather = 0xFFBEDB89;
    private const uint Ivory = 0xFFF0F3FA;

    internal static void Draw(int count)
    {
        const ImGuiWindowFlags flags = ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoBackground |
            ImGuiWindowFlags.NoDocking | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoFocusOnAppearing |
            ImGuiWindowFlags.NoNav;
        var text = count.ToString("N0", CultureInfo.InvariantCulture);
        float scale = ImGui.GetFontSize() / 15f;
        var size = new Vector2(39 * scale + ImGui.CalcTextSize(text).X, 40 * scale);
        ImGui.SetNextWindowPos(new Vector2(48, 165), ImGuiCond.FirstUseEver);
        ImGui.SetNextWindowSize(size, ImGuiCond.Always);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        bool visible = ImGui.Begin("###QuiverTenderCount", flags);
        try
        {
            if (!visible) return;
            ImGui.InvisibleButton("##DragQuiver", size);
            if (ImGui.IsItemActive() && ImGui.IsMouseDragging(ImGuiMouseButton.Left))
            {
                var limit = Vector2.Max(Vector2.Zero, ImGui.GetIO().DisplaySize - size);
                ImGui.SetWindowPos(Vector2.Clamp(ImGui.GetWindowPos() + ImGui.GetIO().MouseDelta, Vector2.Zero, limit));
            }

            Vector2 origin = ImGui.GetWindowPos();
            Vector2 At(float x, float y) => origin + new Vector2(x, y) * scale;
            var draw = ImGui.GetWindowDrawList();

            draw.AddQuadFilled(At(11, 16), At(33, 22), At(22, 39), At(12, 37), Shadow);
            int arrows = Math.Clamp(count / 1000, 0, 5);
            if (arrows >= 4) Shaft(draw, At(7, 4), At(17, 25), At(3, 8), At(10, 12), scale);
            if (arrows >= 5) Shaft(draw, At(27, 0), At(24, 24), At(23, 6), At(31, 7), scale);
            if (arrows >= 2) Shaft(draw, At(12, 8), At(18, 27), At(7, 12), At(15, 15), scale);
            if (arrows >= 3) Shaft(draw, At(31, 6), At(25, 25), At(25, 11), At(34, 13), scale);
            if (arrows >= 1) Shaft(draw, At(22, 3), At(23, 25), At(17, 11), At(26, 10), scale);

            draw.AddQuadFilled(At(10, 16), At(32, 20), At(21, 38), At(11, 34), Leather);
            draw.AddTriangleFilled(At(12, 18), At(22, 20), At(12, 33), LeatherLight);
            draw.AddQuadFilled(At(10, 15), At(33, 19), At(31, 23), At(10, 19), Gold);
            draw.AddLine(At(11, 19), At(31, 23), Edge, scale);
            draw.AddQuadFilled(At(11, 30), At(24, 34), At(22, 37), At(11, 33), Gold);
            draw.AddLine(At(18, 21), At(16, 31), Gold, scale);
            draw.AddCircleFilled(At(19, 24), 1.2f * scale, Ivory);

            var label = At(37, 20) - new Vector2(0, ImGui.GetTextLineHeight() * 0.5f);
            draw.AddText(label + new Vector2(scale, scale), Shadow, text);
            draw.AddText(label, Ivory, text);
        }
        finally
        {
            ImGui.End();
            ImGui.PopStyleVar();
        }
    }

    private static void Shaft(ImDrawListPtr draw, Vector2 tip, Vector2 end, Vector2 left, Vector2 right, float scale)
    {
        draw.AddLine(tip, end, Gold, 1.5f * scale);
        draw.AddTriangleFilled(tip, left, right, Feather);
        draw.AddLine(tip, (left + right) * 0.5f, Ivory, scale);
    }
}

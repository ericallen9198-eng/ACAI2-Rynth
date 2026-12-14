using System.Globalization;
using System.Numerics;
using ImGuiNET;

namespace ACAI2.Rynth.QuiverToolbar;

internal static class QuiverHud
{
    private const int SpriteWidth = 36, SpriteHeight = 34;
    private const uint Shadow = 0xDD100D0A, Ivory = 0xFFFAF3E9;
    private static readonly uint[] Leather = LoadLeather();

    private static uint[] LoadLeather()
    {
        using var stream = typeof(QuiverHud).Assembly.GetManifestResourceStream("QuiverTender.FieldLeather")
            ?? throw new InvalidOperationException("Field Leather artwork is missing.");
        using var reader = new BinaryReader(stream);
        var colors = new uint[SpriteWidth * SpriteHeight];
        for (int i = 0; i < colors.Length; i++)
            colors[i] = reader.ReadUInt32();
        return colors;
    }

    internal static void Draw(int? count)
    {
        const ImGuiWindowFlags flags = ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoBackground |
            ImGuiWindowFlags.NoDocking | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoFocusOnAppearing |
            ImGuiWindowFlags.NoNav;
        string text = count?.ToString("N0", CultureInfo.InvariantCulture) ?? "–";
        float scale = ImGui.GetFontSize() / 15f;
        float digit = ImGui.CalcTextSize("8").X;
        float comma = ImGui.CalcTextSize(",").X;
        float textWidth = text.Sum(ch => ch == ',' ? comma : digit);
        float field = Math.Max(textWidth, digit * 4 + comma);
        var size = new Vector2(46 * scale + field, 47 * scale);
        ImGui.SetNextWindowPos(new Vector2(48, 165), ImGuiCond.FirstUseEver);
        ImGui.SetNextWindowSize(size, ImGuiCond.Always);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        bool visible = ImGui.Begin("###QuiverTenderCount", flags);
        try
        {
            if (!visible)
                return;
            ImGui.InvisibleButton("##DragQuiver", size);
            if (ImGui.IsItemActive() && ImGui.IsMouseDragging(ImGuiMouseButton.Left))
            {
                Vector2 limit = Vector2.Max(Vector2.Zero, ImGui.GetIO().DisplaySize - size);
                ImGui.SetWindowPos(Vector2.Clamp(ImGui.GetWindowPos() + ImGui.GetIO().MouseDelta, Vector2.Zero, limit));
            }

            var draw = ImGui.GetWindowDrawList();
            Vector2 origin = ImGui.GetWindowPos();
            Vector2 At(float x, float y) => origin + new Vector2(x, y) * scale;
            for (int y = 0; y < SpriteHeight; y++)
            {
                for (int x = 0; x < SpriteWidth; x++)
                {
                    uint color = Leather[y * SpriteWidth + x];
                    if ((color >> 24) > 20)
                        draw.AddRectFilled(At(x, y + 12), At(x + 1, y + 13), color);
                }
            }

            int arrows = Math.Clamp((count ?? 0) / 1000, 0, 5);
            for (int i = 0; i < arrows; i++)
            {
                // Fletching fans out from the dark interior of the brass mouth.
                float spread = i - (arrows - 1) * 0.5f;
                float tipX = 33 + spread * 3.3f;
                float tipY = 2 + MathF.Abs(spread) * 2;
                Vector2 tip = At(tipX, tipY), end = At(28 + spread * 0.8f, 16 + spread * 0.55f);
                draw.AddLine(tip, end, Shadow, 2.1f * scale);
                draw.AddLine(tip, end, 0xFF7C9AB9, 1.15f * scale);
                draw.AddTriangleFilled(At(tipX, tipY + 1), At(tipX - 4, tipY + 6),
                    At(tipX - 2.2f, tipY + 7.6f), 0xFFE1D3BF);
            }

            Vector2 label = At(44, 24) + new Vector2(field - textWidth, -ImGui.GetTextLineHeight() * 0.5f);
            foreach (char ch in text)
            {
                string glyph = ch.ToString();
                float advance = ch == ',' ? comma : digit;
                Vector2 at = label + new Vector2((advance - ImGui.CalcTextSize(glyph).X) / 2f, 0);
                draw.AddText(at + new Vector2(scale, scale), Shadow, glyph);
                draw.AddText(at, Ivory, glyph);
                label.X += advance;
            }
        }
        finally
        {
            ImGui.End();
            ImGui.PopStyleVar();
        }
    }
}

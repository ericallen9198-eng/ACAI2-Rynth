using System.Numerics;
using ImGuiNET;
namespace RynthIntelligence;

// A tiny embedded rendition of Brand/Rook.png. No render-thread file or texture uploads.
internal static class RookMark {
    readonly record struct Pixel(int X,int Y,uint Color);
    static readonly Pixel[] pixels=Load();
    static Pixel[] Load(){
        using var stream=typeof(RookMark).Assembly.GetManifestResourceStream("RIS.Rook24");
        if(stream==null||stream.Length!=24*24*4)return [];
        using var reader=new BinaryReader(stream);
        List<Pixel> result=new();
        for(int y=0;y<24;y++)for(int x=0;x<24;x++){
            var color=reader.ReadUInt32();
            if((color>>24)>8)result.Add(new(x,y,color));
        }
        return result.ToArray();
    }
    internal static void Header(float w,string state,Vector4 tint,Vector4 mint,Action expand,Action close,bool details){
        float em=ImGui.GetFontSize();
        float side=MathF.Round(em*2);
        var pos=ImGui.GetCursorScreenPos();
        var draw=ImGui.GetWindowDrawList();
        if(pixels.Length!=0){
            draw.PrimReserve(6*pixels.Length,4*pixels.Length);
            float step=side/24;
            foreach(var p in pixels)
                draw.PrimRect(pos+new Vector2(p.X*step,p.Y*step),pos+new Vector2((p.X+1)*step,(p.Y+1)*step),p.Color);
        }
        var text=pos+new Vector2(side+em*.42f,(side-em)*.5f);
        string title="RIS  /  EVENT DIRECTOR";
        float button=em*1.55f, gap=MathF.Round(em*.3f);
        float right=pos.X+w-2*button-gap;
        float status=right-ImGui.CalcTextSize(state).X-em*.75f;
        if(text.X+ImGui.CalcTextSize(title).X+em*.5f>status)title="RIS";
        draw.AddText(text,ImGui.ColorConvertFloat4ToU32(mint),title);
        draw.AddText(new(status,text.Y),ImGui.ColorConvertFloat4ToU32(tint),state);
        ImGui.SetCursorScreenPos(new(right,pos.Y+(side-button)*.5f));
        if(ImGui.Button(details?"-##details":"+##details",new(button,button)))expand();
        ImGui.SameLine(0,gap);
        if(ImGui.Button("x##ris",new(button,button)))close();
        ImGui.SetCursorScreenPos(pos);
        ImGui.Dummy(new(w,side));
    }
}

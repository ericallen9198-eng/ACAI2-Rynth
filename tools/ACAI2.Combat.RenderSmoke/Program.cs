using System.Numerics;
using System.Reflection;
using ACAI2.Rynth.Combat.Core;
using ACAI2.Rynth.Combat.Plugin;
using ImGuiNET;

// Isolated synthetic Windows test process, not a second context in the game.
// Production uses only Rynth's existing context and never calls CreateContext.
int checks=0;
void Check(bool ok,string message){if(!ok)throw new Exception(message);checks++;}
IntPtr context=ImGui.CreateContext();
try
{
    var io=ImGui.GetIO();io.DisplaySize=new(1920,1080);io.DeltaTime=1/60f;io.Fonts.AddFontDefault();
    io.Fonts.GetTexDataAsRGBA32(out IntPtr pixels,out int width,out int height,out int bytes);
    Check(pixels!=IntPtr.Zero&&width>0&&height>0,"Real font atlas did not build");io.Fonts.SetTexID((IntPtr)1);
    var method=typeof(CombatPlugin).Assembly.GetType("ACAI2.Rynth.Combat.Plugin.ThemedSctRenderer",true)!.GetMethod("TryDraw",BindingFlags.Public|BindingFlags.Static)!;
    foreach(string pattern in SctTheme.Patterns)
    foreach(double age in new[]{.04,.18,.55,1.1})
    {
        var theme=SctTheme.Builtin();var a=new Appearance{FloatingTheme="EmpyreanGold",ThemeMotion=pattern};
        ImGui.NewFrame();var draw=ImGui.GetForegroundDrawList();var layout=new FloatLayout(io.DisplaySize,new(960,702));
        int budget=SctVisuals.FrameParticleBudget;int handled=0;
        var samples=new[]{("Critical",false,true,1428L),("Taken",true,true,520L),("Healing",true,false,240L),("Fire",false,false,512L),("Cold",false,false,438L),("Electrical",false,false,624L),("Nether",false,false,790L),("Acid",false,false,355L),("Resist",true,false,0L),("Sneak",false,false,300L)};
        for(int i=0;i<samples.Length;i++)
        {
            var (kind,incoming,critical,amount)=samples[i];var e=new FloatEvent(i+1,0,kind,kind=="Resist"?"RESIST":"","Synthetic",amount,1,i%4,incoming,critical);
            object[] drawArgs=[draw,e,age,io.DisplaySize,a,theme,layout,IntPtr.Zero,IntPtr.Zero,budget,SctVisuals.FrameVertexBudget];
            if((bool)method.Invoke(null,drawArgs)!)handled++;budget=(int)drawArgs[9];
        }
        ImGui.Render();Check(handled==samples.Length,"Known theme samples were not handled");
        Check(budget>=0&&budget<=SctVisuals.FrameParticleBudget,"Particle budget overflow");
        Check(draw.VtxBuffer.Size>0&&draw.VtxBuffer.Size<=SctVisuals.FrameVertexBudget,"Native geometry empty or beyond draw budget");
        for(int i=0;i<draw.VtxBuffer.Size;i++)Check(float.IsFinite(draw.VtxBuffer[i].pos.X)&&float.IsFinite(draw.VtxBuffer[i].pos.Y),"Non-finite native draw vertex");
    }
    {
        var theme=SctTheme.Builtin();theme.Particles.Style="off";theme.Font.StrokeWidth=0;theme.Font.ShadowBlur=0;theme.Font.GlowStrength=0;theme.Motion.ShowIcons=false;
        var a=new Appearance{FloatingTheme="EmpyreanGold"};ImGui.NewFrame();var draw=ImGui.GetForegroundDrawList();var layout=new FloatLayout(io.DisplaySize,new(960,702));
        var e=new FloatEvent(1,0,"Critical","","Synthetic",1428,1,0,false,true);
        object[] drawArgs=[draw,e,.25,io.DisplaySize,a,theme,layout,IntPtr.Zero,IntPtr.Zero,SctVisuals.FrameParticleBudget,SctVisuals.FrameVertexBudget];method.Invoke(null,drawArgs);
        uint core=ImGui.ColorConvertFloat4ToU32(theme.Events["crit"].Primary);bool center=false;
        for(int i=0;i<draw.VtxBuffer.Size;i++)center|=draw.VtxBuffer[i].col==core;
        Check(center,"Hot-core glyph geometry lost its bright center");
        for(int i=0;i<draw.IdxBuffer.Size;i++)Check(draw.IdxBuffer[i]<draw.VtxBuffer.Size,"Hot-core glyph index outside vertex buffer");ImGui.Render();
    }
    // Exercise the actual Classic renderer at the small archer sizes and both Raven hit strengths.
    foreach(float size in new[]{12f,23f,42f})
    {
        var panelType=typeof(CombatPlugin).Assembly.GetType("ACAI2.Rynth.Combat.Plugin.CombatPanel",true)!;
        var panel=Activator.CreateInstance(panelType,true)!;
        var a=new Appearance{FontSize=size,RegularScale=.6f};
        var samples=new[]{new FloatEvent(1,0,"Sneak","SNEAK","Synthetic",1,1,0),new FloatEvent(2,0,"Sneak","SNEAK","Synthetic",9,3,1),new FloatEvent(3,0,"RavenFury","RAVEN FURY","Synthetic",3062,1,2),new FloatEvent(4,0,"RavenFury","RAVEN FURY","Synthetic",12500,1,3,false,true)};
        ImGui.NewFrame();var draw=ImGui.GetForegroundDrawList();
        panelType.GetMethod("Floating",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(panel,[a,samples,io.DisplaySize,.18,IntPtr.Zero,IntPtr.Zero]);
        panelType.GetMethod("BloodMeter",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(panel,[a,CombatView.Empty with{Blood=new(5,52,0)},io.DisplaySize,.18]);
        ImGui.Render();Check(draw.VtxBuffer.Size>0&&draw.VtxBuffer.Size<60000,"Classic Raven/small sneak geometry escaped bound");
        bool finite=true;for(int i=0;i<draw.VtxBuffer.Size;i++)finite&=float.IsFinite(draw.VtxBuffer[i].pos.X+draw.VtxBuffer[i].pos.Y);
        Check(finite,"Classic Raven/small sneak has non-finite geometry");
        Check(!io.WantCaptureMouse,"Locked blood meter captured game clicks");
    }
    // Extreme allowed theme parameters remain bounded when the full native stream is busy.
    {
        var theme=SctTheme.Builtin();theme.Particles.Density=2;theme.Particles.Style="supernova";
        var a=new Appearance{FloatingTheme="EmpyreanGold",FontSize=42};ImGui.NewFrame();var draw=ImGui.GetForegroundDrawList();
        var layout=new FloatLayout(io.DisplaySize,new(960,702));int budget=SctVisuals.FrameParticleBudget;
        for(int i=0;i<48;i++)
        {
            var e=new FloatEvent(i+1,0,i%2==0?"Critical":"Taken","","Synthetic",99999,1,i%4,i%2!=0,true);
            object[] drawArgs=[draw,e,.18,io.DisplaySize,a,theme,layout,IntPtr.Zero,IntPtr.Zero,budget,SctVisuals.FrameVertexBudget];method.Invoke(null,drawArgs);budget=(int)drawArgs[9];
        }
        ImGui.Render();Check(budget>=0&&draw.VtxBuffer.Size<=SctVisuals.FrameVertexBudget,"Peak theme exceeded its geometry/particle budget");
    }
    {
        var theme=SctTheme.Builtin();theme.Font.Size=12;theme.Particles.Style="off";theme.Font.GlowStrength=0;
        foreach(var style in theme.Events.Values){style.Prefix="ABCDEFGHIJKL";style.Suffix="ABCDEFGHIJKL";style.ShowSublabel=true;style.Sublabel=new string('W',48);}
        var a=new Appearance{FloatingTheme="EmpyreanGold",FontSize=12};ImGui.NewFrame();var draw=ImGui.GetForegroundDrawList();
        var layout=new FloatLayout(io.DisplaySize,new(960,702));int budget=SctVisuals.FrameParticleBudget;
        for(int i=0;i<48;i++)
        {
            var e=new FloatEvent(i+1,0,i%2==0?"Critical":"Taken","","Synthetic",long.MaxValue,1,i%4,i%2!=0,true);
            object[] drawArgs=[draw,e,.18,io.DisplaySize,a,theme,layout,IntPtr.Zero,IntPtr.Zero,budget,SctVisuals.FrameVertexBudget];method.Invoke(null,drawArgs);budget=(int)drawArgs[9];
        }
        ImGui.Render();Check(draw.VtxBuffer.Size>20000&&draw.VtxBuffer.Size<=SctVisuals.FrameVertexBudget,"Full-stream long labels escaped the native vertex budget");
    }
    {
        var panelType=typeof(CombatPlugin).Assembly.GetType("ACAI2.Rynth.Combat.Plugin.CombatPanel",true)!;
        var panel=Activator.CreateInstance(panelType,true)!;
        var catalog=(SctThemeCatalog)panelType.GetProperty("Themes",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(panel)!;
        catalog.Reload(Path.Combine(Path.GetTempPath(),"synthetic-no-theme-folder-"+Guid.NewGuid().ToString("N")));
        var a=new Appearance{FloatingTheme="EmpyreanGold"};int commands=0;
        ImGui.NewFrame();ImGui.SetNextWindowSize(new(490,590));ImGui.Begin("Synthetic Combat Setup");
        panelType.GetMethod("DrawSettings",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(panel,[a,CombatView.Empty,new Action<string>(_=>commands++)]);
        ImGui.End();ImGui.Render();Check(ImGui.GetDrawData().TotalVtxCount>0&&commands==0,"Native theme setup body did not draw safely/inertly");
    }
    Console.WriteLine($"PASS: real Windows ImGui renderer smoke ({checks} checks), five motions, finite geometry, full-stream budget. Synthetic process only; no game or AI calls.");
}
finally{ImGui.DestroyContext(context);}

using System.Globalization;
using System.Numerics;
using System.Security;
using System.Text;
using System.Text.Json;
using ACAI2.Rynth.Combat.Core;

internal static class SctThemePreview
{
    public static void Export(string output)
    {
        var frames=new Dictionary<string,string[]>();
        foreach(string motion in SctTheme.Patterns)frames[motion]=Enumerable.Range(1,28).Select(i=>Frame(motion,i*.05)).ToArray();
        File.WriteAllText(Path.Combine(output,"empyrean-gold.svg"),Frame("fountain",.18));
        string html="""
<!doctype html><html lang="en"><meta charset="utf-8"><title>Empyrean Gold · native SCT motion reference</title>
<style>body{margin:0;background:#0c1119;color:#f8e5af;font:15px Arial,sans-serif}header{padding:22px 28px;border-bottom:1px solid #72571e}h1{margin:0 0 9px;font:700 25px Georgia,serif}p{margin:7px 0;color:#b7b8bf}select,button{background:#22232b;color:#ffe4a1;border:1px solid #886b31;padding:8px 14px;margin:5px}main{max-width:1200px}svg{width:100%;height:auto}label{margin-right:12px}.note{max-width:1050px;font-size:13px}</style>
<header><h1>EMPYREAN GOLD / RYNTH COMBAT</h1><p>Imported palette, fountain motion and elemental particles. Synthetic values.</p>
<label>Scroll <select id="motion" onchange="frame=0;show()"><option>fountain</option><option>vertical</option><option>sideways</option><option>pop_hold</option><option>spiral</option></select></label>
<button onclick="playing=!playing;this.textContent=playing?'Pause':'Play'">Pause</button><input id="time" type="range" min="0" max="27" value="2" oninput="playing=false;frame=Number(this.value);show()">
<p class="note">Reference frames use the native C# motion and particle equations. Browser font metrics, antialiasing and simplified effect outlines differ from Rynth. This is a design reference, not an in-game screenshot. Rynth retains its own font atlas, combat parser, counters and special notices.</p></header><main id="screen"></main><script>
"""+"const frames="+JsonSerializer.Serialize(frames)+";let frame=2,playing=true,last=0;function show(){document.getElementById('screen').innerHTML=frames[document.getElementById('motion').value][frame];document.getElementById('time').value=frame;}function tick(t){if(playing&&t-last>50){frame=(frame+1)%28;show();last=t;}requestAnimationFrame(tick);}show();requestAnimationFrame(tick);</script></html>";
        File.WriteAllText(Path.Combine(output,"SCT-THEMES-PREVIEW.html"),html);
    }
    private static string Frame(string motion,double age)
    {
        var theme=SctTheme.Builtin();var a=new Appearance{FloatingTheme="EmpyreanGold",ThemeMotion=motion,AnchorY=.68f};var view=new Vector2(1200,800);var anchor=new Vector2(600,544);var layout=new FloatLayout(view,anchor);
        var b=new StringBuilder("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"1200\" height=\"800\" viewBox=\"0 0 1200 800\"><rect width=\"1200\" height=\"800\" fill=\"#101a23\"/><path d=\"M600 75V745 M30 544H1170\" stroke=\"#253544\" stroke-dasharray=\"5 9\"/>");
        string N(float n)=>n.ToString("0.##",CultureInfo.InvariantCulture);
        string C(Vector4 c)=>$"rgb({c.X*255:F0},{c.Y*255:F0},{c.Z*255:F0})";
        b.Append("<defs>");foreach(var (key,s) in theme.Events)b.Append($"<linearGradient id=\"{key}\" x1=\"0\" y1=\"0\" x2=\"0\" y2=\"1\"><stop offset=\"0\" stop-color=\"{C(s.Secondary)}\"/><stop offset=\".5\" stop-color=\"{C(s.Primary)}\"/><stop offset=\"1\" stop-color=\"{C(s.Secondary)}\"/></linearGradient>");b.Append("</defs>");
        var samples=new[]{("Taken",true,true,520L),("Healing",true,false,240L),("Critical",false,true,1428L),("Fire",false,false,512L),("Cold",false,false,438L),("Electrical",false,false,624L),("Nether",false,false,790L)};
        for(int i=0;i<samples.Length;i++)
        {
            var(kind,incoming,critical,amount)=samples[i];var e=new FloatEvent(i+1,0,kind,"","Synthetic",amount,1,i%4,incoming,critical);string key=theme.KeyFor(e)!;var style=theme.Events[key];
            var pose=SctVisuals.Pose(e,age,view,a,theme);if(pose.Alpha<=0)continue;
            float font=38*style.Scale*(critical?theme.Font.CritScale/1.42f:1)*pose.Scale;
            string label=style.Prefix+amount.ToString("N0",CultureInfo.InvariantCulture)+style.Suffix;
            var size=new Vector2(label.Length*font*.65f,font+20);if(!layout.TryPlace(pose.Position,size,kind=="Healing"?0:incoming?-1:1,out var pos))continue;
            for(int p=0;p<SctVisuals.ParticleCount(e,theme);p++)
                if(SctVisuals.Particle(e,theme,key,p,(float)age,out var pt))
                {
                    Vector2 at=pose.Origin+pt.Position;
                    b.Append($"<circle cx=\"{N(at.X)}\" cy=\"{N(at.Y)}\" r=\"{N(pt.Size*.6f)}\" fill=\"{C(style.Accent)}\" opacity=\"{N(pt.Alpha*.75f)}\"/>");
                }
            if(critical&&age<.48){float phase=(float)age/.48f;b.Append($"<circle cx=\"{N(pose.Origin.X)}\" cy=\"{N(pose.Origin.Y)}\" r=\"{N(118*(1-MathF.Pow(1-phase,3)))}\" fill=\"none\" stroke=\"{C(style.Accent)}\" stroke-width=\"2\" opacity=\"{N(1-phase)}\"/>");}
            b.Append($"<g opacity=\"{N(pose.Alpha)}\"><text x=\"{N(pos.X+size.X/2)}\" y=\"{N(pos.Y+font*.83f)}\" text-anchor=\"middle\" font-family=\"Arial,sans-serif\" font-size=\"{N(font)}\" font-weight=\"800\" letter-spacing=\"1.5\" fill=\"url(#{key})\" stroke=\"#0A0806\" stroke-width=\"4\" paint-order=\"stroke\">{SecurityElement.Escape(label)}</text>");
            if(style.ShowSublabel)b.Append($"<text x=\"{N(pos.X+size.X/2)}\" y=\"{N(pos.Y+font+14)}\" fill=\"{C(style.Accent)}\" font-size=\"12\" font-family=\"Arial,sans-serif\" text-anchor=\"middle\">{SecurityElement.Escape(style.Sublabel)}</text>");b.Append("</g>");
        }
        b.Append($"<g fill=\"#a1aab7\" font-family=\"Arial,sans-serif\" font-size=\"13\"><text x=\"30\" y=\"38\">INCOMING</text><text x=\"1050\" y=\"38\">OUTGOING</text><text x=\"420\" y=\"755\">CENTERED HEALING · EXISTING SCREEN ANCHOR</text><text x=\"30\" y=\"780\">SYNTHETIC / {motion} / {age:F2}s / shared native equations</text></g>");
        return b.Append("</svg>").ToString();
    }
}

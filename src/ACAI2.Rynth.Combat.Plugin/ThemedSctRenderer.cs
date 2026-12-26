using System.Globalization;
using System.Numerics;
using ACAI2.Rynth.Combat.Core;
using ImGuiNET;
namespace ACAI2.Rynth.Combat.Plugin;

// Draws the immutable native float stream on the engine's existing ImGui context.
// Presentation has no parser, callbacks, persistent particle pool or gameplay actions.
internal static class ThemedSctRenderer
{
    private static readonly string[] AsciiGlyphs=Enumerable.Range(0,128).Select(i=>((char)i).ToString()).ToArray();
    private static uint Tint(Vector4 c,float alpha){c.W*=Math.Clamp(alpha,0,1);return ImGui.ColorConvertFloat4ToU32(c);}
    public static bool TryDraw(ImDrawListPtr d,FloatEvent e,double now,Vector2 viewport,Appearance a,SctTheme theme,FloatLayout layout,IntPtr regularFont,IntPtr boldFont,ref int budget,int vertexLimit)
    {
        string? key=theme.KeyFor(e);if(key==null||!theme.Events.TryGetValue(key,out var style))return false;
        if(!style.Enabled)return true;
        var pose=SctVisuals.Pose(e,now,viewport,a,theme);if(pose.Alpha<=0)return true;
        float age=(float)(now-e.Start);bool healing=e.Kind=="Healing",crit=e.Critical||e.Kind=="Critical";
        float size=Math.Clamp(theme.Font.Size*a.FontSize/23*style.Scale*(crit?theme.Font.CritScale/1.42f*a.CritScale/1.35f:1)*pose.Scale*(FloatStream.Regular(e)?a.RegularScale:1),10,140);
        string text=e.Amount>0?style.Prefix+e.Amount.ToString("N0",CultureInfo.InvariantCulture)+style.Suffix:e.Kind=="Evade"?style.FixedText??e.Label:e.Label;
        // Preserve actual native semantics: a resist is not an evade, a sneak is not a cleave.
        string caption=style.ShowSublabel?(e.Kind=="Sneak"?"SNEAK":style.Sublabel):"";
        if(e.Count>1)caption+=(caption.Length>0?" ":"")+"×"+e.Count;
        int textCost=(text.Length+caption.Length)*60+400;
        if(vertexLimit-d.VtxBuffer.Size<textCost)return true;
        bool effectsAllowed=vertexLimit-d.VtxBuffer.Size>=textCost+4500;
        if(theme.Font.Uppercase){text=text.ToUpperInvariant();caption=caption.ToUpperInvariant();}
        // Prefer the larger baked atlas; a scaled 14px bold font blurs large criticals.
        IntPtr chosen=regularFont!=IntPtr.Zero?regularFont:boldFont;
        bool pushed=chosen!=IntPtr.Zero;if(pushed)ImGui.PushFont(new ImFontPtr(chosen));
        try
        {
            float spacing=theme.Font.LetterSpacing*a.FontSize/23;
            float Width(string s,float pixels,float gap)=>ImGui.CalcTextSize(s).X*pixels/ImGui.GetFontSize()+Math.Max(0,s.Length-1)*gap;
            float captionSize=Math.Max(10,size*.30f),width=Math.Max(Width(text,size,spacing),Width(caption,captionSize,spacing*.45f));
            float height=size+(caption.Length>0?captionSize+4:0);
            int lane=healing?0:e.Incoming?-1:1;
            Vector2 anchor=new(viewport.X*a.AnchorX,viewport.Y*a.AnchorY);
            float laneWidth=lane==0?viewport.X-36:lane<0?anchor.X-42:viewport.X-anchor.X-42;
            float fit=Math.Min(1,Math.Min(laneWidth/Math.Max(1,width),(viewport.Y-32)/Math.Max(1,height)));
            if(fit<=0||size*fit<8)return true;
            width*=fit;height*=fit;size*=fit;captionSize*=fit;spacing*=fit;
            Vector2 p;
            if(theme.Motion.AntiOverlap){if(!layout.TryPlace(pose.Position,new(width,height),lane,out p))return true;}
            else
            {
                float minX=lane>0?anchor.X+24:18,maxX=lane<0?anchor.X-24-width:viewport.X-width-18;
                if(maxX<minX)return true;
                p=new(Math.Clamp(pose.Position.X-width/2,minX,maxX),Math.Clamp(pose.Position.Y,12,Math.Max(12,viewport.Y-height-12)));
            }
            if(a.ThemeShake&&!a.Subdued&&crit&&age<.22f)
                p+=new Vector2(MathF.Sin(age*157+e.Id),MathF.Cos(age*191+e.Id))*theme.Particles.ScreenShake*7*(1-age/.22f)*a.Intensity;
            float alpha=pose.Alpha*(FloatStream.Regular(e)?a.RegularAlpha:1);
            Vector2 center=p+new Vector2(width/2,size/2);
            if(effectsAllowed&&!a.Subdued&&a.Intensity>.01f)Effects(d,e,key,theme,pose.Origin,center,age,style,alpha,a.Intensity,ref budget);
            if(effectsAllowed&&!a.Subdued&&theme.Font.GlowStrength>.01f)Glow(d,center,Math.Clamp(width*.4f,12,80),style.Accent,alpha*theme.Font.GlowStrength*.18f);
            if(theme.Motion.ShowIcons)Icon(d,key,p+new Vector2(-13,size*.5f),Math.Clamp(size*.16f,4,8),style.Accent,alpha);
            float tw=Width(text,size,spacing);
            Text(d,text,p+new Vector2((width-tw)/2,0),size,spacing,style,theme.Font,alpha,a.Subdued);
            if(caption.Length>0)
            {
                float cw=Width(caption,captionSize,spacing*.45f);
                Text(d,caption,p+new Vector2((width-cw)/2,size+4),captionSize,spacing*.45f,style,theme.Font,alpha*.88f,a.Subdued);
            }
            return true;
        }
        finally{if(pushed)ImGui.PopFont();}
    }
    private static void Glow(ImDrawListPtr d,Vector2 p,float radius,Vector4 color,float alpha)
    {
        d.AddCircleFilled(p,radius,Tint(color,alpha*.2f),12);
        d.AddCircleFilled(p,radius*.55f,Tint(color,alpha*.45f),12);
    }
    private static void Text(ImDrawListPtr d,string text,Vector2 p,float size,float spacing,SctStyle style,SctFont settings,float alpha,bool subdued)
    {
        var font=ImGui.GetFont();float left=p.X,fullWidth=ImGui.CalcTextSize(text).X*size/ImGui.GetFontSize()+Math.Max(0,text.Length-1)*spacing;
        Vector4 outline=SctTheme.Color(settings.StrokeColor);
        for(int n=0;n<text.Length;n++)
        {
            string glyph=text[n]<128?AsciiGlyphs[text[n]]:text[n].ToString();
            void Glyph(Vector2 at,uint color,bool gradient)
            {
                int start=d.VtxBuffer.Size;d.AddText(font,size,at,color,glyph);
                // A glyph quad has only top/bottom vertices. Split at the bright
                // center for hot_core; shading four corners alone loses the center.
                if(gradient&&settings.GradientMode=="hot_core"&&d.VtxBuffer.Size-start==4)
                {
                    Vector2 p0=d.VtxBuffer[start].pos,p1=d.VtxBuffer[start+1].pos,p2=d.VtxBuffer[start+2].pos,p3=d.VtxBuffer[start+3].pos;
                    Vector2 u0=d.VtxBuffer[start].uv,u1=d.VtxBuffer[start+1].uv,u2=d.VtxBuffer[start+2].uv,u3=d.VtxBuffer[start+3].uv;
                    float middle=p.Y+size*.5f;
                    if(p0.Y<middle&&p2.Y>middle)
                    {
                        float f=(middle-p0.Y)/(p2.Y-p0.Y);Vector2 l=new(p0.X,middle),r=new(p1.X,middle),ul=Vector2.Lerp(u0,u3,f),ur=Vector2.Lerp(u1,u2,f);
                        for(int j=start;j<start+4;j++)d.VtxBuffer[j].col=0;
                        start=d.VtxBuffer.Size;d.PrimReserve(12,8);
                        d.PrimQuadUV(p0,p1,r,l,u0,u1,ur,ul,color);
                        d.PrimQuadUV(l,r,p2,p3,ul,ur,u2,u3,color);
                    }
                }
                for(int i=start;i<d.VtxBuffer.Size;i++)
                {
                    var v=d.VtxBuffer[i];Vector2 point=v.pos;
                    if(gradient)
                    {
                        float t=settings.GradientMode=="horizontal"?(point.X-left)/Math.Max(1,fullWidth):(point.Y-p.Y)/Math.Max(1,size);
                        Vector4 shade=SctVisuals.Gradient(style,t,settings.GradientMode);
                        if(subdued){float gray=(shade.X+shade.Y+shade.Z)/3;shade=Vector4.Lerp(new(gray,gray,gray,1),shade,.65f);}
                        v.col=Tint(shade,alpha);
                    }
                    if(settings.Italic)v.pos=new(point.X+(at.Y+size-point.Y)*.16f,point.Y);
                }
            }
            if(!subdued&&settings.ShadowBlur>0)Glyph(p+new Vector2(0,settings.ShadowOffsetY+Math.Min(3,settings.ShadowBlur*.2f)),Tint(outline,alpha*.3f),false);
            float stroke=Math.Min(settings.StrokeWidth,Math.Max(.5f,size*.1f));
            if(stroke>0)for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++)if(x!=0||y!=0)Glyph(p+new Vector2(x*stroke,y*stroke),Tint(outline,alpha*.9f),false);
            Glyph(p,Tint(style.Primary,alpha),true);
            p.X+=ImGui.CalcTextSize(glyph).X*size/ImGui.GetFontSize()+spacing;
        }
    }
    private static void Icon(ImDrawListPtr d,string key,Vector2 p,float size,Vector4 color,float alpha)
    {
        uint c=Tint(color,alpha*.9f);
        if(key=="heal"){d.AddLine(p-new Vector2(size,0),p+new Vector2(size,0),c,2);d.AddLine(p-new Vector2(0,size),p+new Vector2(0,size),c,2);}
        else if(key=="lightning"){Vector2 a=p+new Vector2(size,-size),b=p-new Vector2(size*.4f,0),e=p+new Vector2(size*.4f,0),f=p+new Vector2(-size,size);d.AddLine(a,b,c,2);d.AddLine(b,e,c,2);d.AddLine(e,f,c,2);}
        else if(key is "fire" or "acid")d.AddTriangle(p-new Vector2(0,size),p+new Vector2(size,size),p+new Vector2(-size,size),c,1.5f);
        else if(key=="nether"){d.AddCircle(p,size,c,12,1.5f);d.AddCircleFilled(p,size*.3f,c,8);}
        else Diamond(d,p,size,.785f,color,alpha,false);
    }
    private static void Diamond(ImDrawListPtr d,Vector2 p,float size,float rotation,Vector4 color,float alpha,bool filled)
    {
        Vector2 axis=new(MathF.Cos(rotation),MathF.Sin(rotation)),side=new(-axis.Y,axis.X);
        Vector2 top=p+axis*size,bottom=p-axis*size,right=p+side*size*.6f,left=p-side*size*.6f;
        if(filled)d.AddQuadFilled(top,right,bottom,left,Tint(color,alpha));else d.AddQuad(top,right,bottom,left,Tint(color,alpha),1.5f);
    }
    private static void Effects(ImDrawListPtr d,FloatEvent e,string key,SctTheme theme,Vector2 origin,Vector2 textCenter,float age,SctStyle style,float alpha,float intensity,ref int budget)
    {
        var effects=theme.Particles;if(effects.Style=="off")return;
        float scale=effects.Size;
        if(effects.ShowTargetReticle&&key!="evade"&&age<.42f)
            Diamond(d,origin,(e.Critical?24:15)*scale*(.45f+age/.42f*.95f),.785f+age,style.Accent,(1-age/.42f)*.7f*intensity,false);
        if((e.Critical&&effects.CritShockwave||effects.Style is "shockwave" or "supernova"||effects.Style=="elemental"&&key is "nether" or "heal" or "cleave")&&age<(e.Critical?.48f:.36f))
        {
            float p=age/(e.Critical?.48f:.36f),radius=(e.Critical?118:72)*scale*(1-MathF.Pow(1-p,3));
            d.AddCircle(origin,radius,Tint(style.Accent,(1-p)*.85f*intensity),24,e.Critical?3:2);
        }
        if(effects.ImpactFlash&&(e.Critical||effects.Style=="supernova"||key is "nether" or "lightning")&&age<(e.Critical?.28f:.19f))
        {
            float p=age/(e.Critical?.28f:.19f),flash=MathF.Pow(1-p,1.8f)*intensity;
            Glow(d,origin,(e.Critical?88:54)*scale*(.35f+p*.85f),style.Accent,flash*effects.GlowBloom);
            int rays=e.Critical?12:8;
            for(int i=0;i<rays;i++){float angle=i*MathF.Tau/rays+p*.18f;Vector2 tip=origin+new Vector2(MathF.Cos(angle),MathF.Sin(angle))*(e.Critical?88:54)*scale*(.4f+p*.75f);d.AddLine(origin,tip,Tint(style.Accent,flash*.8f),i%2==0?2:1);}
        }
        if(effects.Style=="glow")return;
        int count=SctVisuals.ParticleCount(e,theme);
        for(int i=0;i<count&&budget>0;i++)
        {
            if(!SctVisuals.Particle(e,theme,key,i,age,out var pt))continue;budget--;
            Vector2 p=origin+pt.Position;float opacity=pt.Alpha*intensity;
            Vector4 color=i%3==0?Vector4.One:pt.Shard?style.Primary:style.Accent;
            if(pt.Shard)Diamond(d,p,pt.Size,pt.Rotation,color,opacity,true);
            else
            {
                Vector2 delta=(pt.Position-pt.Previous)*(1.8f+effects.TrailLength*5);
                d.AddLine(p-delta,p,Tint(color,opacity),Math.Max(.5f,pt.Size));
                if(effects.GlowBloom>.15f)Glow(d,p,pt.Size*(2.2f+effects.GlowBloom),style.Accent,opacity*.3f);
            }
        }
        if((key=="lightning"||effects.Style=="supernova"&&(e.Critical||key=="nether"))&&age<.28f)
        {
            for(int bolt=0;bolt<(e.Critical?4:3);bolt++)
            {
                float life=.16f+.12f*SctVisuals.Random(e.Id,500+bolt);if(age>=life)continue;
                float angle=bolt*MathF.Tau/(e.Critical?4:3)+(SctVisuals.Random(e.Id,520+bolt)-.5f)*.8f;
                Vector2 direction=new(MathF.Cos(angle),MathF.Sin(angle)),side=new(-direction.Y,direction.X),previous=origin;
                for(int s=1;s<=6;s++)
                {
                    Vector2 next=origin+direction*(100*scale*s/6)+side*(s==6?0:(SctVisuals.Random(e.Id,600+bolt*10+s)-.5f)*26);
                    d.AddLine(previous,next,Tint(style.Accent,(1-age/life)*.85f*intensity),4.5f);
                    d.AddLine(previous,next,Tint(Vector4.One,(1-age/life)*intensity),1.5f);previous=next;
                }
            }
        }
    }
}

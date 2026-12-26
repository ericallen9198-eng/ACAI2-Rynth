using System.Numerics;
namespace ACAI2.Rynth.Combat.Core;

public readonly record struct SctPose(Vector2 Origin,Vector2 Position,float Alpha,float Scale,float Duration);
public readonly record struct SctParticle(Vector2 Position,Vector2 Previous,float Size,float Rotation,float Alpha,bool Shard);

// Analytic motion, seeded by event identity: no mutable particle lists or frame-rate integration.
public static class SctVisuals
{
    public const int MaxParticlesPerEvent=40,FrameParticleBudget=320,FrameVertexBudget=32000;
    public static float Random(long id,int salt)
    {
        uint x=unchecked((uint)id*747796405u+(uint)salt*2891336453u+277803737u);
        x=(x^(x>>16))*2246822519u;x=(x^(x>>13))*3266489917u;x^=x>>16;return(x&0xFFFFFF)/16777215f;
    }
    public static SctPose Pose(FloatEvent e,double now,Vector2 viewport,Appearance a,SctTheme theme)
    {
        float age=(float)(now-e.Start),duration=Math.Clamp(theme.Motion.Duration*(e.Critical?1.16f:e.Kind is "Evade" or "Resist"?.85f:1)*a.Lifetime/2.6f,.3f,4.9f);
        if(!float.IsFinite(age)||age<0||age>=duration)return new(default,default,0,1,duration);
        float p=age/duration,alpha=p<.08f?p/.08f:p>theme.Motion.FadeStart?Math.Max(0,1-(p-theme.Motion.FadeStart)/(1-theme.Motion.FadeStart)):1;
        bool healing=e.Kind=="Healing",evade=e.Kind is "Evade" or "Resist";
        float side=healing?0:e.Incoming?-1:1;
        Vector2 anchor=new(viewport.X*a.AnchorX,viewport.Y*a.AnchorY);
        float gap=Math.Max(a.Gap,viewport.X*(e.Incoming?.19f:.08f))*(theme.Motion.LaneSeparation?1:.6f);
        Vector2 origin=anchor+new Vector2(side*gap+(Random(e.Id,1)-.5f)*50*theme.Motion.Spread,healing?-a.HealOffset:-12-e.Slot*25);
        if(healing)origin.X=anchor.X+(Random(e.Id,1)-.5f)*25;
        float spd=theme.Motion.Speed,spread=theme.Motion.Spread;
        float vx=side*(58+88*Random(e.Id,2))*spd*Math.Max(.45f,spread),vy=-(165+75*Random(e.Id,3))*spd*(e.Critical?1.12f:1);
        Vector2 move;
        string pattern=a.ThemeMotion=="default"?theme.Motion.Pattern:a.ThemeMotion;
        switch(pattern)
        {
            case "vertical":move=new((Random(e.Id,2)-.5f)*18*spread*age,-(96+26*Random(e.Id,3))*spd*(1-MathF.Exp(-.15f*age))/.15f);break;
            case "sideways":move=new(side*(135+45*Random(e.Id,2))*spd*(1-MathF.Exp(-.29f*age))/.29f,-(24+20*Random(e.Id,3))*spd*age);break;
            case "pop_hold":move=new((Random(e.Id,2)-.5f)*12*age,-spd*(12*Math.Min(age,duration*.72f)+80*Math.Max(0,age-duration*.72f)));break;
            case "spiral":move=new(MathF.Sin(age*4.4f*(e.Id%2==0?1:-1))*MathF.Sin(p*MathF.PI)*58*spread,-age*112*spd);break;
            default:move=healing?new(0,-120*spd*(1-MathF.Exp(-.13f*age))/.13f):new(vx*(1-MathF.Exp(-.8f*age))/.8f,vy*age+155*spd*age*age);break;
        }
        // Preserve the native lane semantics, including centered upward healing.
        if(healing){move.X*=.25f;move.Y=-Math.Abs(move.Y);}
        float entry=theme.Motion.Entry=="pop_elastic"&&p<.22f?p<.1f?.4f+p/.1f*.85f:1.25f-(p-.1f)/.12f*.25f:
            theme.Motion.Entry=="impact_slam"&&p<.11f?2.05f-(1-MathF.Pow(1-p/.11f,3))*1.05f:1;
        return new(origin,origin+move,alpha,entry,duration);
    }
    public static int ParticleCount(FloatEvent e,SctTheme theme)
    {
        if(theme.Particles.Style is "off" or "glow")return 0;
        float density=theme.Particles.Density*(e.Critical?1.55f:e.Kind is "Evade" or "Resist"?.5f:1);
        return Math.Clamp((int)MathF.Round((theme.Particles.Style=="supernova"?30:theme.Particles.Style=="shockwave"?10:20)*density),0,MaxParticlesPerEvent);
    }
    public static bool Particle(FloatEvent e,SctTheme theme,string key,int index,float age,out SctParticle particle)
    {
        particle=default;if(index<0||index>=ParticleCount(e,theme)||!float.IsFinite(age)||age<0)return false;
        int salt=100+index*10;bool ember=theme.Particles.Style=="embers"||key=="fire",wisp=key=="nether"&&index%2==0;
        float life=.35f+Random(e.Id,salt)*(ember?.8f:.37f);if(age>=life)return false;
        float angle=Random(e.Id,salt+1)*MathF.Tau,speed=(110+200*Random(e.Id,salt+2))*theme.Particles.Velocity;
        Vector2 At(float t)
        {
            if(wisp){float a=angle+(index%2==0?1:-1)*(5+3.5f*Random(e.Id,salt+3))*theme.Particles.Velocity*t,r=10+14*Random(e.Id,salt+4)+92*theme.Particles.Velocity*t;return new(MathF.Cos(a)*r,MathF.Sin(a)*r);}
            float drag=ember?2.45f:4.35f,k=(1-MathF.Exp(-drag*t))/drag;
            float gravity=380*theme.Particles.Gravity*(ember?-.45f:key=="heal"?-.35f:.6f);
            return new(MathF.Cos(angle)*speed*k,(MathF.Sin(angle)*speed-(ember?55:20))*k+gravity*(t-k)/drag);
        }
        float p=age/life,alpha=p<.12f?p/.12f:MathF.Pow(Math.Max(0,1-(p-.12f)/.88f),1.35f);
        bool shard=key=="frost"||theme.Particles.Style=="supernova"&&index%3==0||e.Critical&&index%4==0;
        particle=new(At(age),At(Math.Max(0,age-1/60f)),(2.4f+(shard?4.1f:1.8f)*Random(e.Id,salt+5))*theme.Particles.Size*(1-p*.3f),angle+(-12+24*Random(e.Id,salt+6))*age,alpha,shard);return true;
    }
    public static Vector4 Gradient(SctStyle style,float t,string mode)
    {
        t=Math.Clamp(t,0,1);if(mode=="solid")return style.Primary;
        return mode=="hot_core"?Vector4.Lerp(style.Secondary,style.Primary,1-Math.Abs(t-.5f)*2):Vector4.Lerp(style.Primary,style.Secondary,t);
    }
}

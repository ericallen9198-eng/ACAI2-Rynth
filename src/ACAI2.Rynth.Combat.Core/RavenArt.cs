using System.Numerics;
namespace ACAI2.Rynth.Combat.Core;

// Stateless blood arcs and falling droplets. At most 76 line segments per visible hit.
public static class RavenArt
{
    public static float Power(long damage,float threshold,bool critical)
    {
        if(!float.IsFinite(threshold)||threshold<1)threshold=5000;
        return Math.Clamp((float)Math.Max(0,damage)/threshold*.55f+(critical?.45f:0),.12f,1.6f);
    }
    public static void Draw(Vector2 p,Vector2 text,double age,float power,float intensity,float scale,Action<Vector2,Vector2,Vector4,float> line)
    {
        if(!double.IsFinite(age)||age<0||age>1.25||!float.IsFinite(scale)||scale<=0)return;
        float t=(float)age,fade=MathF.Exp(-t*3.3f)*Math.Clamp(intensity,0,1);
        power=Math.Clamp(power,0,1.6f);
        Vector2 center=p+text*.5f;
        float spread=(13+27*(1-MathF.Exp(-t*9)))*(1+power*.4f)*scale;
        // Opposed hooked arcs frame the number like spreading raven wings.
        for(int side=-1;side<=1;side+=2)
        {
            Vector2 previous=default;
            for(int i=0;i<=12;i++)
            {
                float angle=-1.1f+i*.19f;
                Vector2 q=center+new Vector2(side*(text.X*.5f+7*scale+MathF.Cos(angle)*spread),MathF.Sin(angle)*spread);
                if(i>0)line(previous,q,new(1,.07f+power*.12f,.17f,fade),scale*(1.1f+power));
                previous=q;
            }
        }
        // A bounded spray moves outward, then drops under gravity. No particle objects persist.
        int count=power>=1?12:8;
        for(int i=0;i<count;i++)
        {
            float angle=i*MathF.Tau/count+.35f;
            Vector2 direction=new(MathF.Cos(angle),MathF.Sin(angle));
            Vector2 q=center+new Vector2(direction.X*(text.X*.5f+spread*(.65f+t*1.8f)),direction.Y*spread+t*t*85*scale);
            Vector2 tail=new(-direction.X*4*scale,-(4+power*3)*scale);
            Vector4 color=new(1,.05f,.14f,fade*.85f);
            line(q+tail,q,color,scale*(1.3f+power));
            line(q,q+new Vector2(-2,3)*scale,color,scale*1.4f);
            line(q+new Vector2(-2,3)*scale,q+new Vector2(2,3)*scale,color,scale*1.4f);
            line(q+new Vector2(2,3)*scale,q,color,scale*1.4f);
        }
        // Large hits add a brief second crimson arc rather than a screen-wide flash.
        if(power>=1&&t<.35f)
            for(int i=0;i<4;i++)
            {
                float a=i*MathF.PI/2;
                Vector2 d=new(MathF.Cos(a),MathF.Sin(a));
                line(center+d*(spread+text.Y),center+d*(spread+text.Y+12*scale),new(1,.6f,.65f,fade*(1-t/.35f)),2*scale);
            }
    }
}

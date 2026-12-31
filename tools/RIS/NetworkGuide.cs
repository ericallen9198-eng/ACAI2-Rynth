using System.Numerics;
using System.Text.Json;
namespace RynthIntelligence;

// Advisory only. Keep the approach tied to its actual arrival, even when paths cross.
public sealed class NetworkGuide {
    public record Walk(string Town,string Arrival,uint Cell,Vector2[] Points);
    static readonly Lazy<Walk[]> index=new(Read);
    public static IReadOnlyList<Walk> Routes=>index.Value;
    static Walk[] Read(){
        using var data=typeof(NetworkGuide).Assembly.GetManifestResourceStream("RIS.TownNet")!;
        using var doc=JsonDocument.Parse(data);
        var root=doc.RootElement;
        var exits=root.GetProperty("exits").EnumerateArray().ToDictionary(x=>x.GetProperty("guid").GetString()!,x=>x.GetProperty("label").GetString()!);
        return root.GetProperty("walks").EnumerateArray().Select(x=>{
            var points=x.GetProperty("points");
            return new Walk(exits[x.GetProperty("to").GetString()!],x.GetProperty("from").GetString()!,
                Convert.ToUInt32(points[0][0].GetString(),16),
                points.EnumerateArray().Select(p=>new Vector2(p[1].GetSingle(),p[2].GetSingle())).ToArray());
        }).ToArray();
    }
    Walk? path;
    int next;
    string? site;
    public string Describe(Notice? n,Pose p,bool dead){
        if(n==null||n.Site!=site||n.Terminal||dead||!p.Network||n.Phase==Phase.Review){
            path=null;site=n?.Site;next=1;
        }
        if(n==null)return "";
        var basic=Guidance.Describe(n,p,dead);
        if(dead||n.Terminal||n.Phase==Phase.Review||!p.Network||Dereth.Suggest(n).Review)return basic;
        var town=n.Place=="Patriarch's Valley"?"Eastham":n.Place;
        var here=new Vector2(p.X,p.Y);
        if(!float.IsFinite(p.X)||!float.IsFinite(p.Y))return "Waiting for position";
        path??=Routes.FirstOrDefault(w=>w.Town.Equals(town,StringComparison.OrdinalIgnoreCase)&&
            w.Cell==p.Cell&&Vector2.Distance(here,w.Points[0])<=6);
        if(path==null)return basic+" | approach unknown";
        var points=path.Points;
        // Match the observed position to a path segment. Never skip to a nearby exit.
        float best=float.PositiveInfinity;
        for(int i=next;i<points.Length;i++){
            var a=points[i-1];var v=points[i]-a;
            float t=Math.Clamp(Vector2.Dot(here-a,v)/Math.Max(.001f,v.LengthSquared()),0,1);
            float error=Vector2.Distance(here,a+t*v);
            if(error<best){best=error;next=i;}
        }
        if(best>6){path=null;next=1;return basic+" | off route";}
        if(Vector2.Distance(here,points[^1])<=2)return town+" portal | verify destination";
        if(next<points.Length-1&&Vector2.Distance(here,points[next])<=1.5f)next++;
        float remaining=Vector2.Distance(here,points[next]);
        for(int i=next+1;i<points.Length;i++)remaining+=Vector2.Distance(points[i-1],points[i]);
        return $"{town} portal | {path.Arrival} | {next}/{points.Length-1} | {remaining:F0} yd";
    }
}

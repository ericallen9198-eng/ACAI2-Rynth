using System.Numerics;
using System.Globalization;
using RynthCoordLinks;
namespace RynthIntelligence;

public static class Approach {
    static readonly string[] compass=["N","NE","E","SE","S","SW","W","NW"];
    public static bool Local(Notice? n,Pose p,out Vector2 offset){
        offset=default;
        if(n==null||!n.Attend||!p.Outdoor||n.Place=="Patriarch's Valley"||Dereth.Suggest(n).Review)return false;
        var point=ChatCoords.Find(n.Coordinates);
        if(point.Count!=1)return false;
        offset=new((float)((point[0].Ew-p.East)*240),(float)((point[0].Ns-p.North)*240));
        return offset.LengthSquared()<=240*240;
    }
    public static string Label(Pose p,Vector2 offset,string raw,Func<uint,Pose> locate){
        float yards=offset.Length();
        if(yards<1)return "At announced coordinates | participation unverified";
        string direction=compass[(int)Math.Round(Math.Atan2(offset.X,offset.Y)*4/Math.PI+8)%8];
        string label=$"{direction}  {yards:F0} yd";
        string ids=raw.Trim();
        bool unknown=ids.Length==0;
        if(ids.StartsWith('[')&&ids.EndsWith(']'))ids=ids[1..^1].Trim();
        if(ids.Length>2048)return label+" | scan incomplete";
        int count=0;
        if(ids.Length!=0)foreach(var token in ids.Split(',')){
            if(++count>64){unknown=true;break;}
            if(!uint.TryParse(token.Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out var id)||id==0){unknown=true;continue;}
            var pos=locate(id);
            if(!pos.Outdoor){unknown=true;continue;}
            Vector2 rel=new((float)((pos.East-p.East)*240),(float)((pos.North-p.North)*240));
            // MapHunt's 4 yd corridor allows walking away from the arrival portal.
            float dot=Vector2.Dot(rel,offset);
            if(rel.LengthSquared()<16&&dot<=0)continue;
            var closest=offset*Math.Clamp(dot/offset.LengthSquared(),0,1);
            if(Vector2.DistanceSquared(rel,closest)<16)return label+$" | avoid portal {rel.Length():F0} yd away";
        }
        return label+(unknown?" | scan incomplete":" | no portal seen on line");
    }
}

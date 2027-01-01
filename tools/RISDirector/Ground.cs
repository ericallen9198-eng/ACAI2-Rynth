using System.Numerics;
using RynthCore.Geometry.Dat;
using RynthCore.Geometry.Cells;
using RynthCore.Geometry.Terrain;
using RynthCore.Geometry.Walking;
using RynthIntelligence;

internal sealed class Ground:IDisposable {
    readonly DatDatabase cells=new(),portal=new();
    readonly IndoorWorld indoors;
    readonly Walker walker;
    uint loaded;
    public Ground(){
        var dir=Environment.GetEnvironmentVariable("RIS_GAME_DIR")??@"C:\Turbine\Asheron's Call";
        try{
            if(!cells.Open(Path.Combine(dir,"client_cell_1.dat"))||!portal.Open(Path.Combine(dir,"client_portal.dat")))throw new IOException("Local maps unavailable");
            indoors=new(cells,portal);
            walker=new(new TerrainSampler(portal,cells),indoors);
        }catch{Dispose();throw;}
    }
    public void Dispose(){cells.Dispose();portal.Dispose();}
    public record Shape(int Lanes,int Higher,int Directions,float Depth,bool Hazard,bool Matched);
    public Shape Measure(Spot pos){
        var block=pos.Cell>>16;
        if(pos.Outside||!pos.Valid)return new(0,0,0,0,false,false);
        if(loaded!=block){if(loaded!=0)indoors.Unload(loaded);loaded=block;}
        var path=Path.Combine(@"C:\Games\RynthSuite\RynthAi\DungeonHazards",block.ToString("X4")+".txt");
        bool hazard=File.Exists(path)&&File.ReadLines(path).Take(4096).Any(line=>line.Trim().Equals($"0x{pos.Cell:X8}",StringComparison.OrdinalIgnoreCase));
        var origin=new Vector3(pos.X,pos.Y,pos.Z);
        var sample=indoors.GetCell(pos.Cell);
        if(!pos.Valid||pos.Outside||sample==null||!sample.GeometryOk||indoors.FloorZ(pos.Cell,pos.X,pos.Y,pos.Z) is not float floor||Math.Abs(floor-pos.Z)>1.0)return new(0,0,0,0,hazard,false);
        var nearby=indoors.LoadLandblock(block).Where(c=>c.GeometryOk&&c.MinX<=pos.X+10&&c.MaxX>=pos.X-10&&c.MinY<=pos.Y+10&&c.MaxY>=pos.Y-10).ToArray();
        bool stacked=nearby.Any(c=>IndoorWorld.CellFloorZ(c,pos.X,pos.Y,pos.Z) is float z&&z-floor is >=2 and <=20);
        int higher=0,lanes=0;float depth=0;
        for(int i=0;i<12;i++){
            var ray=new Vector2(MathF.Cos(i*MathF.PI/6),MathF.Sin(i*MathF.PI/6));
            var p=origin;var cell=pos.Cell;bool high=false,blocked=false;
            for(int j=1;j<=10;j++){
                var xy=new Vector2(pos.X,pos.Y)+ray*j;
                foreach(var c in nearby){
                    if(IndoorWorld.CellFloorZ(c,xy.X,xy.Y,pos.Z) is float z&&z-floor is >=2 and <=20){
                        high=true;depth=Math.Max(depth,z-floor);break;
                    }
                }
                if(!blocked){
                    var step=walker.Step(cell,p,ray.X,ray.Y);
                    if(!step.Blocked&&Math.Abs(step.Position.Z-floor)<1.5){cell=step.Cell;p=step.Position;}else blocked=true;
                }
            }
            if(high&&!stacked)higher++;
            if(Vector3.Distance(origin,p)>=7f)lanes++;
        }
        return new(lanes,higher,12,depth,hazard,true);
    }
    public static void Probe(){
        using var geo=new Ground();
        foreach(uint id in new uint[]{0x0110028a,0x0110028b,0x56550390,0x5655039c}){
            var c=geo.indoors.GetCell(id);
            if(c==null){Console.WriteLine("no cell "+id);continue;}
            var p=c.Floors.SelectMany(f=>f).ToArray();
            Console.WriteLine($"{id:X8} {c.Origin} {p.Length} vertices");
            if(p.Length==0)continue;
            var v=p.Aggregate(Vector3.Zero,(a,b)=>a+b)/p.Length;
            Console.WriteLine($"{v} {geo.Measure(new(id,v.X,v.Y,v.Z))}");
        }
        foreach(var (q,pit) in new (Spot,bool)[]{(new(0x0110028A,40.1f,-138.6f,12),true),(new(0x0110028B,40,-220,12),true),(new(0x56550390,282.1f,-219.2f,0),false),(new(0x5655010B,25.7f,-39.7f,-18),false)}){
            var g=geo.Measure(q);
            Console.WriteLine($"{q.Cell:X8} {g}");
            if(!g.Matched||Situation.Pit(g)!=pit)throw new InvalidDataException("Unexpected floor result");
        }
        if(geo.Measure(new(0x5655010B,25.7f,-39.7f,-7)).Matched)throw new Exception("airborne classified as grounded");
        Console.WriteLine("PASS local pit, corridor, landing and in-air map tests");
    }
}

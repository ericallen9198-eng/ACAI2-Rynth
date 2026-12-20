using System.Text;

namespace NavRecorder;

internal readonly record struct Position(double X,double Y,double Z)
{
    public static Position FromCell(uint cell,float x,float y,float z) =>
        new((cell>>24)*192d+x, ((cell>>16)&255)*192d+y, z);

    public double Distance(Position p) =>
        Math.Sqrt(Math.Pow(X-p.X,2)+Math.Pow(Y-p.Y,2)+Math.Pow(Z-p.Z,2));
}

internal enum Marker { Walk, Portal, Use, Npc }

internal sealed class Route
{
    private sealed record Point(Position At,Marker Kind=Marker.Walk,string Target="",Position ObjectAt=default);
    private readonly List<Point> points = [];
    public bool Waiting => Count>0 && points[^1].Kind==Marker.Portal;
    public int Portals { get; private set; }
    public int Uses { get; private set; }
    public int Npcs { get; private set; }

    public string Add(Marker kind, Position at, string target, Position location)
    {
        if (Waiting || Count==0 || kind is not (Marker.Portal or Marker.Use or Marker.Npc)) return "No marker added.";
        if (string.IsNullOrWhiteSpace(target) || target.Length>256 || target.Any(char.IsControl)
            || !double.IsFinite(at.Distance(location))) return "Invalid target.";
        var last=points[^1];
        if (last.Kind==kind && last.Target==target && last.ObjectAt.Distance(location)<0.1)
            return "Already added.";
        points.Add(new(at,kind,target,location));
        if(kind==Marker.Portal) Portals++; else if(kind==Marker.Use) Uses++; else Npcs++;
        return kind==Marker.Portal ? "Enter "+target+" or stop here." : "Added "+target;
    }

    public void Land(Position p)
    {
        if(!Waiting || !double.IsFinite(p.X+p.Y+p.Z)) throw new InvalidOperationException();
        points.Add(new(p));
    }
    public int Count => points.Count;
    public double Length { get; private set; }

    public string? Sample(Position p,bool final=false)
    {
        if (!double.IsFinite(p.X+p.Y+p.Z)) return "Position lost";
        if (Count>0)
        {
            if(Waiting) return null;
            double step = points[^1].At.Distance(p);
            if (step>80) return "Position jump";
            if (step<(final ? 0.001 : 3)) return null;
            Length+=step;
        }
        points.Add(new(p));
        return Count>=10000 ? "Point limit" : null;
    }

    public string Save(string folder,string name)
    {
        if (Count<2) throw new InvalidOperationException("Walk at least two points.");
        if (name.Length==0) name=DateTime.Now.ToString("yyyyMMdd-HHmmss");
        if (name.Length>48 || name.Any(c=>!char.IsAsciiLetterOrDigit(c) && !" -_".Contains(c)))
            throw new ArgumentException("Use letters, digits, spaces, - or _.");
        Directory.CreateDirectory(folder);
        string temp=Path.Combine(folder,Guid.NewGuid()+".tmp");
        try
        {
            using (var writer=new StreamWriter(new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None),new UTF8Encoding(false)))
            {
                writer.NewLine="\r\n";
                writer.WriteLine("uTank2 NAV 1.2");
                writer.WriteLine("4");
                writer.WriteLine(Count);
                void Coordinates(Position p) =>
                    writer.WriteLine(FormattableString.Invariant($"{(p.X-24468)/240:R}\r\n{(p.Y-24468)/240:R}\r\n{p.Z/240:R}"));
                foreach (var point in points)
                {
                    // RynthAi dispatches type 7 to its named landscape object use handler.
                    writer.WriteLine(point.Kind switch { Marker.Walk=>0, Marker.Portal=>6, _=>7 });
                    Coordinates(point.At);
                    writer.WriteLine(0);
                    if(point.Kind==Marker.Walk) continue;
                    writer.WriteLine(point.Target);
                    writer.WriteLine(point.Kind switch { Marker.Portal=>14, Marker.Npc=>37, _=>0 });
                    writer.WriteLine("False");
                    Coordinates(point.ObjectAt);
                }
            }
            for(int i=1;i<=9999;i++)
            {
                string file="Nav-"+name+(i==1?"":"-"+i)+".nav";
                string path=Path.Combine(folder,file);
                try { File.Move(temp,path); return file; }
                catch(IOException) when(File.Exists(path)) { }
            }
            throw new IOException("Choose another name.");
        }
        finally { if(File.Exists(temp)) File.Delete(temp); }
    }
}

namespace RynthIntelligence;
internal static class ValleyRoute {
    public static bool Contact(string name,uint template,Pose p,float z)=>name=="Captain Tulmada"&&template is 39387 or 1008758&&Floor(p,z)&&Hold.Distance(p)<12;
    public static bool Paid(string line)=>line=="Captain Tulmada tells you, \"You held the line against the Drift itself. Take this, and my thanks.\""||
        (line.StartsWith("Captain Tulmada gives you Fiber (Level ",StringComparison.Ordinal)&&line.EndsWith(").",StringComparison.Ordinal)&&int.TryParse(line.AsSpan("Captain Tulmada gives you Fiber (Level ".Length,line.Length-"Captain Tulmada gives you Fiber (Level ".Length-2),out int level)&&level>0);
    static Destination At(string name,Pose p)=>new(name,p.North,p.East,true);
    public static readonly Destination Rim=At("Valley rim",new(0x72C8002F,121.5f,165.1f));
    public static readonly Destination Hold=At("Captain Tulmada",new(0x72C90025,96.7f,97.9f));
    public static bool Floor(Pose p,float z)=>p.Cell>>16==0x72C9&&z is >=73 and <=87&&Hold.Distance(p)<=75;
    public static bool Upper(Pose p,float z)=>p.Cell>>16==0x72C8&&z is >=150 and <=175&&Rim.Distance(p)<=85;
    public static bool Launch(Pose p,float z)=>Upper(p,z)&&Rim.Distance(p)<=4&&Math.Abs(z-162.4)<3;
}

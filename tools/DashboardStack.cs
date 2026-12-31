using ImGuiNET;
using System.Numerics;
using System.Globalization;

namespace RynthHud;

// One ImGui context per client. Only primitive data crosses the collectible plugin boundary.
internal sealed class DashboardStack {
    const string Key="ACAI2.Hud.BloodMage.";
    string owner="";
    long next;
    DateTime stamp;
    Vector2 anchor;
    float width;
    bool attached=true;
    public bool Docked {get;private set;}
    public float Scale {get;private set;}=1;
    public float Radius=>MathF.Round(4*Scale);
    public Vector2 Padding=>new(MathF.Round(8*Scale),MathF.Round(7*Scale));
    public ImGuiWindowFlags Flags=>ImGuiWindowFlags.NoTitleBar|ImGuiWindowFlags.NoResize|ImGuiWindowFlags.AlwaysAutoResize|
        (attached&&width>0?ImGuiWindowFlags.NoMove:0);
    void Read(string name){
        if(owner!=name){owner=name;stamp=default;next=0;width=0;attached=true;}
        if(name is not ("Samm" or "Toe")||Environment.TickCount64<next)return;
        next=Environment.TickCount64+750;
        try{
            var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"RynthCore");
            var path=Path.Combine(root,"layouts","DreamWeave",name,"panel_state.txt");
            if(!File.Exists(path))path=Path.Combine(root,"panel_state.txt");
            var modified=File.GetLastWriteTimeUtc(path);
            if(modified==stamp)return;
            using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
            using var reader=new StreamReader(stream);
            while(reader.ReadLine() is string line){
                if(!line.StartsWith("panel.RynthAi=",StringComparison.Ordinal))continue;
                var a=line[14..].Split(',');
                if(a.Length<6)return;
                if(a[0]!="open"||a[5]!="docked"){width=0;stamp=modified;return;}
                var vals=new float[4];
                for(int i=0;i<4;i++)if(!float.TryParse(a[i+1],NumberStyles.Float,CultureInfo.InvariantCulture,out vals[i])||!float.IsFinite(vals[i]))return;
                if(vals[2]<200||vals[3]<1)return;
                anchor=new(vals[0],vals[1]+vals[3]);width=vals[2];stamp=modified;return;
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    public void Prepare(string name,int percent,bool belowMage){
        Read(name);
        Scale=percent>0?Math.Clamp(percent*.01f,.5f,3f):1;
        float w=width>0?width:MathF.Round(312*Scale);
        var display=ImGui.GetIO().DisplaySize;
        w=Math.Min(w,display.X);
        ImGui.SetNextWindowSize(new(w,0),ImGuiCond.Always);
        Docked=false;
        if(!attached||width==0)return;
        var pos=anchor;
        if(belowMage && AppDomain.CurrentDomain.GetData(Key+name) is ValueTuple<int,float> mage &&
            ImGui.GetFrameCount()-mage.Item1 is 0 or 1)pos.Y+=mage.Item2;
        Docked=pos.Y+32*Scale<=display.Y;
        if(Docked)
            ImGui.SetNextWindowPos(new(Math.Clamp(pos.X,0,display.X-w),Math.Max(0,pos.Y)),ImGuiCond.Always);
    }
    public void BeginBody(bool mage){
        ImGui.SetWindowFontScale(Scale);
        if(ImGui.IsWindowHovered()&&ImGui.GetMousePos().Y-ImGui.GetWindowPos().Y<30*Scale&&ImGui.IsMouseClicked(ImGuiMouseButton.Right))
            attached=!attached;
        if(mage&&attached&&Docked)
            AppDomain.CurrentDomain.SetData(Key+owner,(ImGui.GetFrameCount(),ImGui.GetWindowHeight()));
    }
}


using System.Numerics;
using ImGuiNET;
using ACAI2.Rynth.MapHunt.Core;
namespace ACAI2.Rynth.MapHunt.Plugin;
internal sealed class MapHuntPanel
{
    private bool position=true,advanced;
    private float x=260,y=120;
    private string directory="";
    private int frame=-1;
    public bool Visible=true;
    public void Load(MapHuntProfile p){Visible=p.Visible;x=p.X;y=p.Y;directory=p.RynthAiFolder;position=true;}
    public void Draw(string character,MapHuntView view,string notice,bool profileReadable,Action<string> command,Action<MapHuntPreferences> preferences,Action<bool,float,float,string> appearance,bool hosted)
    {
        if((!hosted&&!Visible)||ImGui.GetCurrentContext()==IntPtr.Zero)return;
        int f=ImGui.GetFrameCount();if(frame==f)return;frame=f;
        if(hosted)
        {
            DrawBody(view,notice,profileReadable,command,preferences,appearance);
            return;
        }
        if(position){ImGui.SetNextWindowPos(new(x,y),ImGuiCond.Always);position=false;}
        ImGui.SetNextWindowSize(new(405,310),ImGuiCond.FirstUseEver);ImGui.SetNextWindowBgAlpha(.92f);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding,8);
        ImGui.PushStyleColor(ImGuiCol.WindowBg,new Vector4(.035f,.055f,.065f,1));
        ImGui.PushStyleColor(ImGuiCol.Button,new Vector4(.08f,.30f,.28f,1));
        bool visible=Visible;
        try
        {
            bool expanded=ImGui.Begin("MAPHUNT / "+character+"###acai2-maphunt",ref visible);
            try
            {
                var pos=ImGui.GetWindowPos();if(pos.X!=x||pos.Y!=y||visible!=Visible){x=pos.X;y=pos.Y;Visible=visible;appearance(Visible,x,y,directory);}
                if(!expanded)return;
                DrawBody(view,notice,profileReadable,command,preferences,appearance);
            }
            finally{ImGui.End();}
        }
        finally{ImGui.PopStyleColor(2);ImGui.PopStyleVar();}
    }
    private void DrawBody(MapHuntView view,string notice,bool profileReadable,Action<string> command,
        Action<MapHuntPreferences> preferences,Action<bool,float,float,string> appearance)
    {
        ImGui.TextDisabled("MapHunt v"+MapHuntPlugin.Version);
        if(!profileReadable)
        {
            ImGui.TextWrapped("MapHunt could not read the saved profile.");
            if(notice.Length>0)ImGui.TextWrapped(notice);
            if(ImGui.Button("Back up and rebuild profile"))command("recover-profile");
            if(ImGui.SmallButton("Export beta diagnostics"))command("export");
            return;
        }
        ImGui.TextColored(new(.38f,.9f,.77f,1),view.Phase);
        ImGui.TextWrapped(view.Detail);
        if(notice.Length>0)ImGui.TextWrapped(notice);
        ImGui.Separator();ImGui.Text("Hunting source: Rynth Outdoor Hunt");
        bool mesh=view.Preferences.Mesh,combatLoot=view.Preferences.CombatLoot;int close=view.Preferences.Close,far=view.Preferences.Far,threshold=view.Preferences.Threshold;
        bool thresholdChanged=ImGui.SliderInt("Maps before switching",ref threshold,1,100);
        bool change=ImGui.Checkbox("Mesh clue travel",ref mesh);
        change|=ImGui.SliderInt("Close clue",ref close,10,60,"%d yd");
        change|=ImGui.SliderInt("Far clue",ref far,60,180,"%d yd");
        change|=ImGui.Checkbox("Loot ordinary corpses during map combat",ref combatLoot);
        if(ImGui.IsItemHovered())ImGui.SetTooltip("Applies when the next map fight starts. Travel and cache collection have their own rules.");
        if(change||thresholdChanged)preferences(new(mesh,close,far,threshold,combatLoot));
        ImGui.BeginDisabled(view.Running&&view.State!="HOLD");
        if(ImGui.Button("Start / Resume",new(150,30)))command("start");
        ImGui.EndDisabled();
        ImGui.SameLine();if(ImGui.Button("Stop",new(85,30)))command("stop");
        if(ImGui.SmallButton("Export beta diagnostics"))command("export");
        ImGui.SameLine();
        if(ImGui.SmallButton(advanced?"Hide advanced":"Advanced"))advanced=!advanced;
        if(advanced)
        {
            ImGui.TextWrapped("Set your hunt range and area in RynthAi. Outdoor Hunt resumes from your current location.");
            ImGui.TextDisabled("RynthAi data folder (contains MetaFiles and NavProfiles)");
            ImGui.BeginDisabled(view.Running);
            bool edit=ImGui.InputText("##rynth-ai-folder",ref directory,1024);
            ImGui.EndDisabled();
            if(edit)appearance(Visible,x,y,directory);
            ImGui.TextDisabled("State: "+view.State);
            ImGui.TextWrapped("Mesh clue travel needs RynthNav and coverage here. A failed mesh path will not silently run straight.");
        }
    }
}

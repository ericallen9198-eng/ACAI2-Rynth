using System.Numerics;
using System.Runtime.InteropServices;
using ImGuiNET;
using RynthCore.PluginCore;

namespace NavRecorder;

public sealed class RecorderPlugin : RynthPluginBase
{
    public const string Version="1.2.0";
    public override uint MinimumApiVersion => 92;
    // Phosphor Path. Rynth owns the frame, toolbar and ImGui context.
    internal static readonly IntPtr Manifest=Marshal.StringToCoTaskMemUTF8(
        """{"version":1,"windows":[{"id":"navrecorder","title":"Nav Recorder","surface":"window:navrecorder","icon":"\uE39C","width":312,"height":198,"minWidth":270,"minHeight":200,"bar":true}]}""");

    private sealed record View(bool Active,bool Retry,int Count,double Length,string Status,int Revision,bool Waiting=false,int Portals=0,int Uses=0,int Npcs=0);
    private sealed record Request(View Snapshot,string Name,int Session,Marker Action);
    private volatile View view=new(false,false,0,0,"Start a route to add waypoints.",0);
    private Request? pending;
    private string input="",name="",folder="";
    private int epoch,session;
    private uint owner;
    private Route route=new();
    private long next,portalDeadline;
    private bool entered;
    private volatile bool loggedOut;

    public override int Initialize()
    {
        string config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"RynthNavRecorder","folder.txt");
        folder=File.Exists(config)?File.ReadAllText(config).Trim():@"C:\Games\RynthSuite\RynthAi\NavProfiles";
        if(!Path.IsPathFullyQualified(folder)) return 1;
        return 0;
    }
    public override void OnLoginComplete() { Interlocked.Increment(ref epoch); loggedOut=false; }
    public override void OnLogout() { loggedOut=true; Interlocked.Increment(ref epoch); }

    internal int RenderEmbedded(string? surface,float surfaceWidth,float height)
    {
        if(surface is not ("window:navrecorder" or "window:navrecorder:popout") || ImGui.GetCurrentContext()==IntPtr.Zero) return 0;
        var state=view;
        int current=Volatile.Read(ref epoch);
        void Queue(Marker action) =>
            Interlocked.CompareExchange(ref pending,new(state,input.Trim(),current,action),null);
        Vector4 cyan=new(.12f,.89f,.94f,1), gold=new(.91f,.77f,.44f,1);
        Vector4 accent=state.Waiting || state.Retry ? gold : cyan;
        var draw=ImGui.GetWindowDrawList();
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding,4f);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize,1f);
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing,new Vector2(5,5));
        ImGui.PushStyleColor(ImGuiCol.Border,new Vector4(.13f,.23f,.29f,1));
        ImGui.PushStyleColor(ImGuiCol.FrameBg,new Vector4(.035f,.065f,.095f,1));
        ImGui.PushStyleColor(ImGuiCol.Button,new Vector4(.055f,.105f,.15f,1));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered,new Vector4(.05f,.26f,.31f,1));
        ImGui.PushStyleColor(ImGuiCol.ButtonActive,new Vector4(.02f,.36f,.40f,1));
        try
        {
            var origin=ImGui.GetCursorScreenPos();
            float width=ImGui.GetContentRegionAvail().X;
            float line=ImGui.GetTextLineHeight();
            uint tint=ImGui.ColorConvertFloat4ToU32(accent);
            var center=origin+new Vector2(7,line/2);
            draw.AddCircle(center,6,tint,20,1);
            draw.AddCircleFilled(center,2.6f,tint,16);
            string phase=state.Waiting?"PORTAL":state.Active?"REC":state.Retry?"UNSAVED":state.Count>1?"STOPPED":"READY";
            draw.AddText(origin+new Vector2(20,0),tint,phase);
            string stats=$"{state.Count} pts   /   {state.Length:0} m";
            draw.AddText(origin+new Vector2(width-ImGui.CalcTextSize(stats).X,0),ImGui.ColorConvertFloat4ToU32(gold),stats);
            ImGui.Dummy(new Vector2(width,line+1));
            if(ImGui.IsItemHovered()) ImGui.SetTooltip(folder);
            ImGui.SetNextItemWidth(-1);
            ImGui.InputTextWithHint("##route","Route name (optional)",ref input,49);
            Vector4 primary=state.Active?new(1,.48f,.39f,1):accent;
            ImGui.PushStyleColor(ImGuiCol.Text,primary);
            ImGui.PushStyleColor(ImGuiCol.Border,primary);
            ImGui.PushStyleColor(ImGuiCol.Button,state.Active?new Vector4(.22f,.085f,.09f,1):new(.015f,.17f,.20f,1));
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered,state.Active?new Vector4(.36f,.12f,.10f,1):new(.02f,.25f,.29f,1));
            try
            {
                if(ImGui.Button(state.Active?"STOP NAV":state.Retry?"RETRY SAVE":"START NAV",new(-1,line+13))) Queue(Marker.Walk);
            }
            finally { ImGui.PopStyleColor(4); }
            ImGui.BeginDisabled(!state.Active || state.Waiting);
            try
            {
                float third=MathF.Floor((width-10)/3);
                void AddButton(Marker marker,int count,string hint)
                {
                    if(ImGui.Button($"+ {(marker==Marker.Npc?"NPC":marker.ToString())}  {count}###{marker}",new(marker==Marker.Npc?-1:third,line+10))) Queue(marker);
                    if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip(hint);
                }
                AddButton(Marker.Portal,state.Portals,"Add selected portal, then enter it.");
                ImGui.SameLine();
                ImGui.PushStyleColor(ImGuiCol.Text,gold);
                try { AddButton(Marker.Use,state.Uses,"Add selected door, lever or other world object."); }
                finally { ImGui.PopStyleColor(); }
                ImGui.SameLine();
                AddButton(Marker.Npc,state.Npcs,"Add selected friendly NPC.");
            }
            finally { ImGui.EndDisabled(); }
            ImGui.Separator();
            ImGui.TextWrapped(state.Status);
        }
        finally { ImGui.PopStyleColor(5); ImGui.PopStyleVar(3); }
        return 1;
    }

    private void Update(bool active,bool retry,string text) =>
        view=new(active,retry,route.Count,route.Length,text,view.Revision+1,active && route.Waiting,route.Portals,route.Uses,route.Npcs);

    private void Finish(string reason)
    {
        if(route.Count<2) { Update(false,false,reason+" No movement to save."); return; }
        try { Update(false,false,reason+" Saved "+route.Save(folder,name)); }
        catch(Exception ex) { Update(false,true,"Save failed. "+ex.Message); }
    }

    private string RecordSelection(Marker kind,Position here)
    {
        uint id=Host.GetSelectedItemId();
        string hint=kind switch {
            Marker.Portal=>"Select a portal first.",
            Marker.Use=>"Select a door, lever or world object.",
            _=>"Select a friendly NPC first."
        };
        if(id==0 || id==owner || !Host.TryGetItemType(id,out uint type)) return hint;
        if(kind==Marker.Use)
        {
            if((type & 0x10010)!=0 || (id>>28)==5 ||
                !Host.TryGetObjectOwnershipInfo(id,out uint container,out uint wielder,out _) ||
                container!=0 || wielder!=0) return hint;
        }
        else if(kind==Marker.Portal ? (type & 0x10000)==0 :
            (type & 0x10)==0 || (id>>28)==5 || !Host.HasObjectIsAttackable || Host.ObjectIsAttackable(id)) return hint;
        if(!Host.TryGetObjectName(id,out string label) ||
           !Host.TryGetObjectPosition(id,out uint cell,out float x,out float y,out float z) ||
           cell==0 || Host.GetSelectedItemId()!=id || session!=Volatile.Read(ref epoch)) return hint;
        return route.Add(kind,here,label,Position.FromCell(cell,x,y,z));
    }

    public override void OnTick()
    {
        if(!view.Active && Volatile.Read(ref pending)==null) return;
        var request=Interlocked.Exchange(ref pending,null);
        int current=Volatile.Read(ref epoch);
        if(request?.Session!=current || request.Snapshot.Revision!=view.Revision) request=null;
        long now=Environment.TickCount64;
        if(request==null && (!view.Active || now<next)) return;
        if(request!=null) name=request.Name;
        if(view.Retry) { Finish(""); return; }
        bool stopping=view.Active && request?.Action==Marker.Walk;
        try
        {
            uint id=loggedOut?0:Host.GetPlayerId();
            if(view.Active && (session!=current || loggedOut)) { Finish("Session ended."); return; }
            next=now+150;
            bool portaling=Host.IsPortaling();
            if(view.Active && route.Waiting)
            {
                if(stopping || now>=portalDeadline) { Finish(stopping?"":"Portal timeout."); return; }
                if(portaling) entered=true;
                if(!entered || portaling || id==0) return;
            }
            if(id==0 || (view.Active && owner!=id) || portaling
                || !Host.TryGetPlayerPose(out uint cell,out float x,out float y,out float z,out _,out _,out _,out _)
                || cell==0 || current!=Volatile.Read(ref epoch))
            {
                if(view.Active && route.Waiting && id==owner) return;
                if(view.Active) Finish("Interrupted.");
                else Update(false,false,"Enter the world first.");
                return;
            }
            if(!view.Active) { session=current; owner=id; route=new(); }
            var here=Position.FromCell(cell,x,y,z);
            if(route.Waiting)
            {
                route.Land(here);
                if(route.Count>=10000) Finish("Point limit.");
                else Update(true,false,"Arrived. Recording resumed.");
                return;
            }
            string? end=route.Sample(here,stopping);
            if(end!=null || stopping) Finish(end??"");
            else if(request!=null && request.Action!=Marker.Walk)
            {
                string result=RecordSelection(request.Action,here);
                if(route.Waiting) { entered=false; portalDeadline=now+120000; }
                if(route.Count>=10000) Finish("Point limit.");
                else Update(true,false,result);
            }
            else if(!view.Active) Update(true,false,"Select a target to add a waypoint.");
            else if(view.Count!=route.Count) view=view with {Count=route.Count,Length=route.Length};
        }
        catch(Exception) { if(view.Active) Finish("Position unavailable."); else Update(false,false,"Position unavailable."); }
    }
    public override void Shutdown() { if(view.Active || view.Retry) Finish("Unloading."); }
}

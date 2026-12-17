using System.Runtime.InteropServices;
using ImGuiNET;
using RynthCore.PluginCore;

namespace NavRecorder;

public sealed class RecorderPlugin : RynthPluginBase
{
    public const string Version="1.1.0";
    public override uint MinimumApiVersion => 92;
    // Phosphor Path. Rynth owns the frame, toolbar and ImGui context.
    internal static readonly IntPtr Manifest=Marshal.StringToCoTaskMemUTF8(
        """{"version":1,"windows":[{"id":"navrecorder","title":"Nav Recorder","surface":"window:navrecorder","icon":"\uE39C","width":312,"height":222,"minWidth":270,"minHeight":200,"bar":true}]}""");

    private sealed record View(bool Active,bool Retry,int Count,double Length,string Status,int Revision,bool Waiting=false,int Portals=0,int Npcs=0);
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

    internal int RenderEmbedded(string? surface,float width,float height)
    {
        if(surface is not ("window:navrecorder" or "window:navrecorder:popout") || ImGui.GetCurrentContext()==IntPtr.Zero) return 0;
        var state=view;
        int current=Volatile.Read(ref epoch);
        void Queue(Marker action) =>
            Interlocked.CompareExchange(ref pending,new(state,input.Trim(),current,action),null);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding,5f);
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing,new System.Numerics.Vector2(7,6));
        try
        {
            ImGui.TextColored(state.Active?new(1,.64f,.43f,1):new(.42f,.85f,.76f,1),
                state.Waiting?"PORTAL":state.Active?"RECORDING":state.Retry?"UNSAVED":state.Count>1?"STOPPED":"READY");
            ImGui.SameLine();
            ImGui.TextDisabled($"{state.Count} points   /   {state.Length:F0} m");
            if(ImGui.IsItemHovered()) ImGui.SetTooltip(folder);
            ImGui.SetNextItemWidth(-1);
            ImGui.InputTextWithHint("##route","Route name (optional)",ref input,49);
            ImGui.PushStyleColor(ImGuiCol.Button,state.Active?new System.Numerics.Vector4(.63f,.22f,.16f,1):new(.03f,.38f,.33f,1));
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered,state.Active?new System.Numerics.Vector4(.78f,.30f,.21f,1):new(.04f,.49f,.42f,1));
            try
            {
                if(ImGui.Button(state.Active?"Stop Nav":state.Retry?"Retry Save":"Start Nav",new(-1,30))) Queue(Marker.Walk);
            }
            finally { ImGui.PopStyleColor(2); }
            ImGui.BeginDisabled(!state.Active || state.Waiting);
            try
            {
                float half=(ImGui.GetContentRegionAvail().X-7)/2;
                if(ImGui.Button($"+ Portal  ({state.Portals})###portal",new(half,26))) Queue(Marker.Portal);
                ImGui.SameLine();
                if(ImGui.Button($"+ NPC  ({state.Npcs})###npc",new(-1,26))) Queue(Marker.Npc);
            }
            finally { ImGui.EndDisabled(); }
            ImGui.Separator();
            ImGui.TextWrapped(state.Status);
        }
        finally { ImGui.PopStyleVar(2); }
        return 1;
    }

    private void Update(bool active,bool retry,string text) =>
        view=new(active,retry,route.Count,route.Length,text,view.Revision+1,active && route.Waiting,route.Portals,route.Npcs);

    private void Finish(string reason)
    {
        if(route.Count<2) { Update(false,false,reason+" No movement to save."); return; }
        try { Update(false,false,reason+" Saved "+route.Save(folder,name)); }
        catch(Exception ex) { Update(false,true,"Save failed. "+ex.Message); }
    }

    private string RecordSelection(Marker kind,Position here)
    {
        uint id=Host.GetSelectedItemId();
        string hint=kind==Marker.Portal?"Select a portal first.":"Select a friendly NPC first.";
        if(id==0 || id==owner || !Host.TryGetItemType(id,out uint type)) return hint;
        if(kind==Marker.Portal ? (type & 0x10000)==0 :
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

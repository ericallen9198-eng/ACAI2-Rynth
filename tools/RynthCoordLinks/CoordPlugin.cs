using RynthCore.PluginCore;

namespace RynthCoordLinks;

public sealed class CoordPlugin : RynthPluginBase
{
    public const string Version="0.1.0";
    readonly RetailNavLinks links=new();
    ClickListener? listener;
    string status="starting";
    volatile bool enabled;
    string? pending;
    int printed,clicked;
    public override int Initialize()
    {
        try {
            if(!Host.HasWriteToChat || !Host.HasInvokeChatParser) status="missing chat API";
            else {
                listener=new ClickListener(Click);
                status=listener.Start();
                enabled=status=="ready";
            }
        } catch(Exception ex) { status=ex.GetType().Name+": "+ex.Message; }
        Host.Log("[RynthCoordLinks] "+status);
        return 0;
    }
    bool Click(int kind,int id)
    {
        if(kind!=0x10000001 || !enabled) return false;
        lock(links)
        {
            if(!enabled) return false;
            return links.Click(kind,id,(name,ns,ew)=>{
                Interlocked.Exchange(ref pending,FormattableString.Invariant(
                    $"/rnav arrow {Math.Abs(ns):F2}{(ns<0?'S':'N')}, {Math.Abs(ew):F2}{(ew<0?'W':'E')}"));
                Interlocked.Increment(ref clicked);
            });
        }
    }
    public override void OnTick()
    {
        if(Volatile.Read(ref pending)==null) return;
        string? command=Interlocked.Exchange(ref pending,null);
        if(command!=null && enabled && !Host.InvokeChatParser(command))
            Host.WriteToChat("[CoordLinks] Arrow request failed. Check RynthNav.",1);
    }
    public override void OnChatWindowText(string? text,int type,ref int eat)
    {
        if(!enabled || eat!=0 || string.IsNullOrEmpty(text) || text.Length>1900 || !ChatCoords.MayHaveCoords(text)) return;
        string rendered;
        lock(links) rendered=links.Format(text);
        if(rendered!=text && Host.WriteToChat(rendered,type))
        {
            eat=1;
            Interlocked.Increment(ref printed);
        }
    }
    public override void OnChatBarEnter(string? text,ref int eat)
    {
        if(eat!=0 || text==null) return;
        var parts=text.Trim().Split(' ',2,StringSplitOptions.RemoveEmptyEntries);
        if(parts.Length==0 || !parts[0].Equals("/coordlinks",StringComparison.OrdinalIgnoreCase)) return;
        eat=1;
        var arg=parts.Length>1?parts[1].Trim().ToLowerInvariant():"status";
        if(arg=="off") { enabled=false; OnLogout(); }
        if(arg=="on") enabled=status=="ready";
        if(arg=="test" && enabled)
        {
            string line;
            lock(links) line=links.Format("[CoordLinks] Local arrow test: 62.3s, 65.2w");
            Host.WriteToChat(line,1);
            return;
        }
        Host.WriteToChat($"[CoordLinks] {status}, {(enabled?"on":"off")}. Lines {printed}, clicks {clicked}. /coordlinks test | on | off",1);
    }
    public override void OnLogout()
    {
        lock(links) { links.Clear(); Interlocked.Exchange(ref pending,null); }
    }
    public override void Shutdown()
    {
        enabled=false;
        listener?.Stop();
        OnLogout();
    }
}

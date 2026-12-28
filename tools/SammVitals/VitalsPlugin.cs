using RynthCore.PluginCore;
using RynthCore.PluginSdk.Net;
using RynthCore.Plugin.RynthAi;
namespace SammVitals;

public sealed class VitalsPlugin : RynthPluginBase
{
    public const string Version="1.0.0";
    const uint Samm=0x500000C8;
    const string Root=@"C:\Games\RynthSuite\RynthLua\Data\SammBloodMageSupport\";
    const string Lease=Root+"support.request", Output=Root+"support.vitals";
    readonly FellowVitalsBook book=new();
    long next,leaseCheck;
    string token="";
    bool mine;
    public override int Initialize()
    {
        uint[] events={GameEventType.FellowshipFullUpdate,GameEventType.FellowshipUpdateFellow,
            GameEventType.FellowshipQuit,GameEventType.FellowshipDismiss,GameEventType.FellowshipDisband};
        int result=Host.SetServerMessageInterest(ReadOnlySpan<uint>.Empty,events);
        Host.Log($"[SammVitals] Fellowship event subscription {result}");
        return 0;
    }
    bool Active()=>Host.GetPlayerId()==Samm && Host.TryGetWorldName(out var world)
        && world.Equals("DreamWeave",StringComparison.OrdinalIgnoreCase)
        && Host.TryGetObjectName(Samm,out var name) && name=="Samm";
    public void Receive(uint type,ReadOnlySpan<byte> body)
    {
        if(!Active())return;
        var now=DateTime.UtcNow;
        switch(type){
            case GameEventType.FellowshipFullUpdate:
                if(FellowshipFullUpdate.TryParse(body,out var full))
                    book.SetAll(full.Fellows.Select(f=>(f.Id,f.Name,f.MaxHealth,f.MaxStamina,f.MaxMana,f.Health,f.Stamina,f.Mana)),now);
                break;
            case GameEventType.FellowshipUpdateFellow:
                if(FellowshipUpdateFellow.TryParse(body,out var one)){
                    var f=one.Fellow;
                    book.Update(f.Id,f.Name,f.MaxHealth,f.MaxStamina,f.MaxMana,f.Health,f.Stamina,f.Mana,now);
                }
                break;
            case GameEventType.FellowshipQuit:
            case GameEventType.FellowshipDismiss:
                if(FellowshipMemberLeft.TryParse(body,type==GameEventType.FellowshipDismiss,out var left)){
                    if(left.FellowId==Samm)book.Clear();else book.Remove(left.FellowId);
                }
                break;
            case GameEventType.FellowshipDisband:book.Clear();break;
        }
    }
    void Stop(){
        token="";
        if(mine){try{File.Delete(Output);}catch(IOException){}catch(UnauthorizedAccessException){}mine=false;}
    }
    public override void OnLogout(){book.Clear();Stop();}
    public override void Shutdown()=>OnLogout();
    public override void OnTick()
    {
        long tick=Environment.TickCount64;
        if(tick<next)return;
        next=tick+750;
        try{
            if(!Active()){if(mine)OnLogout();return;}
            var now=DateTime.UtcNow;
            if(tick>=leaseCheck){
                leaseCheck=tick+1500;
                var info=new FileInfo(Lease);
                if(!info.Exists||info.Length>48||(now-info.LastWriteTimeUtc).TotalSeconds is <0 or >20){Stop();return;}
                token=File.ReadAllText(Lease).Trim();
                if(token.Length==0||!token.All(char.IsAsciiDigit)){Stop();return;}
            }
            if(token=="")return;
            var rows=new List<string>{token+" "+tick};
            foreach(var m in book.Members){
                if(m.Id==Samm || m.MaxHealth==0 || m.Health==0 || (now-m.UpdatedAt).TotalSeconds is <0 or >12)continue;
                rows.Add($"{m.Id} {m.Pct(FellowVital.Health)} {m.Pct(FellowVital.Stamina)} {m.UpdatedAt.Ticks}");
            }
            File.WriteAllLines(Output+".tmp",rows);
            File.Move(Output+".tmp",Output,true);
            mine=true;
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
}

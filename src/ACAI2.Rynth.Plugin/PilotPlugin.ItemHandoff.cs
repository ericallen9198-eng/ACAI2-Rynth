using System.Text.Json;
using ACAI2.Rynth.Core;
using ACAI2.Rynth.Core.Keyfer;
namespace ACAI2.Rynth.Plugin;

public sealed partial class PilotPlugin
{
    private ItemHandoff? handoff;
    private DateTime nextHandoffTick;
    private string StartHandoff(HandoffRequest request,SessionLease lease,DateTime now)
    {
        handoff??=new ItemHandoff(DataRoot,lease.Identity.Server,lease.Identity.Character,lease.InstanceId,new NativeHandoff(this,lease));
        return handoff.Begin(request,now);
    }
    private void ResetHandoff(){handoff?.Stop();handoff=null;nextHandoffTick=DateTime.MinValue;}
    private sealed class NativeHandoff(PilotPlugin plugin,SessionLease lease):IItemHandoffNative
    {
        private readonly HandoffGuard guard=new(plugin.Host);
        private CarriedItem? sentItem;
        private void Session()
        {
            if(!plugin.AcceptCallbacks||plugin.observations?.Current!=lease||lease.Token.IsCancellationRequested||
                plugin.Host.GetPlayerId()!=lease.Identity.PlayerId||!plugin.keyferSettings.Matches(lease.Identity))throw new InvalidOperationException("Keyfer session changed");
        }
        public HandoffFrame Read(uint itemId=0,uint recipientId=0)
        {
            Session();var host=plugin.Host;uint player=lease.Identity.PlayerId;
            if(!host.HasGiveObjectTo||!host.HasGetBusyState||!host.HasGetCurrentCombatMode||!host.HasGetPlayerVitals||!host.HasIsPortaling||!host.HasGetPluginInterface)
                throw new InvalidOperationException("Native handoff APIs unavailable");
            string blocker=host.IsPortaling()?"I'm travelling; ask again when I've settled.":host.GetCurrentCombatMode()!=1?"Put me in peace mode before asking for an item.":
                !host.TryGetPlayerVitals(out uint hp,out _,out _,out _,out _,out _)||hp==0?"I'm not alive and ready for a handoff.":"";
            if(!host.TryGetObjectPosition(player,out uint cell,out float x,out float y,out float z))throw new InvalidOperationException("Position unavailable");
            if(blocker.Length>0)return new(blocker,new(cell,x,y,z),[],[]);
            string? json=host.GetPluginExportJson("RynthAi","RynthPluginGetItemToolJson");
            if(json is not {Length:>0 and <=32768})throw new InvalidOperationException("Chest state unavailable");
            using(var doc=JsonDocument.Parse(json))
                if(doc.RootElement.GetProperty("chest").GetProperty("running").GetBoolean())return new("Stop chest pulling first, then ask for the item.",new(cell,x,y,z),[],[]);
            var items=CarriedInventoryReader.Read(player,host.GetContainerContents,id=>
            {
                var item=plugin.ReadCarriedItem(id,out uint container,out uint wearer,out bool? pack);
                return new OwnedInventoryEntry(item,container,wearer,pack);
            });
            var people=new List<HandoffPlayer>();var ids=host.GetLiveObjectIds();
            if(ids.Length>4096)throw new InvalidOperationException("Nearby-player scan exceeds bound");
            foreach(uint id in ids)
                if(id!=player&&host.TryGetObjectBitfield(id,out uint bits)&&(bits&8)!=0&&host.TryGetObjectName(id,out string name)&&
                    host.TryGetObjectPosition(id,out uint c,out float px,out float py,out float pz))people.Add(new(id,name,new(c,px,py,pz)));
            bool recipientOwns=false;
            if(sentItem is {} bound&&itemId==bound.Id&&recipientId!=0&&plugin.ObjectBelongsToPlayer(itemId,recipientId))
            {
                try
                {
                    var received=plugin.ReadCarriedItem(itemId,out _,out _,out _);
                    recipientOwns=received.Template==bound.Template&&received.Name==bound.Name&&received.Created==bound.Created;
                }
                catch{ /* Optional recipient cache can vanish before the authoritative server result. */ }
            }
            Session();return new("",new(cell,x,y,z),items,people.ToArray(),recipientOwns);
        }
        public void Acquire(){Session();guard.Acquire();}
        public bool RenewHold(){Session();return guard.Hold()&&!guard.Running;}
        public bool HeldAndIdle()=>RenewHold()&&plugin.Host.GetBusyState()==0&&guard.Idle();
        public bool Give(uint item,uint recipient)
        {
            Session();if(!HeldAndIdle())throw new InvalidOperationException("Handoff hold lost");
            sentItem=plugin.ReadCarriedItem(item,out _,out uint wearer,out _);
            if(wearer!=0||!plugin.ObjectBelongsToPlayer(item,lease.Identity.PlayerId))throw new InvalidOperationException("Item ownership changed");
            // Never amount=0 (which means the entire stack).
            return plugin.Host.GiveObjectTo(item,recipient,1);
        }
        public void Release(bool resume)
        {
            bool valid=plugin.AcceptCallbacks&&plugin.observations?.Current==lease&&!lease.Token.IsCancellationRequested;
            if(valid)guard.Release(resume); // Otherwise let the old hold expire; never alter a new login.
        }
    }
}

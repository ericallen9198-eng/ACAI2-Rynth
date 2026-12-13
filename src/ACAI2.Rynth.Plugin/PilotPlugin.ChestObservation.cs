using ACAI2.Rynth.Core.Keyfer;
namespace ACAI2.Rynth.Plugin;

public sealed partial class PilotPlugin
{
    private uint signaledChest;
    private DateTime nextChestPoll;
    private readonly Dictionary<uint,(uint SourceId,string Chest,string Location,uint Template,long Created,DateTime Seen)> chestItems=[];
    private readonly Dictionary<uint,DateTime> receiptIds=[];
    public override void OnViewObjectContents(uint id)=>Volatile.Write(ref signaledChest,id);
    private void SampleOwnChest(KeyferSession session,uint player,DateTime now)
    {
        uint signaled=Interlocked.Exchange(ref signaledChest,0);
        if(now<nextChestPoll&&signaled==0)return;nextChestPoll=now.AddMilliseconds(200);
        if(Host.HasGetPluginExportJson)
            session.ObserveChest(Host.GetPluginExportJson("RynthAi","RynthPluginGetItemToolJson"));
        if(!Host.HasGetGroundContainerId||!Host.HasGetContainerContents||!Host.HasGetObjectOwnershipInfo)return;
        uint container=signaled!=0?signaled:Host.GetGroundContainerId();
        if(container!=0&&Host.TryGetObjectName(container,out string chest)&&chest.Length<=120&&container!=player&&Host.TryGetObjectOwnershipInfo(container,out uint sourceOwner,out uint sourceWearer,out _)&&sourceOwner==0&&sourceWearer==0)
        {
            var ids=new uint[512];int count=Host.GetContainerContents(container,ids);
            if(count>=0&&count<ids.Length)for(int i=0;i<count&&chestItems.Count<512;i++)
            {
                uint id=ids[i];
                if(!receiptIds.ContainsKey(id)&&Host.TryGetObjectOwnershipInfo(id,out uint owner,out _,out _)&&owner==container)
                {
                    try
                    {
                        var item=ReadCarriedItem(id,out _,out _,out _);
                        string location=Host.TryGetObjectPosition(container,out uint cell,out float x,out float y,out float z)?FormattableString.Invariant($"cell 0x{cell:X8}; local {x:0.0}, {y:0.0}, {z:0.0}"):"";
                        chestItems[id]=(container,chest,location,item.Template,item.Created,now);
                    }catch{ /* A cold source item cannot establish provenance. */ }
                }
            }
        }
        foreach(var pair in chestItems.ToArray())
        {
            uint id=pair.Key;
            if(now-pair.Value.Seen>TimeSpan.FromSeconds(15)){chestItems.Remove(id);continue;}
            if(!Host.TryGetObjectOwnershipInfo(id,out uint owner,out uint wearer,out _))continue;
            if(!ObjectBelongsToPlayer(id,player)||!Host.TryGetObjectName(id,out string name))continue;
            try
            {
                var item=ReadCarriedItem(id,out _,out _,out _);
                if(item.Template!=pair.Value.Template||item.Created!=pair.Value.Created)continue;
                session.ObserveItemOrigin(item,pair.Value.SourceId,pair.Value.Chest,pair.Value.Location,now);
                // Preserve the existing historical chest-Keep correlation only
                // for actual chest-named sources; corpses/caches use provenance.
                if(pair.Value.Chest.EndsWith("Chest",StringComparison.OrdinalIgnoreCase))session.ObserveChestReceipt(id,name,pair.Value.Chest);
                receiptIds[id]=now;chestItems.Remove(id);
            }catch{ /* Do not guess the source when metadata is incomplete. */ }
        }
        foreach(var id in receiptIds.Where(x=>now-x.Value>TimeSpan.FromMinutes(1)).Select(x=>x.Key).ToArray())receiptIds.Remove(id);
        if(receiptIds.Count>1024)foreach(var id in receiptIds.OrderBy(x=>x.Value).Take(receiptIds.Count-1024).Select(x=>x.Key).ToArray())receiptIds.Remove(id);
    }
    private void ResetChestObservation(){chestItems.Clear();receiptIds.Clear();Volatile.Write(ref signaledChest,0);nextChestPoll=DateTime.MinValue;}
}

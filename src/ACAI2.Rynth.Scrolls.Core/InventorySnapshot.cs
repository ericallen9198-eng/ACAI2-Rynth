namespace ACAI2.Rynth.Scrolls.Core;

public sealed record InventoryObject(InventoryItem Item,uint Container,uint Wielder,bool? MayContainItems);

// Container enumeration and metadata are read from the stock host's cached
// ownership/PWD snapshots. Never gate recursion on the live GetNumContainedItems
// call: it returns -1 on the plugin pump, even for a full backpack.
public static class InventorySnapshot
{
    public static InventoryItem[] Read(uint player,Func<uint,uint[],int> contents,Func<uint,InventoryObject> item,int limit=2048)
    {
        if(player==0||limit is <2 or >2048)throw new ArgumentOutOfRangeException(nameof(player));
        var found=new List<InventoryItem>();var seen=new HashSet<uint>();var containers=new Queue<uint>();containers.Enqueue(player);
        var buffer=new uint[limit];
        while(containers.TryDequeue(out uint container))
        {
            int n=contents(container,buffer);
            if(n<0||n>=buffer.Length)throw new InvalidOperationException("Inventory snapshot incomplete or at its bound; wait and Rescan.");
            for(int i=0;i<n;i++)
            {
                uint id=buffer[i];
                if(id==0||id==player)throw new InvalidOperationException("Inventory snapshot contains an invalid ownership cycle; wait and Rescan.");
                if(!seen.Add(id))continue;
                if(seen.Count>limit)throw new InvalidOperationException("Inventory exceeds scan bound.");
                var entry=item(id);var value=entry.Item;
                if(value.Id!=id||value.Template==0||string.IsNullOrWhiteSpace(value.Name)||value.Count<=0)
                    throw new InvalidOperationException("Inventory metadata incomplete; wait and Rescan.");
                if(entry.Container!=container&&entry.Wielder!=container)
                    throw new InvalidOperationException("Inventory changed during the scan; wait and Rescan.");
                found.Add(value);
                // Missing capacity is unknown, not proof of an empty/non-container
                // item. Safe snapshot enumeration is the bounded fallback.
                if(entry.MayContainItems!=false)containers.Enqueue(id);
            }
        }
        return found.ToArray();
    }

    public static int Quantity(int? stack,int? maximum)
    {
        if(stack is >0)return stack.Value;
        if(maximum is >1)throw new InvalidOperationException("A component stack quantity is unavailable; wait and Rescan.");
        return 1; // ordinary non-stackable objects have no positive stack size
    }
}

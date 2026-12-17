using ACAI2.Protocol;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace ACAI2.Rynth.Core.Keyfer;

public sealed record CarriedItem(uint Id,uint Template,string Name,int Count,uint ItemType,long Created,bool Equipped,string[] CachedSpells,bool? Stackable=null,bool QuantityKnown=true,string SpellDetails="Cached names only; an empty list does not prove no spells.",string Details="");
public sealed record ItemOrigin(uint Id,uint Template,string Name,long Created,string Session,DateTime AcquiredUtc,uint SourceId,string Source,string Location,int? ObservedQuantity);
public sealed record CarriedEvidence(CarriedItem Item,ItemOrigin? Origin,bool EntireStackSourceKnown);
public sealed record CarriedSnapshot(string Server,string Character,string InstanceId,DateTime CapturedUtc,bool Available,int TotalItems,bool IsExcerpt,CarriedEvidence[] Items,string Status,string? FocusName=null,int? FocusMatches=null);
public sealed record OwnedInventoryEntry(CarriedItem Item,uint Container,uint Wielder,bool? MayContainItems);

public static class CarriedInventoryReader
{
    public static CarriedItem[] Read(uint player,Func<uint,uint[],int> contents,Func<uint,OwnedInventoryEntry> metadata)
    {
        if(player==0)throw new InvalidOperationException("Player inventory unavailable");
        var found=new List<CarriedItem>();var seen=new HashSet<uint>();var queue=new Queue<uint>();queue.Enqueue(player);var buf=new uint[2048];
        while(queue.TryDequeue(out var owner))
        {
            int n=contents(owner,buf);if(n<0||n>=buf.Length)throw new InvalidOperationException("Inventory snapshot incomplete");
            for(int i=0;i<n;i++)
            {
                uint id=buf[i];if(id==0||id==player)throw new InvalidOperationException("Invalid inventory ownership");
                if(!seen.Add(id))continue;if(seen.Count>2048)throw new InvalidOperationException("Inventory exceeds 2048-object bound");
                var x=metadata(id);
                if(!CarriedInventoryLedger.Valid(x.Item)||x.Item.Id!=id||x.Container!=owner&&x.Wielder!=owner)
                    throw new InvalidOperationException("Inventory changed or metadata unavailable");
                found.Add(x.Item);if(x.MayContainItems!=false)queue.Enqueue(id);
            }
        }
        return found.ToArray();
    }
}

// A current view is memory-only and must be refreshed after every login. The
// bounded journal stores native source observations, never current ownership.
public sealed class CarriedInventoryLedger
{
    private sealed record Journal(string Server,string Character,ItemOrigin[] Origins);
    private readonly string server,character,instance,path;
    private Dictionary<uint,ItemOrigin> origins=[];
    private CarriedItem[] current=[];private DateTime captured,nextSave;private bool available,dirty,saveFailed;
    private string status="Current packs have not been sampled yet.";
    public CarriedInventoryLedger(string server,string character,string instance,string root)
    {
        this.server=server;this.character=character;this.instance=instance;
        path=Path.Combine(root,"KeyferInventory",IdentityPaths.SafeSegment(server),IdentityPaths.SafeSegment(character),"origins.json");
        try
        {
            if(File.Exists(path)&&new FileInfo(path).Length<=524288)
            {
                var j=JsonSerializer.Deserialize<Journal>(File.ReadAllText(path));
                if(j?.Server==server&&j.Character==character&&j.Origins is {Length:<=1024}&&j.Origins.All(ValidOrigin))
                    origins=j.Origins.GroupBy(x=>x.Id).ToDictionary(g=>g.Key,g=>g.Last());
            }
        }catch{ /* No unverified source is preferable to inventing one. */ }
    }
    public static bool Text(string? s,int max)=>s is {Length:>0}&&s.Length<=max&&!s.Any(char.IsControl);
    public static bool Valid(CarriedItem? x)=>x!=null&&x.Id!=0&&x.Template!=0&&Text(x.Name,160)&&x.Count is >0 and <=1000000&&(x.QuantityKnown||x.Count==1)&&!(x.Stackable==false&&x.Count!=1)&&x.Created>=0&&
        x.Details is {Length:<=320}&&!x.Details.Any(char.IsControl)&&Text(x.SpellDetails,240)&&x.CachedSpells is {Length:<=32}&&x.CachedSpells.All(s=>Text(s,100));
    public static bool ValidOrigin(ItemOrigin? x)=>x!=null&&x.Id!=0&&x.Template!=0&&Text(x.Name,160)&&x.Created>=0&&Text(x.Session,128)&&
        x.SourceId!=0&&Text(x.Source,160)&&x.Location is {Length:<=160}&&!x.Location.Any(char.IsControl)&&(x.ObservedQuantity==null||x.ObservedQuantity is >0 and <=1000000)&&x.AcquiredUtc.Year>=2020;
    public void Update(CarriedItem[] items,DateTime now)
    {
        if(items.Length>2048||items.Any(x=>!Valid(x))||items.Select(x=>x.Id).Distinct().Count()!=items.Length){Unavailable(now);return;}
        current=items.ToArray();captured=now;available=true;status="Fresh owned-inventory snapshot. Cached spell names are optional appraisal data, not a new identify.";
        // Missing items are not owned now, but their bounded origin records can
        // survive death/recovery and be matched again using a creation stamp.
        Save(now);
    }
    private IEnumerable<ItemOrigin> RetainedOrder()
    {
        var held=current.ToDictionary(x=>x.Id,x=>(x.ItemType&(1u|256u|32768u))!=0?2:1);
        return origins.Values.OrderBy(x=>held.GetValueOrDefault(x.Id)).ThenBy(x=>x.AcquiredUtc);
    }
    public string Status(DateTime now)=>(available&&now>=captured&&now-captured<=TimeSpan.FromSeconds(10)?$"packs {current.Length} objects; {origins.Count} origin records":"packs unavailable; waiting for a fresh scan")+(saveFailed?"; origin journal could not be saved":"");
    public void Forget(uint id,DateTime now){if(origins.TryGetValue(id,out var old)&&old.Created==0&&origins.Remove(id))dirty=true;if(current.Any(x=>x.Id==id))Unavailable(now);}
    public void ForgetAll(DateTime now){origins.Clear();dirty=true;Unavailable(now);}
    public void Unavailable(DateTime now){current=[];captured=now;available=false;status="Current inventory unavailable; do not infer ownership from old chest memories.";}
    public void ObserveOrigin(CarriedItem item,uint sourceId,string source,string location,DateTime now)
    {
        var origin=new ItemOrigin(item.Id,item.Template,item.Name,item.Created,instance,now,sourceId,source,location,item.QuantityKnown?item.Count:null);
        if(!Valid(item)||!ValidOrigin(origin))return;
        if(source.Equals("Corpse of "+character,StringComparison.OrdinalIgnoreCase)&&Source(item)!=null)return;
        origins[item.Id]=origin;dirty=true;
        if(origins.Count>1024)origins.Remove(RetainedOrder().First().Id);
        Save(now);
    }
    private ItemOrigin? Source(CarriedItem x)
    {
        if(!origins.TryGetValue(x.Id,out var o)||o.Template!=x.Template||o.Name!=x.Name)return null;
        // A missing creation stamp cannot prove continuity across client restarts.
        if(o.Created!=x.Created||(x.Created==0&&o.Session!=instance))return null;
        return o;
    }
    public string? NamedItem(string question,DateTime now)
    {
        if(!available||now<captured||now-captured>TimeSpan.FromSeconds(10))return null;
        bool Mentions(string name)
        {
            // Avoid constructing one regex per unique item on every question.
            for(int start=0;start<question.Length;)
            {
                int at=question.IndexOf(name,start,StringComparison.OrdinalIgnoreCase);if(at<0)return false;
                int end=at+name.Length;
                if((at==0||!char.IsLetterOrDigit(question[at-1]))&&(end==question.Length||!char.IsLetterOrDigit(question[end])))return true;
                start=at+1;
            }
            return false;
        }
        var names=current.Select(x=>x.Name).Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(Mentions)
            .OrderByDescending(n=>n.Length).ToArray();
        return names.Length>0&&(names.Length==1||names.Skip(1).All(n=>names[0].Contains(n,StringComparison.OrdinalIgnoreCase)))?names[0]:null;
    }
    internal IReadOnlyList<CarriedItem>? FreshItems(DateTime now)=>Summary(now).Available?current:null;
    public CarriedItem[]? Find(string description,DateTime now)
    {
        if(!Summary(now).Available)return null;
        var terms=PackSearch.Terms(description);
        return terms.Length==0?[]:current.Where(x=>terms.All(t=>PackSearch.Matches(PackSearch.Index(x),t))).ToArray();
    }
    public CarriedSnapshot Summary(DateTime now)=>new(server,character,instance,captured,available&&now>=captured&&now-captured<=TimeSpan.FromSeconds(10),current.Length,current.Length>0,[],"Count only. No specific item check was requested. Do not claim presence or absence.");
    public CarriedSnapshot Snapshot(string question,DateTime now,string? focus=null)
    {
        bool fresh=available&&captured<=now.AddSeconds(5)&&now-captured<=TimeSpan.FromSeconds(10);
        if(!fresh)return new(server,character,instance,captured,false,0,false,[],"Current packs are unavailable or stale; historical records are not current ownership.");
        focus??=NamedItem(question,now);
        var terms=PackSearch.Terms(question);
        bool weapons=Regex.IsMatch(question,@"\b(?:weapons?|axes?|swords?|wands?|bows?|spear|yari)\b",RegexOptions.IgnoreCase);
        int exact=0;
        int Rank(CarriedItem x)
        {
            var index=PackSearch.Index(x);
            int hits=terms.Count(t=>PackSearch.Matches(index,t));
            if(terms.Length>0&&hits==terms.Length)exact++;
            return (focus!=null&&x.Name.Equals(focus,StringComparison.OrdinalIgnoreCase)?10000:0)+hits*100+
                (weapons&&(x.ItemType&(1u|256u|32768u))!=0?20:0);
        }
        var selected=current.OrderByDescending(Rank).ThenByDescending(x=>Source(x)!=null).ThenBy(x=>x.Id).Take(24).Select(x=>new CarriedEvidence(x,Source(x),x.QuantityKnown&&x.Stackable==false&&x.Count==1&&Source(x)?.ObservedQuantity==1)).ToArray();
        return new(server,character,instance,captured,true,current.Length,current.Length>selected.Length,selected,status+(terms.Length==0?"":$" Full scan: {exact} objects match all indexed words [{string.Join(", ",terms)}]. Missing cached fields and alternate names can hide matches.")+" This is a query-ranked excerpt; omission does not prove absence. Origins are native observed transfers; unknown origins remain unknown. Stack origins do not prove every unit's source.",focus,focus==null?null:current.Count(x=>x.Name.Equals(focus,StringComparison.OrdinalIgnoreCase)));
    }
    public bool Save(DateTime now,bool force=false)
    {
        if(!dirty||!force&&now<nextSave)return true;nextSave=now.AddSeconds(30);
        try
        {
            string json=JsonSerializer.Serialize(new Journal(server,character,origins.Values.ToArray()));
            while(System.Text.Encoding.UTF8.GetByteCount(json)>524288&&origins.Count>0)
            {
                origins=RetainedOrder().TakeLast(origins.Count/2).ToDictionary(x=>x.Id);
                json=JsonSerializer.Serialize(new Journal(server,character,origins.Values.ToArray()));
            }
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);File.WriteAllText(path+".tmp",json);File.Move(path+".tmp",path,true);dirty=false;saveFailed=false;return true;
        }catch{saveFailed=true;return false;}
    }
}

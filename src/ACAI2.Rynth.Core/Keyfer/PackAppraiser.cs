using ACAI2.Protocol;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace ACAI2.Rynth.Core.Keyfer;

// Session-owned. The only native operation permitted here is a checked ID request.
public sealed class PackAppraiser
{
    private readonly string file;
    private readonly Dictionary<uint,CarriedItem> saved=[];
    private readonly Dictionary<uint,DateTime> retry=[];
    private readonly Dictionary<string,(CarriedItem Item,int Page,DateTime Until)> focus=new(StringComparer.OrdinalIgnoreCase);
    private sealed record Query(string Channel,string Speaker,CarriedItem Target,DateTime Until);
    private readonly Dictionary<string,Query> waiting=new(StringComparer.OrdinalIgnoreCase);
    private CarriedItem[] held=[];
    private CarriedItem? pending;
    private DateTime deadline,next,saveAt,priorityUntil;
    private string priority="";
    private bool dirty,failed;
    public bool Enabled {get;private set;}=true;
    public bool Background {get;private set;}=true;
    private string state="waiting for inventory";
    private int sent;
    public PackAppraiser(string root,string server,string name)
    {
        file=Path.Combine(root,"KeyferInventory",IdentityPaths.SafeSegment(server),IdentityPaths.SafeSegment(name),"appraisals.json");
        try
        {
            if(File.Exists(file)&&new FileInfo(file).Length<=8388608)
                foreach(var x in (JsonSerializer.Deserialize<CarriedItem[]>(File.ReadAllText(file))??[]).Take(2048))
                    if(CarriedInventoryLedger.Valid(x)&&x.Created>0&&Complete(x))saved[x.Id]=x;
        }catch{saved.Clear();}
    }
    static bool Same(CarriedItem a,CarriedItem b)=>a.Id==b.Id&&a.Template==b.Template&&a.Created==b.Created&&a.Name==b.Name;
    static bool Complete(CarriedItem x)=>x.SpellDetails.StartsWith("Complete spell list",StringComparison.Ordinal);
    static bool Gear(CarriedItem x)=>(x.ItemType&(1u|2u|4u|8u|256u|32768u))!=0;
    static string Key(string channel,string speaker)=>channel+"\n"+speaker;
    public void Save()
    {
        if(!dirty)return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file+".tmp",JsonSerializer.Serialize(saved.Values.Where(x=>x.Created>0)));
            File.Move(file+".tmp",file,true);dirty=failed=false;
        }catch{failed=true;}
    }
    public string Control(string cmd)
    {
        switch(cmd)
        {
            case "appraise off": Enabled=false;waiting.Clear();state="paused";break;
            case "appraise on": Enabled=true;break;
            case "appraise manual": Enabled=true;Background=false;break;
            case "appraise auto": Enabled=Background=true;break;
        }
        return $"Appraisal {(!Enabled?"off":Background?"auto":"manual")} | {held.Count(Complete)}/{held.Length} gear identified | {sent} requests | {state}"+(failed?" | save failed":"");
    }
    public void Observe(IReadOnlyList<CarriedItem> items,DateTime now,Action<string,string,string> reply)
    {
        held=items.Where(Gear).ToArray();
        var ids=held.ToDictionary(x=>x.Id);
        foreach(var id in saved.Keys.ToArray())
            if(!ids.TryGetValue(id,out var live)||!Same(live,saved[id])){saved.Remove(id);dirty=true;}
        foreach(var x in held.Where(Complete))
        {
            retry.Remove(x.Id);
            if(!saved.TryGetValue(x.Id,out var old)||x.Details!=old.Details||!x.CachedSpells.SequenceEqual(old.CachedSpells))
            {saved[x.Id]=x;dirty=true;}
        }
        if(pending!=null&&(!ids.TryGetValue(pending.Id,out var found)||!Same(found,pending)||Complete(found)||now>=deadline))pending=null;
        foreach(var (key,w) in waiting.ToArray())
        {
            if(!ids.TryGetValue(w.Target.Id,out var item)||!Same(item,w.Target))waiting.Remove(key);
            else if(Complete(item)||now>=w.Until)
            {
                waiting.Remove(key);
                if(now<=w.Until.AddSeconds(5))reply(w.Channel,w.Speaker,Complete(item)?Page(key,item,0,now):"I couldn't finish identifying "+item.Name+". Try again when I'm idle.");
            }
        }
        if(now>=saveAt){Save();saveAt=now.AddSeconds(30);}
        if(retry.Count>2048)foreach(var id in retry.Keys.Where(x=>!ids.ContainsKey(x)).ToArray())retry.Remove(id);
    }
    public void Tick(DateTime now,bool idle,Func<CarriedItem,bool> identify)
    {
        if(!Enabled||now<next)return;
        next=now.AddSeconds(1);
        if(!idle){state="waiting for idle, chest stopped and no transfer";return;}
        if(pending!=null&&now<deadline)return;
        var candidates=held.Where(x=>!Complete(x)&&now>=retry.GetValueOrDefault(x.Id));
        var item=candidates.FirstOrDefault(x=>waiting.Values.Any(w=>Same(w.Target,x)))??
            candidates.FirstOrDefault(x=>now<priorityUntil&&(priority==""||x.Name.Contains(priority,StringComparison.OrdinalIgnoreCase)))??
            (Background?candidates.FirstOrDefault():null);
        if(item==null){state="idle";return;}
        retry[item.Id]=now.AddMinutes(2);
        if(!identify(item)){state="request refused or item changed";return;}
        pending=item;sent++;deadline=now.AddSeconds(6);next=now.AddSeconds(2);state="checking "+item.Name;
    }
    private string Page(string key,CarriedItem x,int page,DateTime now)
    {
        if(focus.Count>=64&&!focus.ContainsKey(key))focus.Remove(focus.MinBy(p=>p.Value.Until).Key);
        string text=x.Name+" | "+x.Details+" | "+(x.CachedSpells.Length==0?"No spells listed.":"Spells: "+string.Join(", ",x.CachedSpells));
        var pages=new List<string>();
        while(text.Length>164)
        {
            int n=text.LastIndexOf(' ',163);
            if(n<70)n=164;
            pages.Add(text[..n]);text=text[n..].TrimStart();
        }
        pages.Add(text);
        focus[key]=(x,page,now.AddMinutes(5));
        return page>=pages.Count?"That's the end of that ID.":pages[page]+(page+1<pages.Count?" (say next ID)":"");
    }
    public string? Ask(CarriedInventoryLedger ledger,InventoryQuestions questions,string channel,string speaker,string message,DateTime now)
    {
        string q=message.ToLowerInvariant(),key=Key(channel,speaker);
        if(q.Length>500||Regex.IsMatch(q,@"\b(give|hold|reserve|deliver|trade|sell|confirm|transfer)\b"))return null;
        bool more=q.Contains("next id");
        bool full=more||Regex.IsMatch(q,@"\b(full (id|appraisal|identification)|appraise|identify|wield|attack bonus|activation requirement|melee defense bonus|workmanship|read me the spells)\b");
        bool search=Regex.IsMatch(q,@"\b(do you have|got any|are you carrying|inspect|check|show|find|have you got)\b");
        if(!full&&!search)return null;
        if(!more&&Regex.IsMatch(q,@"\b(major|epic|legendary) ")&&!q.Contains("full id"))full=false;
        var items=ledger.FreshItems(now);
        if(items==null)return full?"Let me get a fresh look at my packs.":null;
        string? name=ledger.NamedItem(message,now);
        string kind=Regex.Match(q,@"\b(bow|wand|helm|mace|axe|sword|shirt|pants|breastplate|tetsubo)s?\b").Groups[1].Value;
        if(!full)
        {
            focus.Remove(key);waiting.Remove(key);
            if(search&&(kind!=""||Regex.IsMatch(q,@"\b(epic|major|legendary|armor|weapons?)\b")))
            {priority=kind;priorityUntil=now.AddMinutes(10);}
            return null;
        }
        CarriedItem? exact=null;
        int page=0;
        if(focus.TryGetValue(key,out var old)&&now<old.Until&&
            (more||(name==null&&kind==""&&!q.Contains("that one"))))
        {exact=old.Item;page=more?old.Page+1:0;}
        else if(more)return "Ask for the full ID again first.";
        if(exact==null&&name==null)exact=questions.Selected(channel,speaker,now);
        if(exact==null&&name==null&&q.Contains("that"))name=questions.Topic(channel,speaker,now);
        if(exact!=null&&kind!=""&&!exact.Name.Contains(kind,StringComparison.OrdinalIgnoreCase))exact=null;
        if(exact==null&&name==null&&kind=="")name=questions.Topic(channel,speaker,now);
        if(exact==null&&name==null&&kind=="")return "Which item should I examine? Give me its full name.";
        var matches=items.Where(x=>exact!=null?Same(x,exact):name!=null?x.Name.Equals(name,StringComparison.OrdinalIgnoreCase):
            PackSearch.Matches(x.Name.ToLowerInvariant(),kind)).ToArray();
        if(matches.Length!=1)return matches.Length==0?"I can't verify that item in my packs.":$"I found {matches.Length} matches. Which exact piece?";
        var target=matches[0];
        waiting.Remove(key);
        if(Complete(target))return Page(key,target,page,now);
        if(!Gear(target)||!Enabled)return "I can't actively identify that right now.";
        if(waiting.Count>=8)return "Let me finish checking the others first.";
        waiting[key]=new(channel,speaker,target,now.AddSeconds(18));
        if(target.Created>0&&saved.TryGetValue(target.Id,out var past)&&Same(target,past))
            return "Checking again. Last known: "+Page(key,past,0,now);
        return "Let me check "+target.Name+".";
    }
}

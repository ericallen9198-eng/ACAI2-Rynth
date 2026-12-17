using ACAI2.Protocol;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace ACAI2.Rynth.Core.Keyfer;

// Persist observed facts, never raw room transcripts or generated summaries.
public sealed class MuleDiary
{
    private sealed record Fact(DateTime At,string Kind,string Detail);
    private sealed record Watch(string Player,string Scope,string Words,DateTime At);
    private sealed record Book(Fact[] Facts,Watch[] Watches);
    private readonly List<Fact> facts=[];
    private readonly List<Watch> watches=[];
    private readonly string path;
    private DateTime next;
    private bool dirty,unreadable;
    public string Status=>unreadable?"diary unavailable":$"diary {facts.Count} entries";
    public MuleDiary(KeyferSettings config)
    {
        path=Path.Combine(config.DataRoot,"KeyferInventory",IdentityPaths.SafeSegment(config.keyferServer),IdentityPaths.SafeSegment(config.keyferCharacter),"diary.json");
        try
        {
            if(!File.Exists(path))return;
            if(new FileInfo(path).Length>2097152)throw new InvalidDataException();
            var book=JsonSerializer.Deserialize<Book>(File.ReadAllText(path))!;
            facts.AddRange(book.Facts.TakeLast(1024));
            watches.AddRange(book.Watches.TakeLast(128));
        }
        catch{unreadable=true;}
    }
    public void Save(DateTime now,bool force=false)
    {
        if(!dirty||unreadable||!force&&now<next)return;
        next=now.AddSeconds(30);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path+".tmp",JsonSerializer.Serialize(new Book(facts.ToArray(),watches.ToArray())));
            File.Move(path+".tmp",path,true);dirty=false;
        }
        catch{unreadable=true;}
    }
    public void ObserveNotice(string raw,DateTime at)
    {
        if(raw.Length>220||GameChat.Parse(raw)!=null||raw.Contains('"')||raw.Contains('/'))return;
        const string name=@"[\p{L}][\p{L}\d '\-]{0,55}";
        if(Regex.IsMatch(raw,$@"^{name} (?:has been (?:slain|killed) by|died to) {name}[.!]$"))
            Record(at,"observed death line",raw);
        else if(Regex.IsMatch(raw,$@"^{name} (?:has reached|has achieved) level \d{{1,5}}[.!]$"))
            Record(at,"observed level line",raw);
    }
    public void Record(DateTime at,string kind,string detail)
    {
        if(unreadable||!CarriedInventoryLedger.Text(detail,400))return;
        if(facts.LastOrDefault()==new Fact(at,kind,detail))return;
        facts.Add(new(at,kind,detail));
        facts.RemoveAll(f=>at-f.At>TimeSpan.FromDays(90));
        while(facts.Count>1024)facts.RemoveAt(0);
        dirty=true;
    }
    public string? WatchRequest(ChatObservation c,DateTime now)
    {
        if(c.Channel is not ("Tell" or "Allegiance")||c.Channel!="Tell"&&!GameChat.IsAddressed(c.Message))return null;
        var m=Regex.Match(c.Message,@"^(?:(?:hey )?keyfer[ ,]+)?(?:please )?(?:(?:watch for|keep an eye out for|if you (?:find|pull)) (?:an? )?([\p{L}\d '’-]{2,85}?)(?:,? let me know)?|forget my watch)[.!?]*$",RegexOptions.IgnoreCase);
        if(!m.Success)return null;
        if(unreadable)return "I can't save a watch right now.";
        string words=m.Groups[1].Value.Trim();
        if(words.Length>0&&PackSearch.Terms(words).Length==0)return "which item?";
        watches.RemoveAll(x=>x.Player.Equals(c.Speaker,StringComparison.OrdinalIgnoreCase)&&x.Scope==c.Channel||now-x.At>TimeSpan.FromDays(90));
        if(watches.Count>=128)return "My watch list is full.";
        if(words.Length>0)watches.Add(new(c.Speaker,c.Channel,words,now));
        dirty=true;Save(now,true);
        return unreadable?"I couldn't save that.":words.Length==0?"cleared your watch.":"I'll check for that next time we talk here.";
    }
    public string Recall(ChatObservation c,CarriedInventoryLedger inventory,DateTime now)
    {
        if(unreadable)return "";
        var note=new List<string>();
        var watch=watches.LastOrDefault(x=>x.Scope==c.Channel&&x.Player.Equals(c.Speaker,StringComparison.OrdinalIgnoreCase)&&now-x.At<=TimeSpan.FromDays(90));
        if(watch!=null)
        {
            var found=inventory.Find(watch.Words,now);
            note.Add("This speaker's watch: "+watch.Words+". "+(found==null?"Scan unavailable.":found.Length==0?"No indexed match; appraisal can be incomplete.":"Possible current matches: "+string.Join(", ",found.Take(3).Select(x=>x.Name)))+" No transfer authorized.");
        }
        if(Regex.IsMatch(c.Message,@"\b(?:miss|missed|news|today|yesterday|week|recently|last|events?|champion|kills|died|deaths?|killed|level|chests?|pulled|pulls|finds|diary|happened)\b",RegexOptions.IgnoreCase))
        {
            var terms=PackSearch.Terms(c.Message);
            var rows=facts.Where(f=>f.At<=now&&now-f.At<=TimeSpan.FromDays(90)).ToArray();
            var matched=rows.Where(f=>terms.Any(t=>f.Detail.Contains(t,StringComparison.OrdinalIgnoreCase))).ToArray();
            foreach(var day in rows.GroupBy(f=>f.At.Date).TakeLast(7))
                note.Add($"{day.Key:yyyy-MM-dd} UTC observed {day.Count(x=>x.Kind=="keep")} keeps, {day.Count(x=>x.Kind=="finish")} event finishes, {day.Count(x=>x.Kind=="chest cycle")} chest cycles (not key counts).");
            foreach(var f in rows.TakeLast(5).Union(matched.TakeLast(6)).OrderBy(x=>x.At))
                note.Add($"{f.At:u} {f.Kind} {f.Detail}");
        }
        return new string(string.Join(" | ",note).Take(3800).ToArray());
    }
}

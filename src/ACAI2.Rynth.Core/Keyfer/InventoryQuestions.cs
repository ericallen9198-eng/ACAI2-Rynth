using System.Text.RegularExpressions;
namespace ACAI2.Rynth.Core.Keyfer;

// Keep conversational descriptions separate from the exact-name delivery catalog.
public sealed partial class InventoryQuestions
{
    private sealed record Search(DateTime At,string Query,CarriedItem[] Items,string? Spell=null);
    private readonly Dictionary<string,Search> searches=new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string,(string Name,DateTime At)> topics=new(StringComparer.OrdinalIgnoreCase);
    private static string Key(string channel,string speaker)=>channel=="Allegiance"?channel:channel+"\n"+speaker;
    public string? Topic(string channel,string speaker,DateTime now)=>
        topics.TryGetValue(Key(channel,speaker),out var t)&&now>=t.At&&now-t.At<TimeSpan.FromMinutes(5)?t.Name:null;

    private static bool Same(CarriedItem a,CarriedItem b)=>
        a.Id==b.Id&&a.Template==b.Template&&a.Created==b.Created&&a.Name==b.Name;

    // Only bind a description actually spoken, and only to objects in the relevant search.
    public void Spoken(CarriedInventoryLedger inventory,string channel,string speaker,string text,DateTime now)
    {
        if(groups.ContainsKey(Owner(channel,speaker)))return;
        string key=Key(channel,speaker);
        if(searches.TryGetValue(key,out var search)&&now>=search.At&&now-search.At<TimeSpan.FromMinutes(5))
        {
            var spells=search.Items.SelectMany(i=>i.CachedSpells).Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(spell=>text.Contains(spell,StringComparison.OrdinalIgnoreCase)).ToArray();
            if(spells.Length==1)
            {
                var matches=search.Items.Where(i=>i.CachedSpells.Contains(spells[0],StringComparer.OrdinalIgnoreCase)).ToArray();
                searches[key]=search with{Items=matches,Spell=spells[0]};
                topics.Remove(key);
                if(matches.Length==1)topics[key]=(matches[0].Name,now);
                return;
            }
        }
        if(inventory.NamedItem(text,now)!=null)For(inventory,channel,speaker,text,now);
    }

    private static bool Inspect(string text)=>Regex.IsMatch(text,
        @"(?i)\b(?:it|its|that|this|one)\b")&&Regex.IsMatch(text,
        @"(?i)\b(?:check|inspect|show|look|examine|details?|stats?|spells?|damage|cantrips?|appraise|read)\b");

    public string? Inspection(CarriedInventoryLedger inventory,string channel,string speaker,string question,DateTime now)
    {
        if(SpellInspection(inventory,channel,speaker,question,now) is string result)return result;
        var stock=Regex.Match(question,@"(?i)^(?:(?:hey )?keyfer[ ,]+)?(?:do you have|have you got|you got|got|are you carrying) (?:any |an? )?((?:(?:acid|fire|cold|frost|lightning|slash|slashing|pierce|bludgeon) )?(?:bows?|wands?|swords?|axes?|helms?|tetsubos?))[?.! ]*$");
        if(stock.Success)
        {
            string description=stock.Groups[1].Value;
            var held=inventory.Find(description,now);
            if(held==null)return "My pack scan hasn't refreshed yet. Try me again in a few seconds.";
            For(inventory,channel,speaker,description,now);
            if(held.Length==0)return $"I can't match {description} from the item details I can see.";
            if(held.Length==1)return Describe(held[0],null,question);
            var unique=held.SelectMany(x=>x.CachedSpells.Distinct(StringComparer.OrdinalIgnoreCase))
                .Where(s=>s.StartsWith("Legendary ",StringComparison.OrdinalIgnoreCase))
                .GroupBy(x=>x,StringComparer.OrdinalIgnoreCase).FirstOrDefault(g=>g.Count()==1)?.Key;
            return unique==null?$"I've got {held.Length} matches. Looking for a particular spell?":
                $"I've got {held.Length} matches. One has {unique}.";
        }
        bool explicitItem=Regex.IsMatch(question,@"(?i)\b(?:axes?|swords?|wands?|bows?|helms?|keys?|armor|shirts?|pants|tetsubo|yari)\b");
        if(!Regex.IsMatch(question,@"(?i)\b(?:check|inspect|show|look|examine|details?|stats?|spells?|cantrips?|appraise|read|damage)\b"))return null;
        if(explicitItem)
        {
            // Strip the requested fields from the search, retaining item and spell qualifiers.
            string query=Regex.Replace(question,@"(?i)\b(?:check|inspect|show|look|examine|details?|stats?|spells?|cantrips?|appraise|read|damage|at|out|list|all|does|much|base|has|roll|rolled|hit|hard)\b"," ");
            var candidates=inventory.Find(query,now);
            if(candidates==null)return "My pack scan hasn't refreshed yet. Try me again in a few seconds.";
            if(Regex.IsMatch(question,@"(?i)\b(?:major|epic|legendary) \w+"))
                candidates=candidates.Where(x=>x.CachedSpells.Any(sp=>question.Contains(sp,StringComparison.OrdinalIgnoreCase))).ToArray();
            if(candidates.Length==0)
            {
                string kind=Regex.Match(question,@"(?i)\b(?:axes?|swords?|wands?|bows?|helms?|keys?|armor|shirts?|pants|tetsubo|yari)\b").Value;
                var partial=inventory.Find(kind,now)??[];
                if(partial.Length==0)return "I can't match that description in the item data I can see.";
                var alternate=partial.Where(x=>x.CachedSpells.Any(sp=>question.Contains(sp,StringComparison.OrdinalIgnoreCase))).ToArray();
                if(alternate.Length==1)return "Closest match, some details unverified: "+Describe(alternate[0],null,question,145);
                return $"I see {partial.Length} possible matches by item type, but can't verify all those details. What's its exact name?";
            }
            For(inventory,channel,speaker,query,now);
            if(candidates.Length>1)return $"I've got {candidates.Length} matches. Which name or spell should I check?";
            return Describe(candidates[0],null,question);
        }
        if(!Inspect(question)||!searches.TryGetValue(Key(channel,speaker),out var search)||
            now<search.At||now-search.At>=TimeSpan.FromMinutes(5))return null;
        var current=inventory.Find(search.Query,now);
        if(current==null)return "My pack scan hasn't refreshed yet. Try me again in a few seconds.";
        var matches=current.Where(x=>search.Items.Any(old=>Same(x,old))&&
            (search.Spell==null||x.CachedSpells.Contains(search.Spell,StringComparer.OrdinalIgnoreCase))).ToArray();
        if(matches.Length==0)return "I can't verify that same item in my packs right now.";
        if(matches.Length>1)return $"I've got {matches.Length} matches. Which name or spell should I check?";
        return Describe(matches[0],search.Spell,question);
    }

    private static string Describe(CarriedItem item,string? focus,string question,int limit=190)
    {
        string details=string.IsNullOrWhiteSpace(item.Details)?"":", "+item.Details;
        if(question.Contains("damage",StringComparison.OrdinalIgnoreCase)&&!item.Details.Contains("Damage ",StringComparison.OrdinalIgnoreCase))
            details+=", damage unknown";
        var ordered=item.CachedSpells.OrderByDescending(x=>x==focus||question.Contains(x,StringComparison.OrdinalIgnoreCase)).ToArray();
        string answer=item.Name+details+". ";
        if(ordered.Length==0)answer+="I can't see its spells yet";
        for(int i=0;i<ordered.Length;i++)
        {
            string next=(i>0?", ":"")+ordered[i];
            if(answer.Length+next.Length>limit-14){answer+=$" (+{ordered.Length-i} more)";break;}
            answer+=next;
        }
        return answer.Length<=limit?answer:answer[..(limit-3)]+"...";
    }

    public CarriedSnapshot? For(CarriedInventoryLedger inventory,string channel,string speaker,string question,DateTime now)
    {
        foreach(var k in topics.Where(x=>now<x.Value.At||now-x.Value.At>=TimeSpan.FromMinutes(5)).Select(x=>x.Key).ToArray())topics.Remove(k);
        foreach(var k in searches.Where(x=>now<x.Value.At||now-x.Value.At>=TimeSpan.FromMinutes(5)).Select(x=>x.Key).ToArray())searches.Remove(k);
        string key=Key(channel,speaker);
        string? name=inventory.NamedItem(question,now);
        bool follow=Inspect(question)||Regex.IsMatch(question,@"(?i)\b(?:it|its|that|this|one)\b")&&
            Regex.IsMatch(question,@"(?i)\b(?:acid|slash|cold|fire|pierce|element|on|has|have|from|got|find|found|carrying|packs?)\b");
        bool category=Regex.IsMatch(question,@"(?i)\b(?:axes?|swords?|wands?|bows?|helms?|keys?|armor|shirts?|pants|tetsubo|yari)\b");
        if(name==null&&follow&&!category&&searches.TryGetValue(key,out var prior))
            return inventory.Snapshot(prior.Query,now,Topic(channel,speaker,now));
        if(name==null&&follow&&!category)name=Topic(channel,speaker,now);
        if(name==null&&!category&&!Regex.IsMatch(question,@"(?i)\b(?:packs?|bags?|inventory|wearing|equipped|carry|carrying|carried|weapons?|gear|items?|give|hold|got|do you have|defender|adept|spells?|loot|looted|pulled|pickups?|favou?rite)\b|\bwhere\b.*\b(?:get|got|find|found)\b"))return inventory.Summary(now);
        var view=inventory.Snapshot(question,now,name);
        if(view.Available)
        {
            searches.Remove(key);
            topics.Remove(key);
            var query=name??question;
            var items=inventory.Find(query,now);
            if(items is {Length:>0})
            {
                if(searches.Count>=64)searches.Remove(searches.MinBy(x=>x.Value.At).Key);
                searches[key]=new(now,query,items);
            }
            if(name!=null)
            {
                if(topics.Count>=64)topics.Remove(topics.MinBy(x=>x.Value.At).Key);
                topics[key]=(name,now);
            }
        }
        return view;
    }
}

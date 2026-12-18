using System.Text.RegularExpressions;

namespace ACAI2.Rynth.Core.Keyfer;

public sealed partial class InventoryQuestions
{
    // Keep an ordered set of object identities. Never use a ranked Bridge excerpt for counts.
    public CarriedItem? Selected(string channel,string speaker,DateTime now)=>groups.TryGetValue(Owner(channel,speaker),out var g)&&now>=g.At&&now-g.At<TimeSpan.FromMinutes(5)&&g.Items.Length==1?g.Items[0]:null;
    private sealed record Group(DateTime At,string Spell,CarriedItem[] Items,int Next=0,bool Comparison=false);
    private readonly Dictionary<string,Group> groups=new(StringComparer.OrdinalIgnoreCase);
    private static string Owner(string channel,string speaker)=>channel+"\n"+speaker;
    private static bool HasSpell(CarriedItem item,string spell)=>
        item.CachedSpells.Any(s=>s.Trim().Equals(spell,StringComparison.OrdinalIgnoreCase));

    private static bool Kind(CarriedItem item,string kind)=>kind switch
    {
        "weapon" => (item.ItemType&(1u|256u|32768u))!=0,
        "armor" => (item.ItemType&2u)!=0,
        "clothing" => (item.ItemType&4u)!=0,
        "jewelry" => (item.ItemType&8u)!=0,
        "" => true,
        _ => PackSearch.Matches(item.Name.ToLowerInvariant(),kind)
    };

    private string? SpellInspection(CarriedInventoryLedger ledger,string channel,string speaker,string question,DateTime now)
    {
        string owner=Owner(channel,speaker);
        string q=Regex.Replace(question.ToLowerInvariant(),@"\s+"," ").Trim();
        bool Has(string pattern)=>Regex.IsMatch(q,@"\b(?:"+pattern+@")\b");
        if(q.Length>500||Has("give|deliver|reserve|hold|trade|sell|cast|wiki|stack with|how does|what does .* do"))return null;
        groups.TryGetValue(owner,out var previous);
        if(previous!=null&&(now<previous.At||now-previous.At>=TimeSpan.FromMinutes(5)))
        {
            groups.Remove(owner);
            previous=null;
        }
        bool plural=Has("these|those|them|their|they|ones|of the seven|of the two|the rest");
        bool next=Has("next page|more names|the rest")||Regex.IsMatch(q,@"^(?:keyfer[, ]+)?(?:next|more|continue)[.!?]*$");
        bool compare=Has("compare|comparison|highest damage|most damage");
        string kind=Regex.Match(q,@"\b(weapon|armor|clothing|jewelry|bow|crossbow|axe|wand|helm|sword|mace|dagger|shirt|pants|tetsubo|yari)s?\b").Groups[1].Value;
        var ordinal=Regex.Match(q,@"\b(first|second|third|fourth|fifth|sixth|seventh|eighth|ninth|tenth|last)\b|(?:#|number |item )(\d{1,4})\b");
        bool listing=Has("list|names?|which|show|what are|inspect|check|read|identify|look at|details|spells|stats|damage|cantrips|other|how many");
        var tier=Regex.Match(q,@"\b(major|epic|legendary) ([a-z][a-z' -]*)");
        bool fresh=tier.Success&&!Has("legendary keys?|legendary chests?")&&
            (Has("got|have|carrying|inventory|packs?|find|anything|look for|wearing")||listing||q.StartsWith(tier.Value));
        bool follow=previous!=null&&(next||compare||ordinal.Success||Inspect(q)||
            (plural&&(listing||Has("any|all|actually|about")) )||
            (kind!=""&&(Has("just|only|which|what about|the|any")||q.TrimEnd('?','.')==kind+"s"))||
            Regex.IsMatch(q,@"^(?:keyfer[, ]+)?(?:names|list|which ones|show me|what are they)[?.!]*$"));
        if(!fresh&&previous!=null&&listing&&kind!=""&&!Has("got|do you have|are you carrying"))follow=true;
        if(!fresh&&!plural&&Has("do you have|have you got|got any|are you carrying"))follow=false;
        if(!fresh&&!follow)
        {
            if(previous!=null&&Has("do you have|have you got|are you carrying|got any|got"))groups.Remove(owner);
            if(plural&&listing&&Has("weapons|items|armor|bows|spells")&&Has("those|these")&&!Has("have|got"))
                return "Which spell or item should I look for again?";
            return null;
        }
        var all=ledger.FreshItems(now);
        if(all==null)return "Give me a few seconds to check my packs again.";
        string spell=previous?.Spell??"";
        if(fresh)
        {
            string tail=Regex.Split(tier.Value,@"\b(?:on|in|with|and|or|for|from|that|please|keyfer|you|weapons?|items?|bows?|armor|pieces?|gear)\b")[0].Trim();
            // A skill name can itself contain "armor" or "weapon".
            var known=all.SelectMany(i=>i.CachedSpells).Select(s=>s.Trim())
                .Where(s=>s.Length>0&&tier.Value.StartsWith(s,StringComparison.OrdinalIgnoreCase)&&
                    (s.Length==tier.Value.Length||tier.Value[s.Length]==' '))
                .OrderByDescending(s=>s.Length).FirstOrDefault();
            if(known!=null&&known.Length>tail.Length)tail=known;
            if(kind!=""&&tail.Contains(kind,StringComparison.OrdinalIgnoreCase)&&
                !q[..tier.Index].Contains(kind,StringComparison.OrdinalIgnoreCase))kind="";
            if(tail.Length>75)return "Which exact spell should I check?";
            if(tail.Split(' ').Length<2)return null;
            if(Regex.Matches(q,@"\b(?:major|epic|legendary)\b").Count>1)
                return "Which spell should I check first?";
            spell=all.SelectMany(x=>x.CachedSpells).FirstOrDefault(s=>s.Trim().Equals(tail,StringComparison.OrdinalIgnoreCase))?.Trim()
                ?? System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(tail);
            if(previous==null||!previous.Spell.Equals(spell,StringComparison.OrdinalIgnoreCase)||!plural)follow=false;
        }
        if(!follow)previous=null;
        var eligible=all.Where(i=>Kind(i,kind));
        string? named=ledger.NamedItem(question,now);
        if(named!=null&&(!fresh||!spell.Contains(named,StringComparison.OrdinalIgnoreCase)))
            eligible=eligible.Where(i=>i.Name.Equals(named,StringComparison.OrdinalIgnoreCase));
        var element=Regex.Match(q,@"\b(acid|fire|cold|frost|lightning|slash|slashing|pierce|bludgeon) (?:bows?|wands?|weapons?|swords?|axes?)\b");
        if(element.Success)
        {
            var term=PackSearch.Terms(element.Groups[1].Value)[0];
            eligible=eligible.Where(i=>PackSearch.Matches(PackSearch.Index(i),term));
        }
        var byId=eligible.Where(i=>HasSpell(i,spell)).ToDictionary(i=>i.Id);
        var items=previous==null?byId.Values.OrderBy(i=>i.Name,StringComparer.OrdinalIgnoreCase).ThenBy(i=>i.Id).ToArray():
            previous.Items.Where(i=>byId.TryGetValue(i.Id,out var live)&&Same(i,live)).Select(i=>byId[i.Id]).ToArray();
        int start=next&&previous!=null?previous.Next:0;
        if(previous!=null&&ordinal.Success&&!next)
        {
            string[] words=["first","second","third","fourth","fifth","sixth","seventh","eighth","ninth","tenth"];
            int index=ordinal.Value=="last"?previous.Items.Length-1:ordinal.Groups[2].Success?
                int.Parse(ordinal.Groups[2].Value)-1:Array.IndexOf(words,ordinal.Value);
            if(index<0||index>=previous.Items.Length)return "Which number from that list should I check?";
            items=items.Where(i=>Same(i,previous.Items[index])).ToArray();
            if(items.Length==0)return "I can't verify that same piece in my packs anymore.";
        }
        if(previous!=null&&start>0&&!previous.Items.Select(i=>i.Id).SequenceEqual(items.Select(i=>i.Id)))start=0;
        string scope=kind==""?"":kind=="weapon"?" on weapons":" in that category";
        if(items.Length==0)
        {
            if(previous==null)
            {
                if(groups.Count<64||groups.ContainsKey(owner))groups[owner]=new(now,spell,[]);
                topics.Remove(Key(channel,speaker));
                searches.Remove(Key(channel,speaker));
            }
            bool incomplete=eligible.Any(i=>!i.SpellDetails.StartsWith("Complete spell list",StringComparison.Ordinal));
            return $"I can't confirm {spell}{scope}"+(previous!=null?" among those pieces.":".")+
                (incomplete?" I can't see every spell yet.":"");
        }
        if(start>=items.Length)return "That's the end of the list.";
        if(groups.Count>=64&&!groups.ContainsKey(owner))groups.Remove(groups.MinBy(x=>x.Value.At).Key);
        groups[owner]=new(now,spell,items);
        string key=Key(channel,speaker);
        topics.Remove(key);
        searches.Remove(key);
        if(items.Length==1)
        {
            topics[key]=(items[0].Name,now);
            return Describe(items[0],spell,question);
        }
        if(compare)
        {
            static int Damage(CarriedItem i)=>int.TryParse(Regex.Match(i.Details,@"(?i)\bDamage (\d+)").Groups[1].Value,out int d)?d:-1;
            items=items.OrderByDescending(Damage).ToArray();
        }
        if(next&&previous!=null)compare=previous.Comparison;
        string line=compare?$"{spell} comparison: ":$"I can confirm {spell} on {items.Length} pieces. ";
        int p=start;
        for(;p<items.Length;p++)
        {
            var i=items[p];
            string info=compare?" ("+(i.Details==""?"stats unknown":i.Details)+")":"";
            string part=(p==start?"":", ")+$"{p+1}) {i.Name}"+info;
            if(line.Length+part.Length>166)
            {
                if(p==start){line+=part[..Math.Min(part.Length,160-line.Length)]+"...";p++;}
                break;
            }
            line+=part;
        }
        groups[owner]=new(now,spell,items,p,compare);
        return line+(p<items.Length?". Say 'next' for more.":".");
    }
}

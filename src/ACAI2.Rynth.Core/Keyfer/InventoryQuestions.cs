using System.Text.RegularExpressions;
namespace ACAI2.Rynth.Core.Keyfer;

// Private and public topics are isolated by authenticated channel + speaker.
public sealed class InventoryQuestions
{
    private readonly Dictionary<string,(string Name,DateTime At)> topics=new(StringComparer.OrdinalIgnoreCase);
    public CarriedSnapshot? For(CarriedInventoryLedger inventory,string channel,string speaker,string question,DateTime now)
    {
        foreach(var key in topics.Where(x=>now<x.Value.At||now-x.Value.At>TimeSpan.FromMinutes(5)).Select(x=>x.Key).ToArray())topics.Remove(key);
        string keyName=channel+"\n"+speaker;
        string? name=inventory.NamedItem(question,now);
        bool follow=Regex.IsMatch(question,@"\b(?:it|its|that|this|one)\b",RegexOptions.IgnoreCase)&&
            Regex.IsMatch(question,@"\b(?:spells?|stats?|on|has|have|from|got|find|found|carrying|packs?)\b",RegexOptions.IgnoreCase);
        if(name==null&&follow&&topics.TryGetValue(keyName,out var topic))name=topic.Name;
        if(name==null&&!Regex.IsMatch(question,@"\b(?:packs?|bags?|inventory|wearing|equipped|carry|carrying|carried|weapons?|gear|items?|axe|sword|wand|bow|tetsubo|yari|spells?|loot|looted|pulled|pickups?|favou?rite)\b|\bwhere\b.*\b(?:get|got|find|found)\b",RegexOptions.IgnoreCase))return null;
        var view=inventory.Snapshot(question,now,name);
        if(view.Available&&name!=null){if(topics.Count>=64&&!topics.ContainsKey(keyName))topics.Remove(topics.MinBy(x=>x.Value.At).Key);topics[keyName]=(name,now);}
        return view;
    }
}

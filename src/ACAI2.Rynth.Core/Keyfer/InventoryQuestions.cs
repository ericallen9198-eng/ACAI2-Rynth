using System.Text.RegularExpressions;
namespace ACAI2.Rynth.Core.Keyfer;

// Guild topics may span speakers. Tells stay isolated.
public sealed class InventoryQuestions
{
    private readonly Dictionary<string,(string Name,DateTime At)> topics=new(StringComparer.OrdinalIgnoreCase);
    public string? Topic(string channel,string speaker,DateTime now)=>
        topics.TryGetValue(channel=="Allegiance"?channel:channel+"\n"+speaker,out var t)&&now>=t.At&&now-t.At<TimeSpan.FromMinutes(5)?t.Name:null;
    public CarriedSnapshot? For(CarriedInventoryLedger inventory,string channel,string speaker,string question,DateTime now)
    {
        foreach(var key in topics.Where(x=>now<x.Value.At||now-x.Value.At>TimeSpan.FromMinutes(5)).Select(x=>x.Key).ToArray())topics.Remove(key);
        string keyName=channel=="Allegiance"?channel:channel+"\n"+speaker;
        string? name=inventory.NamedItem(question,now);
        bool follow=Regex.IsMatch(question,@"\b(?:it|its|that|this|one)\b",RegexOptions.IgnoreCase)&&
            Regex.IsMatch(question,@"\b(?:spells?|stats?|damage|acid|slash|cold|fire|pierce|element|on|has|have|from|got|find|found|carrying|packs?)\b",RegexOptions.IgnoreCase);
        if(name==null&&follow&&topics.TryGetValue(keyName,out var topic))name=topic.Name;
        if(name==null&&!Regex.IsMatch(question,@"\b(?:packs?|bags?|inventory|wearing|equipped|carry|carrying|carried|weapons?|gear|items?|axes?|swords?|wands?|bows?|helms?|keys?|give|hold|got|do you have|armor|shirts?|pants|defender|adept|tetsubo|yari|spells?|loot|looted|pulled|pickups?|favou?rite)\b|\bwhere\b.*\b(?:get|got|find|found)\b",RegexOptions.IgnoreCase))return inventory.Summary(now);
        var view=inventory.Snapshot(question,now,name);
        if(view.Available&&name!=null){if(topics.Count>=64&&!topics.ContainsKey(keyName))topics.Remove(topics.MinBy(x=>x.Value.At).Key);topics[keyName]=(name,now);}
        return view;
    }
}

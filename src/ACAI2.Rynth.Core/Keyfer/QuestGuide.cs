using System.Text.RegularExpressions;

namespace ACAI2.Rynth.Core.Keyfer;

public sealed class QuestGuide
{
    private sealed record Entry(string[] Names,string Answer,List<Entry> Details);
    private readonly List<Entry> rows;
    private readonly Dictionary<string,(Entry Row,DateTime Until)> topics=new(StringComparer.OrdinalIgnoreCase);
    public IEnumerable<string> Titles=>rows.Select(r=>r.Names[0]);
    public bool InvalidOverride {get;}
    public QuestGuide(string root)
    {
        using var stream=typeof(QuestGuide).Assembly.GetManifestResourceStream("KeyferQuests.txt")!;
        using var reader=new StreamReader(stream);
        rows=Read(reader.ReadToEnd());
        try
        {
            var path=Path.Combine(root,"KeyferQuests.txt");
            if(File.Exists(path))
            {
                if(new FileInfo(path).Length>131072)throw new InvalidDataException();
                var custom=Read(File.ReadAllText(path));
                if(custom.Count<rows.Count)throw new InvalidDataException();
                rows=custom;
            }
        }catch{InvalidOverride=true;}
    }
    static List<Entry> Read(string text)
    {
        var list=new List<Entry>();
        foreach(string line in text.Split('\n').Select(x=>x.Trim()).Where(x=>x.Length>0&&!x.StartsWith('#')))
        {
            var pair=line.Split('|');
            if(pair.Length!=2||pair[1].Length is 0 or >190||pair[1].StartsWith('/')||pair[1].Any(char.IsControl))throw new InvalidDataException();
            var names=pair[0].TrimStart('+').Split(',').Select(Clean).ToArray();
            if(names.Any(x=>x.Length<2))throw new InvalidDataException();
            (line.StartsWith('+')?list.Last().Details:list).Add(new(names,pair[1],[]));
        }
        return list;
    }
    static string Clean(string s)=>Regex.Replace(s.ToLowerInvariant().Replace("'","").Replace("’",""),"[^a-z0-9]+"," ").Trim();
    static Entry? Pick(IEnumerable<Entry> entries,string query)=>entries.SelectMany(x=>x.Names.Select(n=>(Row:x,Name:n)))
        .Where(x=>query.Contains(" "+x.Name+" ")).OrderByDescending(x=>x.Name.Length).Select(x=>x.Row).FirstOrDefault();
    public string? Answer(string channel,string speaker,string message,DateTime now,bool ambient=false)
    {
        if(message.Length>240||message.Contains('/')||message.Contains('"'))return null;
        string q=" "+Clean(message)+" ";
        if(Regex.IsMatch(q,@" (give|hold|reserve|deliver|appraise|inventory|packs|loot|damage|timer|rewards?|xp|wield|keys? for|how much|how often) "))return null;
        q=Regex.Replace(q,@" (?:room|lever) (one|two|three|four|five|six) ",m=>" room "+(1+Array.IndexOf("one two three four five six".Split(),m.Groups[1].Value))+" ");
        q=Regex.Replace(q,@" (?:lever|rm) ([1-6]) "," room $1 ");
        q=Regex.Replace(q,@" ([1-6])(?:st|nd|rd|th) room "," room $1 ");
        bool location=Regex.IsMatch(q,@" (coords?|cords?|coordinates?|loc|location|where|wheres|portal|entrance|hole|cave|ramp|levers?|sequence|order|room|start|npc|turn in|shortcut|how do i get|how many crystals|which lever|translator|flag|climb|directions) ");
        if(ambient&&!location)return null;
        var row=Pick(rows,q);
        string key=channel+"\n"+speaker;
        bool follow=row==null;
        if(row==null)
        {
            if(!topics.TryGetValue(key,out var prior)||prior.Until<=now)return null;
            row=prior.Row;
        }
        var detail=Pick(row.Details,q);
        if(!location&&detail==null&&(!row.Names.Contains(q.Replace(" keyfer "," ").Trim())||follow))return null;
        if(follow&&detail==null&&!Regex.IsMatch(q,@"^(?: keyfer)? (?:and |what about |where is |wheres )?(?:the )?(?:entrance|portal|npc|start|turn in|coords|location|shortcut|cave|hole) $"))return null;
        if(follow&&detail!=null&&!location&&!message.Contains('?')&&!row.Details.Any(d=>d.Names.Contains(q.Trim())))return null;
        if(topics.Count>=128&&!topics.ContainsKey(key))topics.Remove(topics.MinBy(x=>x.Value.Until).Key);
        topics[key]=(row,now.AddMinutes(5));
        return detail?.Answer??row.Answer;
    }
}

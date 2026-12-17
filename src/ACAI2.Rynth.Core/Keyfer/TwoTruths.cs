using ACAI2.Protocol;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ACAI2.Rynth.Core.Keyfer;

// Owned by the game pump. No tell, model transcript, inventory, prize or handoff input.
public sealed class TwoTruths
{
    public sealed record Card(string Key,string Who,string Truth,string Lie,DateTime At);
    public sealed record Score(string Player,int Wins,int Played);
    public sealed record Book(List<Card> Cards,List<string> Used,List<string> Out,List<Score> Scores);
    public sealed record Line(string Text,string? Gesture=null,bool Opening=false);
    private readonly string path;
    private readonly Random rng;
    private Book book=new([],[],[],[]);
    private readonly Dictionary<string,int> votes=new(StringComparer.OrdinalIgnoreCase);
    private Card[] round=[];
    private int lie;
    private DateTime end,nextStart,nextInvite,invited,lastChat,nextInfo;
    private readonly Dictionary<string,DateTime> voices=new(StringComparer.OrdinalIgnoreCase);
    private bool failed;
    public bool Active=>round.Length==3;
    public string Status=>failed?"game data unavailable":Active?"voting":$"{book.Cards.Count} observations";
    public TwoTruths(KeyferSettings config,Random? random=null)
    {
        rng=random??Random.Shared;
        path=Path.Combine(config.DataRoot,"KeyferGames",IdentityPaths.SafeSegment(config.keyferServer),IdentityPaths.SafeSegment(config.keyferCharacter),"truths.json");
        try
        {
            if(File.Exists(path))
            {
                if(new FileInfo(path).Length>1048576)throw new InvalidDataException();
                book=JsonSerializer.Deserialize<Book>(File.ReadAllText(path))??throw new InvalidDataException();
                if(book is not {Cards.Count:<=256,Used.Count:<=24,Out:not null,Scores.Count:<=2048})throw new InvalidDataException();
            }
        }
        catch{failed=true;}
    }
    private void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path+".tmp",JsonSerializer.Serialize(book));
            File.Move(path+".tmp",path,true);
        }
        catch{failed=true;}
    }
    private static bool Safe(string name)=>Regex.IsMatch(name,@"^[\p{L}][\p{L}\d '-]{0,30}$")&&!ConversationSafety.BaitName(name);
    private bool Opted(string name)=>book.Out.Contains(name,StringComparer.OrdinalIgnoreCase);
    private void Record(string key,string name,string truth,string lieText,DateTime now,bool flush=true)
    {
        if(failed||!Safe(name)||Opted(name)||truth==lieText||Math.Max(truth.Length,lieText.Length)>53)return;
        book.Cards.RemoveAll(x=>x.Key==key||now-x.At>TimeSpan.FromDays(30));
        book.Cards.Add(new(key,name,truth,lieText,now));
        if(book.Cards.Count>256)book.Cards.RemoveAt(0);
        if(flush)Save();
    }
    public void Event(DreamWeaveEvent e)
    {
        if(e.Phase!="Completed"||!Safe(e.Place))return;
        string site=e.Place;
        if(e.MostKillCount>0&&e.MostKillCount<100000)
            Record("kills:"+site,e.MostKills,$"Last {site} leader: {e.MostKills}, {e.MostKillCount} kills",
                $"Last {site} leader: {e.MostKills}, {e.MostKillCount+3} kills",e.ObservedUtc);
        if(e.Defenders>0)
            Record("def:"+site,"Keyfer",$"Last {site}: {e.Defenders} defenders",$"Last {site}: {e.Defenders+2} defenders",e.ObservedUtc);
    }
    private void Observe(string name,string text,DateTime now)
    {
        var ding=Regex.Match(text,@"(?i)^(?:ding!?|just hit level|i hit level)\s+([1-9]\d{0,3})[!. ]*$");
        if(ding.Success)
        {
            int n=int.Parse(ding.Groups[1].Value);
            Record("ding:"+name,name,$"{name}'s last ding here: {n}",$"{name}'s last ding here: {(n>10?n-3:n+2)}",now);
        }
        var found=Regex.Match(text,@"(?i)^i (?:just )?(?:pulled|found|got) (?:an? )?(acid|fire|frost|cold|lightning|slash|pierce) (bow|wand|sword|axe)[.!]*$");
        if(found.Success)
        {
            string element=found.Groups[1].Value.ToLowerInvariant(),item=found.Groups[2].Value.ToLowerInvariant();
            Record("loot:"+name,name,$"{name} last reported: {element} {item}",$"{name} last reported: {(element=="acid"?"fire":"acid")} {item}",now);
        }
        var reaction=Regex.Match(text,@"(?i)^(lol|lmao|rofl|haha|hehe|oof|doh|rip)[!.]*$");
        if(reaction.Success)
        {
            string word=reaction.Groups[1].Value.ToLowerInvariant();
            Record("quip:"+name,name,$"{name}'s last one-word reaction: {word}",
                $"{name}'s last one-word reaction: {(word=="oof"?"lol":"oof")}",now);
        }
        var deaths=Regex.Match(text,@"(?i)^i (?:just )?died (?:to|from) (?:an? )?(drudge|tusker|olthoi|rabbit|shreth|mite|golem|virindi|mosswart|lugian)[.!]*$");
        if(deaths.Success)
        {
            string mob=deaths.Groups[1].Value.ToLowerInvariant();
            Record("death:"+name,name,$"{name} last blamed a {mob}",$"{name} last blamed a {(mob=="rabbit"?"drudge":"rabbit")}",now);
        }
    }
    // Authored pairs. Each false version contradicts the same fact.
    private static readonly (string True,string False)[] Trivia=[
        ("A pyreal is currency","A pyreal is a spell school"),
        ("Slash is physical damage","Slash is elemental damage"),
        ("Acid is elemental damage","Acid is physical damage"),
        ("Coordination is an attribute","Coordination is a vital"),
        ("Stamina is a vital","Stamina is an attribute"),
        ("An MMD is worth 250k pyreals","An MMD is worth 100k pyreals"),
        ("The Sho are a heritage group","The Sho are a spell school"),
        ("A lifestone binds your recall","A lifestone repairs your armor"),
        ("War Magic is a magic skill","War Magic is a crafting skill"),
        ("Steel is a metal","Steel is a gemstone"),
        ("Tinkering uses salvage","Tinkering consumes allegiance XP"),
        ("A bow uses arrows","A bow uses quarrels"),
        ("A crossbow fires quarrels","A crossbow fires arrows"),
        ("Focus is an attribute","Focus is a vital"),
        ("A full salvage bag holds 100 units","A full salvage bag holds 50 units"),
        ("Mana is a vital","Mana is a heritage group"),
        ("The island is called Dereth","The island is called Yaraq"),
        ("Keyfer opens chests","Keyfer spends his days hunting"),
        ("The bank code for pyreals is p","The bank code for pyreals is k"),
        ("Dreamweave banks luminance","You can withdraw luminance as coins")
    ];
    private Line Start(DateTime now)
    {
        var personal=book.Cards.Where(x=>!book.Used.TakeLast(6).Contains(x.Key)&&!Opted(x.Who)&&x.At<=now&&now-x.At<=TimeSpan.FromDays(30)).ToList();
        var trivia=Trivia.Select((x,i)=>new Card("ac"+i,"",x.True,x.False,now)).ToList();
        var chosen=new List<Card>();
        for(int i=0;i<3;i++)
        {
            var pool=personal.Count>0&&(i==0||rng.Next(10)<7)?personal:trivia;
            var card=pool.OrderBy(x=>book.Used.LastIndexOf(x.Key)).ThenBy(_=>rng.Next()).First();
            chosen.Add(card);
            pool.RemoveAll(x=>x.Key==card.Key||card.Who!=""&&x.Who==card.Who);
            book.Used.Remove(card.Key);book.Used.Add(card.Key);
            while(book.Used.Count>24)book.Used.RemoveAt(0);
        }
        Save();
        if(failed)return new("My scorebook won't save. Let's wait.");
        round=chosen.OrderBy(_=>rng.Next()).ToArray();lie=rng.Next(3);
        votes.Clear();invited=default;end=default;
        string options=string.Join(" | ",round.Select((x,i)=>$"{(char)('A'+i)}) {(i==lie?x.Lie:x.Truth)}"));
        string[] intros=["Two truths. Pick my lie! 30s. ","Spot my lie. A/B/C, 30s. ","Mule test! One lie, 30s. "];
        return new(intros[rng.Next(intros.Length)]+options,null,true);
    }
    public static int Vote(string input)
    {
        if(input.Length>120||input.IndexOfAny(['/','"','\\','\n','\r'])>=0)return -1;
        var text=Regex.Replace(input.ToLowerInvariant(),@"[^\p{L}\p{N}']+"," ").Trim();
        if(Regex.IsMatch(text,@"\b(?:not|never|isn't|isnt|except|or|neither|unless|maybe not)\b"))return -1;
        var match=Regex.Match(text,@"^(?:(?:keyfer|lol|lmao|(?:ha){1,6}|nah|wait|actually|definitely|obviously|clearly|surely|gonna|gotta|be|it'?s|it|is|has to be|my money is on|put me down for|i bet|i reckon|i think|i say|i choose|i pick|i vote|my vote is|my guess is|going with|i'm going with|i'll take|change to|final answer|vote|pick|option|the lie is|number|for|the|to) )*(a+|b+|c+|1|2|3|one|two|three|first|second|third)(?: (?:lol|lmao|(?:ha){1,6}|obviously|you silly mule|ya goof|you liar|is cap|is fake|is bogus|has to be the lie|because reasons|fight me|right|for the win|ftw|lock it in|imho|imo|no way|for sure dude|for sure|please|final answer|is the lie|is a lie|is bs|is nonsense|all day|100|keyfer|for me|no doubt))*$");
        if(!match.Success)return -1;
        string v=match.Groups[1].Value;
        return v switch{"1" or "one" or "first"=>0,"2" or "two" or "second"=>1,"3" or "three" or "third"=>2,_=>v[0]-'a'};
    }
    public void Cancel(){round=[];votes.Clear();invited=default;}
    public void Opened(DateTime now){if(Active&&end==default)end=now.AddSeconds(30);}
    public Line? Finish(DateTime now)
    {
        if(!Active||end==default||now<end)return null;
        var winners=votes.Where(x=>x.Value==lie).Select(x=>x.Key).OrderBy(x=>x).ToArray();
        foreach(var vote in votes)
        {
            var old=book.Scores.FirstOrDefault(x=>x.Player.Equals(vote.Key,StringComparison.OrdinalIgnoreCase))??new(vote.Key,0,0);
            book.Scores.Remove(old);
            if(book.Scores.Count<2048)book.Scores.Add(old with{Wins=old.Wins+(vote.Value==lie?1:0),Played=old.Played+1});
        }
        string[] fooled=["Fooled everyone. That's going on my resume.","All wrong. I finally won something without opening a chest.","Nobody got it. Who let me keep score?"];
        string outcome=votes.Count==0?"I'll put the cards away.":winners.Length==0?fooled[rng.Next(fooled.Length)]:
            "Got it: "+string.Join(", ",winners.Take(3))+(winners.Length>3?$" +{winners.Length-3} more":"");
        foreach(var vote in votes)
        {
            string who=vote.Key;
            Record("pick:"+who,who,$"{who}'s last public vote: {(char)('A'+vote.Value)}",
                $"{who}'s last public vote: {(char)('A'+(vote.Value+1)%3)}",now,false);
        }
        string result=$"{(char)('A'+lie)} was my lie. Truth: {round[lie].Truth}. ";
        string? gesture=votes.Count==0?null:winners.Length==0?"laugh":"clap";
        Cancel();nextStart=now.AddSeconds(8);Save();
        return new(result+(failed?"Scores couldn't be saved.":outcome),gesture);
    }
    public bool Hear(ChatObservation chat,DateTime now,bool enabled,bool available,out Line? line)
    {
        line=null;
        if(chat.Channel!="Allegiance"||!Safe(chat.Speaker))return false;
        string name=chat.Speaker,text=chat.Message.Trim();
        if(text.Length>250)return false;
        bool addressed=GameChat.IsAddressed(text);
        string cmd=Regex.Replace(text,@"(?i)^(?:(?:hey|yo|hi) )?keyfer[ ,]+","").TrimEnd('!','?','.').ToLowerInvariant();
        if(addressed&&cmd is "leave me out of the questions" or "leave me out" or "game opt out" or "game opt in")
        {
            bool opt=cmd!="game opt in";
            if(!failed)
            {
                book.Out.RemoveAll(x=>x.Equals(name,StringComparison.OrdinalIgnoreCase));
                if(opt){book.Out.Add(name);book.Cards.RemoveAll(x=>x.Who.Equals(name,StringComparison.OrdinalIgnoreCase));}
                if(round.Any(x=>x.Who.Equals(name,StringComparison.OrdinalIgnoreCase)))Cancel();
                Save();
            }
            if(enabled)line=new(failed?"My game is unavailable.":opt?"I'll leave you out of questions.":"You're back in the question pool.");
            return true;
        }
        if(!enabled||failed)return false;
        bool play=addressed&&Regex.IsMatch(cmd,@"^(?:(?:let'?s |can we )?play (?:a game|two truths(?: and a lie)?)|two truths(?: and a lie)?|another round)$");
        if(play||now<invited&&cmd is ("lets play" or "let's play" or "im in" or "i'm in"))
        {
            if(available&&!Active&&now>=nextStart)line=Start(now);
            else if(!Active&&now>=nextInfo){nextInfo=now.AddSeconds(15);line=new("Give me a few seconds before the next round.");}
            return true;
        }
        if(addressed&&cmd is "what's my score" or "whats my score" or "who's winning" or "whos winning" or "game scores")
        {
            if(now<nextInfo)return true;
            nextInfo=now.AddSeconds(5);
            var ranked=book.Scores.OrderByDescending(x=>x.Wins).ThenByDescending(x=>x.Wins/(double)x.Played);
            static string Show(Score s)=>$"{s.Player} {s.Wins}/{s.Played} ({100.0*s.Wins/s.Played:0}%)";
            var scores=ranked.Where(x=>!cmd.Contains("my score")||x.Player.Equals(name,StringComparison.OrdinalIgnoreCase)).Take(3).ToArray();
            line=new(scores.Length==0?"No votes recorded yet.":"Two truths: "+string.Join(", ",scores.Select(Show)));
            return true;
        }
        if(Active)
        {
            int choice=Vote(text);
            if(choice>=0)
            {
                if(end!=default&&now<end&&(votes.Count<256||votes.ContainsKey(name)))
                {
                    votes.Remove(name);
                    votes[name]=choice;
                }
                return true;
            }
        }
        if(Active&&addressed&&Regex.IsMatch(cmd,@"\b(?:vote|pick|guess|answer|lie)\b"))return true;
        Observe(name,text,now);
        foreach(var k in voices.Where(x=>now-x.Value>TimeSpan.FromMinutes(15)).Select(x=>x.Key).ToList())voices.Remove(k);
        if(voices.Count<64)voices[name]=now;
        bool room=now-lastChat>TimeSpan.FromSeconds(45);lastChat=now;
        if(!Active&&available&&room&&voices.Count>=2&&now>=nextInvite&&Regex.IsMatch(cmd,@"^(?:i'?m bored|anyone up for a game|quiet tonight)$"))
        {
            nextInvite=now.AddHours(3);invited=now.AddSeconds(45);
            line=new("Anyone up for two truths and a lie? Say 'let's play'.","wave");return true;
        }
        return false;
    }
}

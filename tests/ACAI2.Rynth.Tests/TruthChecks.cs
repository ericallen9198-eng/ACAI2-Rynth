using ACAI2.Protocol;
using ACAI2.Rynth.Core.Keyfer;

internal static class TruthChecks
{
    public static void Run(Action<bool,string> check)
    {
        foreach(var (text,n) in new (string,int)[]{("A",0),("lol definitely B!",1),("I'll take the second",1),("actually C",2),("c is a lie",2),("a or b",-1),("not C",-1),("I vote A /quit",-1),("I saw a bow",-1),("B B C",-1),("C!!! hahaha",2),("put me down for b ya goof",1),("a nice day",-1),("Keyfer, my vote is B",1)})
            check(TwoTruths.Vote(text)==n,"vote parser: "+text);
        var motions=new HashSet<uint>();
        foreach(string tag in new[]{"laugh","cheer","shrug","sad","nod","wave","clap","sigh","think"})
            check(ConversationEmotes.TryMotion(ConversationEmotes.Command(tag),out var m)&&(m>>24)==0x13&&motions.Add(m),"distinct one-shot motion for "+tag);
        check(!ConversationEmotes.TryMotion("gesture:jump",out _)&&!ConversationEmotes.TryMotion("/e laughs.",out _),"no player motion or text emote fallback");
        string root=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString());
        try
        {
            var cfg=new KeyferSettings{DataRoot=root};
            var now=DateTime.UtcNow;
            var game=new TwoTruths(cfg,new Random(17));
            TwoTruths.Line? Hear(string who,string what,string channel="Allegiance")
            {
                game.Hear(new(){Speaker=who,Message=what,Channel=channel},now,true,true,out var line);
                return line;
            }
            Hear("Secret","ding 123","Tell");
            Hear("Samm","ding 450!");
            check(game.Status=="1 observations","capture public ding without private text");
            var q=Hear("Soot","Keyfer lets play a game")!;
            check(q.Opening&&q.Text.Contains("Samm")&&q.Text.Length<=215,"personal round fits one chat line");
            now=now.AddSeconds(35);
            check(game.Finish(now)==null,"clock waits for public dispatch");
            game.Opened(now);
            Hear("Toe","A");Hear("Toe","actually C");
            Hear("Samm","B");Hear("Soot","A");Hear("Secret","B","Tell");
            now=now.AddSeconds(29);
            check(game.Finish(now)==null,"no premature reveal");
            now=now.AddSeconds(1);
            var result=game.Finish(now)!;
            string expected=result.Text[0] switch{'A'=>"Soot",'B'=>"Samm",_=>"Toe"};
            check(result.Text.Contains("Got it: "+expected)&&!result.Text.Contains("Secret")&&game.Finish(now)==null,"one winner after changed vote; no double finish");
            game=new TwoTruths(cfg);
            check(Hear(expected,"Keyfer what's my score?")!.Text.Contains("1/1 (100%)"),"scores survive restart");
            Hear("Samm","Keyfer leave me out of the questions");
            Hear("Samm","ding 451");
            check(new TwoTruths(cfg).Status=="2 observations","opt-out forgets past cards and skips new ones");
            game.Event(new(){Phase="Completed",Place="Yaraq",MostKills="Samm",MostKillCount=30,Defenders=12,ObservedUtc=now});
            check(game.Status=="3 observations","opt-out also covers native event names");
            now=now.AddMinutes(2);
            Hear("Toe","hi");now=now.AddMinutes(1);
            check(Hear("Soot","I'm bored")?.Gesture=="wave"&&!game.Active,"quiet invitation waits for interest");
            check(Hear("Toe","let's play")?.Opening==true,"explicit invitation acceptance");
            game.Cancel();
            check(!game.Active&&game.Finish(now.AddMinutes(2))==null,"cancelled round stays silent");
        }
        finally{if(Directory.Exists(root))Directory.Delete(root,true);}
    }
}

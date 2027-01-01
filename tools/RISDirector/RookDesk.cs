using System.Text.Json;
using System.Text.RegularExpressions;

internal sealed class RookDesk(string root,string ai){
    record Job(string Name,string Alias,string Check);
    static readonly Job[] Jobs=[
        new("Nexus Crawl Solo","nexus","NXC"),
        new("Virindi Rescue Solo","virindi|rescue","VRS"),
        new("Lugian Assault Drift","lugian|presk|keeson","LugianAssaultCompleted_0913"),
        new("Bloodstone Factory Drift","bloodstone|bloodtone","BloodstoneFactoryCompleted_0211"),
        new("RB Initiate Dailies","radiant blood|rb|society","per-task flags inside batch")
    ];
    record Plan(string Who,string[] Queue,bool World,bool Avatar,string Hunt,int Version=0);
    Plan? draft;
    string FileFor(string who)=>Path.Combine(root,"draft-"+who+".json");
    string Metas=>Path.Combine(ai,"MetaFiles");
    static bool Has(string s,string pattern)=>Regex.IsMatch(s,@"\b(?:"+pattern+@")\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static string Who(string s)=>Has(s,"toe")?"Toe":Has(s,"samm")?"Samm":"";
    string Check(Job job,string who){
        if(!File.Exists(Path.Combine(Metas,job.Name+".af")))return "missing file";
        return QuestClock.Read(ai,who,job.Name);
    }
    string Show(Plan p){
        var lines=new List<string>{"PREVIEW ONLY / "+p.Who+" / no game actions",
            "Events first | World "+(p.World?"yes":"off")+" | Avatar "+(p.Avatar?"yes":"off"),
            "Activities | require live timer verification, no Fresh overrides"};
        foreach(var j in Jobs.Where(j=>p.Queue.Contains(j.Name)))lines.Add("  "+j.Name+" | "+Check(j,p.Who));
        if(p.Queue.Length==0)lines.Add("  None");
        lines.Add("Fallback | "+p.Hunt);
        if(p.Hunt.StartsWith("Drift"))lines.Add("  Route and loot profile unverified. Embedded Marae Lassel is not assumed equivalent.");
        return string.Join(Environment.NewLine,lines);
    }
    const string Help="""
    LIVE: Toe do dailies | Samm do society | runs Toe | cancel Toe (ends supervision and future launches)
    Preview: Toe, run all dailies, attend every event and hunt Drift Marae Lassel for maps and loot
    Exact do commands without a name use a selected preview. No name and no preview asks for a character.
    Then: skip Nexus | include Nexus | events off | events on | plan | save | load Toe
    Ask: events Toe | events Samm | timers Toe | timers Samm | list metas | status | report | report Toe 6 hours | help | exit
    New requests name one character and replace the working preview. Save stores one draft per character.
    """;
    string Reply(string s){
        s=s.ToLowerInvariant().Trim().TrimEnd('.','?','!');
        if(s=="help")return Help;
        if(s is "list metas" or "activities" or "metas" or "what metas do i have" or "list activities"){
            return string.Join("\n",Directory.GetFiles(Metas,"*.af").Select(Path.GetFileNameWithoutExtension).Order()
                .Select(n=>n=="RB Initiate Dailies"?"society  "+n:Jobs.Any(j=>j.Name==n)?"daily    "+n:"other    "+n));
        }
        if(Has(s,"samm")&&Has(s,"toe"))return "Choose Samm or Toe separately.";
        string who=Who(s);
        if(Has(s,"timers|cooldowns"))return who==""?"Use timers Toe or timers Samm":QuestClock.Read(ai,who);
        if(s=="save"){
            if(draft==null)return "Create a preview first.";
            Directory.CreateDirectory(root);
            var file=FileFor(draft.Who);
            File.WriteAllText(file+".tmp",JsonSerializer.Serialize(draft with{Version=2}));
            File.Move(file+".tmp",file,true);
            return "Saved "+draft.Who+" draft only.";
        }
        if(s=="load "+who.ToLowerInvariant()&&who!=""){
            if(!File.Exists(FileFor(who)))return "No saved plan for "+who;
            var loaded=JsonSerializer.Deserialize<Plan>(File.ReadAllText(FileFor(who)));
            if(loaded?.Who!=who||loaded.Queue==null||loaded.Hunt==null)return "Invalid draft.";
            if(loaded.Version<2)loaded=loaded with{Queue=loaded.Queue.Where(n=>n!="RB Initiate Dailies").Select(n=>n switch{"Bloodstone Factory Solo"=>"Bloodstone Factory Drift","Lugian Assault Solo"=>"Lugian Assault Drift",_=>n}).ToArray()};
            if(loaded.Queue.Any(n=>!Jobs.Any(j=>j.Name==n)))return "Invalid draft.";
            draft=loaded;return Show(draft);
        }
        if(s is "plan" or "show plan" or "what's the plan")return draft==null?"No working preview. Use load Toe or load Samm.":Show(draft);
        if(s is "events off" or "events on"){
            if(draft==null)return "Select a plan first.";
            draft=draft with{World=s=="events on",Avatar=s=="events on"};return Show(draft);
        }
        var matched=Jobs.Where(j=>Has(s,j.Alias)).ToArray();
        if(s.StartsWith("skip ")||s.StartsWith("include ")){
            if(draft==null||matched.Length!=1||who!=""&&who!=draft.Who)return "Select a matching plan and name one daily.";
            var name=matched[0].Name;
            draft=draft with{Queue=s.StartsWith("skip ")?draft.Queue.Except([name]).ToArray():draft.Queue.Union([name]).ToArray()};
            return Show(draft);
        }
        if(who==""&&draft!=null&&s is ("do society" or "do dailies" or "dailies" or "society"))who=draft.Who;
        if(who==""||Has(s,"no|not|never|except|without|skip|don't|avoid|only|fresh|instead|exclude|stop|disable|cancel|do not|after|before"))
            return "No change. Use help for supported wording.";
        bool all=Has(s,"(?:all (?:my |the |his )?)?dailies|dles|daily quests")&&(!Has(s,"rb initiate dailies")||Has(s,"all dailies"));
        bool events=Has(s,"events?"),avatar=Has(s,"avatar|allegiance"),world=Has(s,"world");
        bool drift=Has(s,@"drift (?:marae|maria) (?:lassel|lasalle|la salle|la\s?salle|la\s?sel)"),map=Has(s,"maphunt|map hunt");
        if(drift&&map||Has(s,"hunt|hunting|farm")&&!drift&&!map||!all&&matched.Length==0&&!events&&!drift&&!map)
            return "Unrecognized or conflicting objective. Preview unchanged.";
        draft=new(who,(all?Jobs.Where(j=>j.Name!="RB Initiate Dailies"||matched.Contains(j)):matched).Select(j=>j.Name).ToArray(),events&&(world||!avatar),events&&(avatar||!world),
            drift?"Drift Marae Lassel / maps and loot":map?"MapHunt App":"None");
        return Show(draft);
    }
    public async Task Open(Briefing book,Func<Task<string>> status){
        Console.ForegroundColor=ConsoleColor.Cyan;
        Console.WriteLine("ROOK    /    DIRECTOR      +      LIVE ORDERS");
        Console.ResetColor();Console.WriteLine(Help);
        while(true){
            Console.Write("\nYou > ");
            var line=Console.ReadLine()?.Trim().ToLowerInvariant();
            if(line is null or "quit" or "exit")return;
            if(line.Length==0||line.Length>512)continue;
            try{
                if(line is "events toe" or "events samm" or "toe events" or "samm events"){Console.WriteLine(EventLessons.Show(Who(line)));continue;}
                if(line is "toe status" or "samm status" or "status toe" or "status samm")line="status";
                if(line is "status" or "what's going on?" or "what is going on"){Console.WriteLine(await status());continue;}
                var command=Regex.Match(line,@"^(?:(toe|samm) )?do (dailies|society)(?: (?:on |for )?(toe|samm))?$");
                if(command.Success){
                    if(command.Groups[1].Success&&command.Groups[3].Success){Console.WriteLine("Name one character once.");continue;}
                    var target=Who(line);
                    if(target=="")target=draft?.Who??"";
                    Console.WriteLine(target==""?"Name one character, e.g. Toe do dailies":Orders.Send(target,command.Groups[2].Value=="society"?"society":"daily"));continue;
                }
                if(Regex.IsMatch(line,"^(runs|cancel) (toe|samm)$")){
                    Console.WriteLine(line.StartsWith("runs")?Orders.Report(Who(line)):Orders.Send(Who(line),"cancel"));continue;
                }
                if(Has(line,"report|briefing|brief")){
                    var hours=Regex.Match(line,@"\d+").Value;
                    if(hours=="")hours="12";
                    var who=Who(line);
                    book.Show(who==""||Has(line,"samm")&&Has(line,"toe")?["--brief",hours]:["--brief",hours,who]);continue;
                }
                Console.WriteLine(Reply(line));
            }catch(Exception ex){Console.WriteLine("Request unavailable | "+ex.GetType().Name);}
        }
    }
    internal static void Test(){
        Orders.Test();QuestClock.Test();
        var dir=Directory.CreateTempSubdirectory("rook-desk-");
        try{
            var r=new RookDesk(dir.FullName,dir.FullName);
            r.Reply("Toe run all dailies, attend all events and hunt Drift Marae Lassel for maps");
            if(r.draft is not {World:true,Avatar:true,Queue.Length:4}||!r.draft.Hunt.StartsWith("Drift"))throw new Exception("plan");
            r.Reply("skip Nexus");r.Reply("save");r.Reply("Samm run Rescue");r.Reply("load Toe");
            if(r.draft.Who!="Toe"||r.draft.Queue.Length!=3||r.draft.Queue.Any(n=>n.Contains("Nexus")))throw new Exception("draft");
            r.Reply("Samm run all dailies and attend world events");
            if(r.draft is not {Who:"Samm",World:true,Avatar:false,Queue.Length:4})throw new Exception("world events");
            r.Reply("do society");
            if(r.draft.Queue is not ["RB Initiate Dailies"])throw new Exception("society");
            r.Reply("do dailies");
            if(r.draft.Queue is not ["Nexus Crawl Solo","Virindi Rescue Solo","Lugian Assault Drift","Bloodstone Factory Drift"])throw new Exception("Drift defaults");
            var old=r.draft;r.Reply("Samm and Toe all dailies");r.Reply("Toe hunt somewhere else");
            if(!ReferenceEquals(old,r.draft))throw new Exception("ambiguous");
            Console.WriteLine("PASS Rook preview, selection and draft isolation");
        }finally{foreach(var f in dir.GetFiles())f.Delete();dir.Delete();}
    }
}

internal static class QuestClock {
    internal static readonly string[][] Groups=[
        ["Nexus Crawl Solo","nexuscrawlcompleted0509","apostatebrokenmaskpickuptimer","driftnexusmaskpickup","driftnexusreward"],
        ["Virindi Rescue Solo","virindirescuecompleted0612","dravannessencepickup","driftdravannessencepickup","driftdravannreward"],
        ["Lugian Assault Drift","lugianassaultcompleted_0913","driftkeesonlinkpickup"],
        ["Bloodstone Factory Drift","bloodstonefactorycompleted_0211","driftbloodstoneshardpickup"],
        ["RB delivery","taskdideliverywait"],["RB Vaeshok","taskdiruschkbosskilltaskwait"],
        ["RB graveyard boss","taskgrave1bosskillwait"],["RB wight mage","taskgrave1wightmagewait"],
        ["RB tracing","taskgrave2wallcarvingwait"],["RB siphon","gearknightinvasionhighsiphonwait_1009"],
        ["RB phalanx","gearknightinvasionphalanxkillwait_0513"],["RB parts","gearknightpartscollectionwait_0513"]
    ];
    internal static string Read(string ai,string who,string? job=null){
        string id=who=="Toe"?"1342178333":"1342177480";
        string path=Path.Combine(ai,"..","RynthLua","Data","DailyTimers",id+".txt");
        if(!File.Exists(path))return "Unknown | use /lua start DailyTimers in "+who+"'s game";
        if(new FileInfo(path).Length>4096)return "Invalid scan";
        return Describe(File.ReadAllLines(path),id,DateTimeOffset.UtcNow.ToUnixTimeSeconds(),job);
    }
    internal static string Describe(string[] lines,string id,long now,string? job){
        if(lines.Length==0||lines[0].Split(' ') is not [var player,var stamp]||player!=id||!long.TryParse(stamp,out var at)||at<=0||at>now)return "Unknown | invalid scan";
        Dictionary<string,long> times=new();
        foreach(var line in lines.Skip(1))
            if(line.Split(' ') is [var key,var time]&&long.TryParse(time,out var t)&&t<=at+31536000&&(t>0||t==0&&key is "driftnexusreward" or "driftdravannreward"))times[key]=Math.Max(t,times.GetValueOrDefault(key));
        string Local(long t)=>DateTimeOffset.FromUnixTimeSeconds(t).ToLocalTime().ToString("MMM dd HH:mm:ss");
        bool society=job=="RB Initiate Dailies";
        if(society&&(!times.ContainsKey("radiantbloodmember")||now-at>300))
            return "Skipped | current Radiant Blood membership unconfirmed. Refresh after initiation.";
        var results=new List<string>();
        foreach(var group in Groups.Where(g=>job==null&&!g[0].StartsWith("RB ")||job==g[0]||job=="RB Initiate Dailies"&&g[0].StartsWith("RB "))){
            var keys=group.Skip(1).ToArray();
            var missing=keys.Where(k=>!times.ContainsKey(k)).ToArray();
            var due=keys.Max(k=>times.GetValueOrDefault(k))+5;
            var state=due>now?"wait until "+Local(due):missing.Length>0?"unknown":now-at>300?"expired estimate, refresh":"ready by reported timers";
            if((group[0]=="Nexus Crawl Solo"||group[0]=="Virindi Rescue Solo")&&times.GetValueOrDefault("level") is >0 and <150)state="Skipped | requires level 150";
            results.Add((job==group[0]?"":group[0]+" | ")+state+(missing.Length>0?" | missing "+string.Join(", ",missing):""));
        }
        return (job==null?"Scan "+Local(at)+" local | refresh after runs with /lua start DailyTimers\n":"")+string.Join("\n",results);
    }
    internal static void Test(){
        string[] data=["123 1800000000","driftnexusreward 0","driftnexusmaskpickup 1799999900","apostatebrokenmaskpickuptimer 1799999990","nexuscrawlcompleted0509 1799999900"];
        string Run(string[] rows,long now=1800000000,string id="123")=>Describe(rows,id,now,Groups[0][0]);
        if(!Run(data).StartsWith("ready")||!Run(data[..4]).StartsWith("unknown")||!Run(data,1800000400).Contains("refresh")||!Run(data,id:"456").Contains("invalid")||!Run([..data,"driftnexusmaskpickup 1800000123"]).StartsWith("wait"))throw new Exception("timer evidence");
        const string rb="RB Initiate Dailies";
        if(!Describe(data,"123",1800000000,rb).StartsWith("Skipped")||!Describe([..data,"radiantbloodmember 1"],"123",1800000000,rb).Contains("RB delivery")||Describe(data,"123",1800000000,null).Contains("RB ")||!Run([..data,"level 149"]).StartsWith("Skipped"))throw new Exception("requirements");
        Console.WriteLine("PASS cooldown evidence, freshness and identity");
    }
}

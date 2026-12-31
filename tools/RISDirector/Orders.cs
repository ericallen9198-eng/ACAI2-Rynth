using System.Globalization;
internal static class Orders {
    public static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"RISDirector","orders");
    public static string FileFor(string who,string ext)=>Path.Combine(Root,who+"."+ext);
    public static void Put(string path,string text){
        Directory.CreateDirectory(Root);
        File.WriteAllText(path+".tmp",text);
        File.Move(path+".tmp",path,true);
    }
    public static string Get(string path){
        if(!File.Exists(path)||new FileInfo(path).Length>32768)return "";
        return File.ReadAllText(path);
    }
    public static string Report(string who){
        var lines=Get(FileFor(who,"history")).Split('\n',StringSplitOptions.RemoveEmptyEntries);
        var repeats=lines.GroupBy(s=>s.Split('|').Last()).Where(g=>g.Count()>1&&g.Key.Contains("review")).Select(g=>$"Repeated {g.Count()}x | {g.Key}");
        return Get(FileFor(who,"status"))+"\n"+string.Join("\n",lines.TakeLast(8).Concat(repeats));
    }
    public static bool Valid(string request,string token,long now,out string kind){
        kind="";
        if(request.Split(' ') is not [var session,var at,var action]||session!=token||!long.TryParse(at,out var t)||now-t is <0 or >15||action is not ("daily" or "society" or "cancel"))return false;
        kind=action;return true;
    }
    public static string Send(string who,string action){
        long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if(Get(FileFor(who,"bridge")).Split(' ') is not [var session,var stamp]||!Guid.TryParse(session,out _)||!long.TryParse(stamp,out var seen)||now-seen is <0 or >8)
            return "No live RIS launch bridge for "+who+". Check login and reload plugins.";
        string file=FileFor(who,"request");
        Put(file,$"{session} {now} {action}");
        return "Sent to "+who+" | type runs "+who+" for acceptance and progress. cancel "+who+" cancels further launches.";
    }
    public static string[] Ready(string[] rows,string id,long now,bool society){
        if(society)return QuestClock.Describe(rows,id,now,"RB Initiate Dailies").Contains("RB delivery |")?["RB Initiate Dailies"]:[];
        return QuestClock.Groups.Take(4).Select(g=>g[0]).Where(n=>QuestClock.Describe(rows,id,now,n).StartsWith("ready by")).ToArray();
    }
    public static long Receipt(string[] rows,string job){
        int i=Array.FindIndex(QuestClock.Groups,g=>g[0]==job);
        if(i<0||i>3)return 0;
        var key="receipt_drift"+new[]{"nexus","dravann","keeson","bloodstone"}[i]+"reward ";
        return rows.Where(l=>l.StartsWith(key,StringComparison.Ordinal)).Select(l=>long.TryParse(l[key.Length..],out var n)?n:0).DefaultIfEmpty().Max();
    }
    public static void Test(){
        if(Valid("abc 20 daily","def",21,out _)||Valid("abc 20 daily","abc",36,out _)||Valid("abc 20 other","abc",21,out _)||!Valid("abc 20 daily","abc",22,out _))throw new Exception("order validation");
        string[] data=["123 1800000000","level 500","lugianassaultcompleted_0913 1799999990","driftkeesonlinkpickup 1799999900","receipt_driftkeesonreward 1799999905"];
        if(Ready(data,"123",1800000000,false) is not ["Lugian Assault Drift"]||Ready(data,"123",1800000000,true).Length!=0||Receipt(data,"Lugian Assault Drift")!=1799999905||Receipt(data,"Bloodstone Factory Drift")!=0)throw new Exception("queue");
        Console.WriteLine("PASS isolated order, timer queue and reward attribution");
    }
}

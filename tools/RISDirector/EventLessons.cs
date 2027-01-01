using System.Text.Json;
using RynthIntelligence;
internal static class EventLessons {
    internal static Prize? Match(EventEvidence e){
        if(e.Phase!="Completed")return null;
        if(e.Giver.Length>0){
            var hits=e.Candidates.Where(p=>p.Name==e.Giver&&p.Template!=0&&p.Distance is >=0 and <=55).ToArray();
            return hits.Length==1?hits[0]:null;
        }
        if(e.Crates<=0||e.CrateAt<=0)return null;
        bool Recent(long t)=>t>0&&e.CrateAt-t is >=-500 and <=8000;
        uint opened=Recent(e.OpenAt)?e.Opened:0;
        uint used=Recent(e.SelectedAt)&&Recent(e.DoneAt)&&e.DoneAt>=e.SelectedAt?e.Selected:0;
        if(opened!=0&&used!=0&&opened!=used)return null;
        uint id=opened!=0?opened:used;
        return e.Candidates.FirstOrDefault(p=>id!=0&&p.Id==id&&p.Template!=0&&p.Distance is >=0 and <=55&&p.Name!="Event Crate");
    }
    static string Clean(string value)=>new(value.Where(c=>!char.IsControl(c)).Take(90).ToArray());
    static string FileName(string who)=>Orders.FileFor(who,"lessons");
    static EventEvidence[] Read(string who){
        var text=Orders.Get(FileName(who));
        return text.Length==0?[]:JsonSerializer.Deserialize<EventEvidence[]>(text)??[];
    }
    internal static string Show(string who){
        var rows=Read(who);
        if(rows.Length==0)return who+" | no observed event yet";
        var e=rows[0];var prize=Match(e);
        string Label(uint id)=>e.Candidates.FirstOrDefault(c=>c.Id==id)?.Name??(id==0?"none":"unidentified");
        var names=string.Join(", ",e.Candidates.Select(p=>Clean(p.Name)+" #"+p.Template+(p.New?" (newly seen)":"")));
        var learned=rows.Select(Match).OfType<Prize>().GroupBy(p=>(p.Template,p.Name))
            .Select(g=>Clean(g.Key.Name)+" #"+g.Key.Template+" x"+g.Count());
        var prior=rows.Skip(1).Where(r=>r.Giver.Length>0).Select(Match).OfType<Prize>().ToArray();
        var seen=e.Candidates.Where(c=>EventReceipt.Known(c.Name,c.Template)||prior.Any(p=>p.Name==c.Name&&p.Template==c.Template));
        return $"{who} | {DateTimeOffset.FromUnixTimeSeconds(e.At).LocalDateTime:g} | {Clean(e.Site)} | {e.Phase}\n"+
            $"Peak nearby attackable count {e.Peak} | {string.Join(", ",e.Enemies.Select(Clean))}\n"+
            $"Candidates {e.Candidates.Length} | {names}\nSelection {Clean(Label(e.Selected))} | contents {Clean(Label(e.Opened))} | use completion observed {e.DoneAt>0}\n"+
            $"Giver {Clean(e.Giver)} | Event Crate inventory +{e.Crates} | last XP line {e.Xp:N0} | last luminance line {e.Lum:N0}\n"+
            (prize==null?"No reliable link":$"Likely source {Clean(prize.Name)} #{prize.Template}")+
            "\nRecent associations | "+string.Join(", ",learned)+"\nRecognized here | "+string.Join(", ",seen.Select(p=>Clean(p.Name)));
    }
    internal static async Task Run(CancellationToken ct){
        var last=new Dictionary<string,DateTime>();
        while(!ct.IsCancellationRequested){
            foreach(string who in new[]{"Samm","Toe"}){
                try{
                    var path=Orders.FileFor(who,"observation");
                    var stamp=File.GetLastWriteTimeUtc(path);
                    if(last.GetValueOrDefault(who)==stamp||!File.Exists(path))continue;
                    var e=JsonSerializer.Deserialize<EventEvidence>(Orders.Get(path));
                    if(e==null||e.Character!=who||!Guid.TryParseExact(e.Run,"N",out _)||e.Candidates.Length>16||e.Enemies.Length>8)continue;
                    var rows=Read(who).Where(x=>x.Run!=e.Run).Prepend(e).Take(16).ToList();
                    string json=JsonSerializer.Serialize(rows);
                    while(json.Length>30000&&rows.Count>1){rows.RemoveAt(rows.Count-1);json=JsonSerializer.Serialize(rows);}
                    Orders.Put(FileName(who),json);last[who]=stamp;
                }catch(Exception ex)when(ex is IOException or JsonException or UnauthorizedAccessException or NullReferenceException){}
            }
            try{await Task.Delay(2000,ct);}catch(OperationCanceledException){return;}
        }
    }
    internal static void Test(){
        EventEvidence a=new("Toe","test","World|Redspire","Completed",1,3,[],[new(42,777,"Chest",true,11)],42,1000,0,0,1600,1,2000,500,100);
        if(Match(a)?.Template!=777||Match(a with{Phase="Failed"})!=null||Match(a with{Crates=0})!=null||
           Match(a with{DoneAt=0})!=null||Match(a with{Selected=73})!=null||Match(a with{CrateAt=19000})!=null||
           Match(a with{Opened=66,OpenAt=1600})!=null||Match(a with{Selected=0,Opened=42,OpenAt=1700})==null)
            throw new Exception("reward attribution");
        var paid=a with{Giver=EventReceipt.Giver("Weave Cache gives you Event Crate."),Candidates=[new(77,1002635,"Weave Cache",true,6)],Crates=0};
        if(Match(paid)?.Template!=1002635||Match(paid with{Candidates=[..paid.Candidates,..paid.Candidates]})!=null||
           Match(paid with{Giver="Other Vault"})!=null||EventReceipt.Giver("[General] Someone says Weave Cache gives you Event Crate.")!="")throw new Exception("giver");
        Console.WriteLine("PASS event correlation, mismatch, stale, missing and failed evidence");
    }
}

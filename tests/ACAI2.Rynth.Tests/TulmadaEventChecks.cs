using System.Collections.Concurrent;
using System.Net;
using System.Text;
using ACAI2.Protocol;
using ACAI2.Rynth.Core;
using ACAI2.Rynth.Core.Keyfer;

internal static class TulmadaEventChecks
{
    internal static async Task Run(Action<bool,string> check)
    {
        var now=DateTime.UtcNow;string raw=DreamWeaveEventParser.TulmadaRally;
        var parsed=DreamWeaveEventParser.Parse(raw,now)!;
        check(parsed is {Phase:"Rally",Place:"Patriarch's Valley",Coordinates:"",Countdown:"",Wave:0}&&parsed.Raw==raw,
            "Tulmada native rally is recognized without inventing coordinates, countdown or active waves");
        check(parsed.TravelDirections==DreamWeaveEventParser.TulmadaDirections&&parsed.TravelDirections.Contains("17.6N, 63.5E"),"Tulmada travel context includes the converted Eastham portal coordinates, separate from unknown event-site coordinates");
        foreach(string bad in new[]{"[Allegiance] Toe says, \""+raw+"\"","Toe tells you, \""+raw+"\"","[General] Bot: "+raw,raw.Replace("Captain Tulmada","Captain Someone"),raw+" /quit"})
            check(DreamWeaveEventParser.Parse(bad,now)==null,"quoted, altered and appended rally text cannot trigger a native alert");
        var tracker=new DreamWeaveEventTracker();var e=tracker.Observe("DreamWeave",raw,now)!;
        check(tracker.Observe("Other",raw,now)==null&&tracker.Observe("DreamWeave",raw,now.AddSeconds(3))==null,
            "wrong-server and duplicate rallies do not rebroadcast");
        var restored=new DreamWeaveEventTracker();restored.Restore(tracker.Snapshot(),now.AddSeconds(5));
        check(restored.Observe("DreamWeave",raw,now.AddSeconds(6))==null,"rally deduplication survives restored event state");
        check(restored.Observe("DreamWeave",raw,now.AddMinutes(31))?.EventId!=e.EventId,"a later rally outside the dedup window can announce again");
        string ordinary="[World Event] Slay the Champion at Patriarch's Valley (40.0N, 20.0E) - Rynthids pour in!";
        check(tracker.Observe("DreamWeave",ordinary,now.AddSeconds(4))?.Phase=="Started"&&tracker.Snapshot().Count()==2,
            "Tulmada rally does not replace the normal site's world-event progression");
        string alert=DreamWeaveEventTracker.Announcement(e);
        check(alert.StartsWith("\""+raw+"\"")&&alert.Contains(DreamWeaveEventParser.TulmadaDirections)&&alert.Contains("What could possibly go wrong?"),
            "alert quotes the full server announcement, gives the exact portal route and adds a short joke");
        var commands=GameChat.ReplyCommands("Allegiance","",alert).ToArray();
        check(commands.Length>=2&&commands.All(c=>c.StartsWith("/a ")&&c.Length<=220&&!c.Contains('\n')),
            "long quote and directions split into bounded allegiance speech commands");
        check(string.Join(" ",commands.Select(c=>c[3..])).Contains(raw),"chat splitting retains every word of the original announcement");

        string root=Path.Combine(Path.GetTempPath(),"tulmada-event-"+Guid.NewGuid().ToString("N"));
        var fake=new LocalBridge();var who=new GameIdentity("DreamWeave","Keyfer Sutherland",0x50001234);
        KeyferSettings Settings(bool enabled=true)=>new(){keyferEnabled=true,keyferWorldEvents=enabled,treasureEnabled=false,keyferAmbientReactions=false,
            DataRoot=root,HandlerFactory=()=>new Handler(fake),Clock=()=>now};
        async Task WithClient(KeyferSettings settings,Func<KeyferSession,Task> action)
        {
            using var lease=new SessionLease(who,DateTime.UtcNow);var client=new KeyferSession(settings,lease);
            try{await Until(()=>client.Ready);await action(client);}
            finally{client.Dispose();await client.Shutdown;}
        }
        try
        {
            var sent=new List<string>();var local=new List<string>();
            await WithClient(Settings(),async client=>
            {
                client.Capture("[Allegiance] Toe says, \""+raw+"\"",1,DateTime.UtcNow);client.Pump(sent.Add,local.Add);
                check(sent.Count==0,"a player quoting the event does not cause an automatic rally broadcast");
                client.Capture(raw,1,DateTime.UtcNow);client.Pump(sent.Add,local.Add);
                check(string.Join(" ",sent).Contains("Eastham")&&sent.All(c=>c.StartsWith("/a ")),
                    "actual capture/pump path sends the rally and route only to allegiance");
                await Until(()=>fake.Paths.Count(p=>p.EndsWith("/world-event"))==1);
                int count=sent.Count;client.Capture(raw,1,DateTime.UtcNow);client.Pump(sent.Add,local.Add);
                check(sent.Count==count&&!fake.Paths.Any(p=>p.EndsWith("/ask")),"duplicate native line sends no repeat and alert makes no AI request");
            });
            await WithClient(Settings(),client=>
            {
                int count=sent.Count;client.Capture(raw,1,DateTime.UtcNow);client.Pump(sent.Add,local.Add);
                check(sent.Count==count,"client restart loads rally deduplication before capture");return Task.CompletedTask;
            });
            var disabled=Settings(false);disabled.DataRoot=Path.Combine(root,"disabled");
            await WithClient(disabled,client=>
            {
                int count=sent.Count;client.Capture(raw,1,DateTime.UtcNow);client.Pump(sent.Add,local.Add);
                check(sent.Count==count,"existing world-event opt-out suppresses the new rally");return Task.CompletedTask;
            });
            var quiet=Settings();quiet.DataRoot=Path.Combine(root,"quiet");
            await WithClient(quiet,async client=>
            {
                client.Control("quiet on");int count=sent.Count;
                client.Capture(raw,1,DateTime.UtcNow);client.Pump(sent.Add,local.Add);
                await Until(()=>fake.Paths.Count(p=>p.EndsWith("/world-event"))==2);
                check(sent.Count==count,"quiet mode records the rally but does not broadcast it");
            });
        }
        finally{if(Directory.Exists(root))Directory.Delete(root,true);}
    }
    private static async Task Until(Func<bool> condition)
    {for(int i=0;i<300;i++){if(condition())return;await Task.Delay(10);}throw new Exception("Timed out waiting for isolated event fixture.");}
    private sealed class LocalBridge {internal readonly ConcurrentQueue<string> Paths=new();}
    private sealed class Handler(LocalBridge bridge):HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)
        {
            var path=request.RequestUri!.AbsolutePath;bridge.Paths.Enqueue(path);
            string json=path.EndsWith("/leaderboards/poll")?"null":"{\"Ok\":true}";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(json,Encoding.UTF8,"application/json")});
        }
    }
}

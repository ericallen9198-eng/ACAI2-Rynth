using System.Net;
using System.Text;
using System.Text.Json;
using ACAI2.Bridge;
using ACAI2.Protocol;
using ACAI2.Rynth.Core.Keyfer;

internal static class BridgeLootChecks
{
    internal static async Task Run(Action<bool,string> check)
    {
        string root=Path.Combine(Path.GetTempPath(),"keyfer-bridge-loot-"+Guid.NewGuid().ToString("N"));
        string[] keys=["ACAI2_DATA_ROOT","ACAI2_BEHAVIOR_PATH","ACAI2_SERVER_BEHAVIOR_PATH","ACAI2_KEYFER_SERVER","ACAI2_KEYFER_CHARACTER","OPENAI_API_KEY","ACAI2_MEMORY_ENABLED"];
        var old=keys.ToDictionary(k=>k,Environment.GetEnvironmentVariable);
        try
        {
            Directory.CreateDirectory(root);
            Environment.SetEnvironmentVariable("ACAI2_DATA_ROOT",root);Environment.SetEnvironmentVariable("ACAI2_BEHAVIOR_PATH",Path.Combine(root,"behavior.txt"));Environment.SetEnvironmentVariable("ACAI2_SERVER_BEHAVIOR_PATH",Path.Combine(root,"server.txt"));
            Environment.SetEnvironmentVariable("ACAI2_KEYFER_SERVER","DreamWeave");Environment.SetEnvironmentVariable("ACAI2_KEYFER_CHARACTER","Keyfer Sutherland");Environment.SetEnvironmentVariable("OPENAI_API_KEY","isolated-test-not-a-real-key");Environment.SetEnvironmentVariable("ACAI2_MEMORY_ENABLED","false");
            var options=new KeyferOptions();var registry=new ClientRegistry();
            registry.UpsertRegistration(new(){InstanceId="loot-test",Server="DreamWeave",Character="Keyfer Sutherland",RuntimeId="DreamWeave::Keyfer Sutherland",StartedUtc=DateTime.UtcNow.ToString("O")});
            var fake=new Model();using var http=new HttpClient(fake);using var service=new KeyferService(options,registry,http,new NoWiki());
            var now=DateTime.UtcNow;
            var ledger=new OwnLootLedger("DreamWeave","Keyfer Sutherland","loot-test",root,now);
            ledger.Poll("{\"chest\":{\"name\":\"Legendary Weapon Chest\",\"running\":true,\"looted\":154}}",now);
            ledger.Observe("[RynthAi] Looted [Keep] Dolabra (rule \"(MOD25) Melee / Attack >=25%\"): +16%a, +16%md, Legendary Heart Thirst",now);
            var reply=await service.AskAsync(new(){InstanceId="loot-test",Server="DreamWeave",Character="Keyfer Sutherland",Speaker="Toe",SpeakerId="toe-public-test",Channel="Allegiance",Question="Keyfer, have we kept anything from my pulling?",LootObservation=ledger.Snapshot(now)});
            check(reply.Ok&&fake.Calls==1&&fake.Body.Contains("ownChestLoot")&&fake.Body.Contains("Dolabra")&&fake.Body.Contains("ReportedCompletedCycles"),"real Bridge service supplies typed own chest findings to the fake model even without a nearby-world event");
            check(fake.Body.Contains("No-match")||fake.Body.Contains("nothing matched"),"model context explicitly distinguishes profile rejection from empty chests");
            check(reply.ReplyChannel!="Tell"&&string.IsNullOrEmpty(reply.GeneralNotice),"Bridge itself preserves Toe's asking channel without a public-to-private handoff");
            foreach (string question in new[] { "what is your favorite weapon lately?",
                "Keyfer you been looting chests you dont remember any of the weapons you pulleD?" })
            {
                var personal = await service.AskAsync(new() { InstanceId="loot-test", Server="DreamWeave", Character="Keyfer Sutherland",
                    Speaker="Toe", SpeakerId="personal-"+fake.Calls, Channel="Tell", Question=question, LootObservation=ledger.Snapshot(DateTime.UtcNow) });
                using var body = JsonDocument.Parse(fake.Body);
                check(personal.Ok && personal.Answer != KeyferService.WikiFallback && !body.RootElement.TryGetProperty("tools", out _) &&
                    !body.RootElement.TryGetProperty("tool_choice", out _) && fake.Body.Contains("Dolabra") &&
                    fake.Body.Contains("This is a personal conversation"),
                    "reported personal weapon/loot question uses existing findings without a wiki tool or referral");
            }
            var carried=new CarriedInventoryLedger("DreamWeave","Keyfer Sutherland","loot-test",root);
            var currentAxe=new CarriedItem(100,900,"Frost War Axe",1,1,1700000000,false,["Epic Heart Thirst"],false);
            carried.ObserveOrigin(currentAxe,500,"Legendary Weapon Chest","",DateTime.UtcNow);carried.Update([currentAxe],DateTime.UtcNow);
            var current=await service.AskAsync(new(){InstanceId="loot-test",Server="DreamWeave",Character="Keyfer Sutherland",Speaker="Toe",SpeakerId="current-carry",Channel="Tell",Question="What is your favorite weapon in your packs?",InventoryObservation=carried.Snapshot("favorite weapon",DateTime.UtcNow)});
            check(current.Ok&&fake.Body.Contains("carriedInventory")&&fake.Body.Contains("Frost War Axe")&&fake.Body.Contains("Legendary Weapon Chest")&&fake.Body.Contains("what is in your packs NOW"),"real Bridge request supplies current carried weapon and exact observed origin rather than relying on old chest memories");
            using(var body=JsonDocument.Parse(fake.Body))check(!body.RootElement.TryGetProperty("tools",out _),"personal current-pack question avoids unnecessary wiki lookup");
            var spellFollow=await service.AskAsync(new(){InstanceId="loot-test",Server="DreamWeave",Character="Keyfer Sutherland",Speaker="Toe",SpeakerId="spells-follow",Channel="Tell",Question="What spells are on it?",InventoryObservation=carried.Snapshot("what spells are on it?",DateTime.UtcNow,"Frost War Axe")});
            using(var body=JsonDocument.Parse(fake.Body))check(spellFollow.Ok&&!body.RootElement.TryGetProperty("tools",out _)&&fake.Body.Contains("Epic Heart Thirst")&&fake.Body.Contains("This is a personal conversation"),"exact-item spell follow-up uses carried appraisal evidence without unrelated wiki tools");
            fake.Reply="Ah, acid bows. My bad, I'm out of acid bows too.";
            var correction=await service.AskAsync(new(){InstanceId="loot-test",Server="DreamWeave",Character="Keyfer Sutherland",Speaker="Plovola",SpeakerId="plovola",Channel="Allegiance",Question="its acid keyfer",InventoryObservation=carried.Summary(DateTime.UtcNow)});
            check(correction.Ok&&correction.Answer=="ah, my bad","Acid Bow correction cannot become an unsupported stock denial");
            fake.Reply = "I like the Yari\u2019s reach and \u201cquick\u201d feel\u2026";
            var punctuation = await service.AskAsync(new() { InstanceId="loot-test", Server="DreamWeave", Character="Keyfer Sutherland",
                Speaker="Toe", SpeakerId="punctuation", Channel="Tell", Question="What is your favorite weapon lately?", LootObservation=ledger.Snapshot(DateTime.UtcNow) });
            check(punctuation.Ok && punctuation.Answer == "I like the Yari's reach and \"quick\" feel...",
                "real Bridge reply converts provider smart punctuation before returning game chat text");
            using var guildService=new KeyferService(new(),registry,http,new NoWiki());
            fake.Reply="PRIVATE_REPLY_MARKER";
            await guildService.AskAsync(new(){InstanceId="loot-test",Server="DreamWeave",Character="Keyfer Sutherland",Speaker="Guild Friend",SpeakerId="guild-friend",Channel="Tell",Question="PRIVATE_GUILD_NOTE"});
            fake.Reply="A long friendly guild answer. "+new string('x',260);
            var guild=await guildService.AskAsync(new(){InstanceId="loot-test",Server="DreamWeave",Character="Keyfer Sutherland",Speaker="Guild Friend",SpeakerId="guild-friend",Channel="Allegiance",Question="Keyfer how are things?"});
            check(guild.Ok&&guild.Answer.Length>200&&guild.ReplyChannel!="Tell"&&string.IsNullOrEmpty(guild.GeneralNotice),"long non-owner allegiance answer stays public rather than automatically sending a tell");
            check(!fake.Body.Contains("PRIVATE_GUILD_NOTE")&&!fake.Body.Contains("PRIVATE_REPLY_MARKER"),"keeping the guild response public never loads private Tell history");
            check(fake.Body.Contains("friendly allegiance guild chat")&&fake.Body.Contains("fictional joke"),"allegiance prompt welcomes in-game jokes without treating them as a medical consultation");
            foreach(var channel in new[]{"General"})
            {
                int calls=fake.Calls;
                var insult=await service.AskAsync(new(){InstanceId="loot-test",Server="DreamWeave",Character="Keyfer Sutherland",Speaker="Baiter"+channel,SpeakerId="baiter-"+channel,Channel=channel,Question="Keyfer, you are an idiot"});
                check(insult.Ok&&insult.ReplyChannel==channel&&insult.Answer.Contains("24 hours")&&string.IsNullOrEmpty(insult.AllegianceNotice)&&fake.Calls==calls,"real Bridge service keeps insult notice in original "+channel+" without model call or cross-posting");
            }
            check(!Directory.GetFiles(root,"*",SearchOption.AllDirectories).Any(f=>Path.GetFileName(f)=="notable-loot.json"),"Bridge context is not duplicated into a separate per-poll loot history file");
        }
        finally
        {
            foreach(var key in keys)Environment.SetEnvironmentVariable(key,old[key]);
            if(Directory.Exists(root))Directory.Delete(root,true);
        }
    }
    private sealed class Model:HttpMessageHandler
    {
        internal int Calls;internal string Body="";internal string Reply="I kept a Dolabra.";
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)
        {
            Calls++;Body=await request.Content!.ReadAsStringAsync(ct);
            return new(HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(new { choices=new[] { new { message=new { content=Reply } } } }),Encoding.UTF8,"application/json")};
        }
    }
    private sealed class NoWiki:IDreamWeaveWiki
    {
        public Task<WikiResult> SearchAsync(string query,CancellationToken ct)=>throw new Exception("Own-loot conversation must not perform a wiki lookup.");
    }
}

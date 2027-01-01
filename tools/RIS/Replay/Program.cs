using System.Text.Json;
using ACAI2.Protocol;
using RynthIntelligence;

int checks=0;
void Check(bool b,string label){if(!b)throw new Exception("Failed: "+label);checks++;}
var t=new DateTime(2026,12,31,0,0,0,DateTimeKind.Utc);
Notice World(string s)=>Announcements.Parse("[World Event] "+s,t)??throw new Exception("Missing fixture");
string site="Holtburg (42.3N, 33.8E)";
var warn=World($"Something is stirring at {site}. Roughly 2 minutes out.");
Check(warn.Phase==Phase.Warning&&warn.Place=="Holtburg"&&warn.Timing=="2 minutes","advance warning");
var start=World($"Slay the Champion at {site} - Shadows pour in!");
Check(start.Phase==Phase.Started&&start.Attend&&start.Objective=="Slay the Champion","champion");
foreach(var objective in new[]{"Defend Against the Waves","Shatter the Pillars"})
    Check(World($"{objective} at {site} - Shadows pour in!").Objective==objective,objective);
Check(World($"Slay the Champion at {site}: King has not yet appeared Wave 2. 3m04s remain.").Phase==Phase.Progress,"wave");
var won=World($"The waves at {site} have been repelled!");
var failed=World($"King still stands at {site} - time ran out.");
Check(won.Terminal&&failed.Phase==Phase.Failed,"results");
var other=World("Frost moon! Gather at Cragstone (62.3s, 65.2w) before the rift opens!");
Check(other.Attend&&other.Coordinates=="62.3S, 65.2W"&&other.Place=="Cragstone","unknown event");
Check(World("Gather at 65.2W 62.3S").Coordinates==other.Coordinates,"reversed axes");
foreach(string s in new[]{"Gather now","Gather at 999N, 21E","Gather at 2N, 3W or 4N, 5W","Gather rewards at 10N, 2W","Battle ended at 10N, 2W"})
    Check(!World(s).Attend,s);
Check(Announcements.Parse(DreamWeaveEventParser.TulmadaRally,t) is {Phase:Phase.Rally,Attend:false},"rally portal is not target");
foreach(string s in new[]{"[Allegiance] Joe says, \"[World Event] Gather at 1N, 2E\"","[World Event] Joe says, \"Gather at 1N, 2E\"","[Tell] Gather at 1N, 2E","[World Event] "+new string('x',3100),"[World Event] Gather at 1N, 2E\n[General] says"})
    Check(Announcements.Parse(s,t)==null,"untrusted or malformed");
Check(Announcements.Parse("[Allegiance Event] Gather at 1N, 2E",t)?.Phase==Phase.Review,"await allegiance examples");
var d=new Director();
Check(d.Add(warn)&&!d.Add(warn with{At=t.AddSeconds(1)})&&d.Duplicates==1,"duplicate");
Check(d.Add(start)&&!d.Add(warn with{At=t.AddSeconds(12)}),"late warning");
Check(d.Add(won)&&!d.Add(start with{At=t.AddMinutes(1)}),"late start");
Check(d.Current(t.AddMinutes(31))==null,"expire");
for(int i=0;i<90;i++)d.Add(other with{At=t.AddMinutes(i+1)});
Check(d.History.Length==64,"bounded history");
Check(Plan.Next(start,new())==Step.Travel,"depart");
Check(Plan.Next(start,new(Dead:true))==Step.ReturnViaTown,"recover");
Check(Plan.Next(start,new(AtSite:true))==Step.Participate,"establish");
Check(Plan.Next(start,new(AtSite:true,DamageObserved:true))==Step.Defend,"hold");
Check(Plan.Next(won,new())==Step.InspectReward,"no free credit");
Check(Plan.Next(failed,new())==Step.InspectReward,"check consolation");
Check(Plan.Next(won,new(AtSite:true,RewardVerified:true))==Step.ClaimShared,"one shared click");
Check(Plan.Next(won,new(ClickSent:true,RewardVerified:true,AtSite:true))==Step.VerifyClaim,"no repeat click");
Check(Plan.Next(won,new(CrateReceived:true))==Step.VerifyClaim,"partial payout");
Check(Plan.Next(won,new(CrateReceived:true,XpReceived:true))==Step.Resume,"resume with sealed crate");
var rimTest=new Pose(0x72C8002F,121.5f,165.1f);
var floorTest=new Pose(0x72C90022,114.7f,42.3f);
Check(ValleyRoute.Launch(rimTest,162.4f)&&!ValleyRoute.Launch(rimTest,169)&&!ValleyRoute.Launch(floorTest,162),"launch guards");
Check(ValleyRoute.Floor(floorTest,78.2f)&&!ValleyRoute.Floor(floorTest,112)&&!ValleyRoute.Floor(rimTest,79),"floor guards");
var localTravel=new Travel();
var books=Announcements.Parse(DreamWeaveEventParser.TulmadaRally,t)!;
localTravel.Arm(t);localTravel.Signal(books,t,100);
var bookSpot=new Pose(0x72C90025,96.7f,97.9f);
Check(!localTravel.StayAtCaptain(rimTest,162.4f)&&!localTravel.StayAtCaptain(bookSpot,160),"no false floor");
Check(localTravel.StayAtCaptain(bookSpot,79.7f)&&localTravel.Arrived&&!localTravel.Live,"books already by Tulmada");
Check(localTravel.Tick(200,bookSpot,false,false,true,false)==Move.None,"no movement for summoner");
localTravel.Arm(t);localTravel.Signal(start,t,300);
Check(!localTravel.StayAtCaptain(bookSpot,79.7f,true),"other event unaffected");
var vf=new Field{Started=true};vf.GuardCaptain();vf.Before.Add(3);
Check(vf.Pick([new(1,"Captain Tulmada",600,1,1),new(2,"Diamond Golem",520,3,3),new(3,"Drifted High Priest",0,20,20)],0,22)?.Id==3,"stationary Valley defense");
Check(Participation.Damage("You gain 58 points of health due to casting Drain Health Other V on Drifted High Priest.","Drifted High Priest"),"drain evidence");
var victoryTest=new RewardWatch();
Check(victoryTest.See(42,1008758,"Captain Tulmada",2,16,false)==null,"no early claim");
victoryTest.MarkEnd(100);
Check(victoryTest.See(42,1008758,"Captain Tulmada",2,16,false)!=null&&victoryTest.See(43,1008758,"Enemy",2,16,false)==null,"same template after victory");
Check(ValleyRoute.Paid("Captain Tulmada gives you Fiber (Level 535).")&&ValleyRoute.Paid("Captain Tulmada tells you, \"You held the line against the Drift itself. Take this, and my thanks.\"")&&!ValleyRoute.Paid("You've earned 68,782,596,096 experience.")&&!ValleyRoute.Paid("[General] Test says, Captain Tulmada gives you Fiber (Level 535)."),"direct Tulmada payout");
var contact=new Pose(0x72C9001D,95.8f,99);
Check(ValleyRoute.Contact("Captain Tulmada",1008758,contact,79.7f)&&ValleyRoute.Contact("Captain Tulmada",39387,contact,79.8f)&&!ValleyRoute.Contact("Captain Tulmada",123,contact,79.7f)&&!ValleyRoute.Contact("Captain Tulmada",39387,contact,160)&&!ValleyRoute.Contact("Chest",39387,contact,79),"contact identity and location");
RisPlugin.TestObserver(Check,start,won);AvatarTests.Run(Check);DefenseTests.Run(Check,start);Trips.Test(Check,start,won);Routes.Test(Check,start,won,World("The Drift portals over Patriarch's Valley collapse. Captain Tulmada stands victorious - speak with him for your reward.")); Offline.Tests(Check,t);Console.WriteLine($"PASS {checks} offline checks");
if(args.Length==0)return;
if(args.Length!=1)throw new ArgumentException("Pass one local .txt or DiscordChatExporter .json file");
var f=new FileInfo(args[0]);
if(f.Length>128*1024*1024)throw new ArgumentException("Split exports above 128 MiB");
IEnumerable<string> Lines(){
    if(f.Extension.Equals(".txt",StringComparison.OrdinalIgnoreCase)){
        foreach(string line in File.ReadLines(f.FullName))yield return line;
    }else if(f.Extension.Equals(".json",StringComparison.OrdinalIgnoreCase)){
        using var doc=JsonDocument.Parse(File.ReadAllBytes(f.FullName));
        foreach(var m in doc.RootElement.GetProperty("messages").EnumerateArray()){
            if(m.TryGetProperty("content",out var content)&&content.ValueKind==JsonValueKind.String)yield return content.GetString()!;
            if(m.TryGetProperty("embeds",out var embeds)&&embeds.ValueKind==JsonValueKind.Array)
                foreach(var embed in embeds.EnumerateArray())
                    foreach(var key in new[]{"title","description"})
                        if(embed.TryGetProperty(key,out var item)&&item.ValueKind==JsonValueKind.String)yield return item.GetString()!;
        }
    }else throw new ArgumentException("Expected .txt or .json");
}
var counts=new SortedDictionary<string,int>();
int lines=0,withPoint=0,checkRoute=0,eligible=0;var sites=new HashSet<string>();
foreach(string message in Lines())
foreach(string part in message.Split('\n')){
    lines++;
    var candidate=Announcements.Parse(Offline.Normalize(part),t);
    if(candidate==null)continue;
    if(Destination.From(candidate)!=null)eligible++;
    string group=candidate.Channel+" / "+candidate.Phase+" / "+(candidate.Phase==Phase.Review?candidate.Objective:candidate.Attend?"Located":"Other");
    counts[group]=counts.GetValueOrDefault(group)+1;
    if(candidate.Coordinates!=""){withPoint++;sites.Add(candidate.Site);} if(candidate.Attend&&Dereth.Suggest(candidate).Review)checkRoute++;
}
Console.WriteLine(JsonSerializer.Serialize(new{lines,eligible,withPoint,sites=sites.Count,checkRoute,counts},new JsonSerializerOptions{WriteIndented=true}));

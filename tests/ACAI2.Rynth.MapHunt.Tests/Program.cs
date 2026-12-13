using ACAI2.Rynth.MapHunt.Core;
using System.Globalization;
int checks=0;
void Check(bool ok,string message){if(!ok)throw new Exception("FAIL: "+message);checks++;Console.WriteLine("PASS: "+message);}
MapHuntProfile Profile()=>new(){Server="DreamWeave",Character="Samm"};
var bot=new FakeBot();var p=Profile();int prepared=0,saved=0;
var log=new List<string>();
var c=new MapHuntController(bot,p,()=>prepared++,()=>saved++,log.Add);
c.ImportPreferences();c.Begin(0);Check(bot.Commands.SequenceEqual(new[]{"/ra stop","/ra meta load MapHunt App.af"})&&prepared==1,"Start loads only the app's meta after preparing its own file");
c.Begin(.1);Check(prepared==1&&bot.Commands.Count==2,"double-click Start cannot restart an outstanding startup");
bot.Meta="MapHunt App";c.Tick(.5);Check(bot.State=="Default"&&bot.Commands.Last()=="/ra start","correct meta is enabled before the macro starts");
bot.Running=true;bot.Vars["mh_schema"]="2";bot.State="HUNT";c.Tick(1);
Check(p.Active&&c.View.Phase=="Rynth Outdoor Hunt"&&bot.Pvars["maphunt_close"]=="30"&&bot.Pvars["maphunt_far"]=="130"&&bot.Pvars["maphunt_threshold"]=="3","default steps are exact 30 / 130 yards and active intent is saved");
c.Preferences(new(true,1,999,3,true));Check(bot.Pvars["maphunt_combat_loot"]=="1"&&bot.Pvars["meshnav"]=="1"&&bot.Pvars["maphunt_close"]=="10"&&bot.Pvars["maphunt_far"]=="180","mesh and distances share pvars and enforce the configured bounds");
bot.State="MAP_MESH_WAIT";bot.Vars["mh_walk_token"]="1";bot.Vars["tm_mesh_heading"]="90";bot.Vars["tm_mesh_step"]="130";int commands=bot.Commands.Count;
c.Tick(2);c.Tick(3);Check(bot.MeshRequests==1&&bot.Vars["tm_walk_ack"]=="1","one strict mesh request per leg, not one per tick");
bot.MeshOk=false;bot.Vars["mh_walk_token"]="2";c.Tick(4);
Check(bot.Vars["tm_walk_ack"]=="-1"&&!bot.Commands.Skip(commands).Any(s=>s.Contains("setmotion")),"mesh failure is explicit and never falls back to raw movement");
bot.State="DIRECT_WAIT";bot.Vars["mh_walk_token"]="3";c.Tick(5);
Check(bot.Commands.Last()=="/ub face 90","direct mode faces first");c.Tick(5.5);Check(bot.Commands.Last()=="/ub face 90","direct mode waits for the turn to settle");
c.Tick(6);c.Tick(7);Check(bot.Commands.Count(s=>s=="/ub setmotion Forward 1")==1,"direct mode starts only once after settling");
bot.State="CACHE_APPROACH_WAIT";bot.Vars["mh_walk_token"]="4";bot.Vars["tm_walk_target"]="51.2|-84.0|0.2";c.Tick(8);
Check(bot.Goals.Count==1&&Math.Abs(bot.Goals[0].NS-(51.2-2.5/240))<1e-8,"cache approach stops 2.5 yards short of its center");
bot.State="MAP_FAILURE_LOG";bot.Vars["mh_failure_id"]="123";bot.Vars["mh_failure_pending"]="1";
bot.Vars["mh_snag_pos"]="51.2|-84.0|0.2";c.Tick(9);c.Tick(10);
Check(log.Count==1&&log[0].Contains("Map 123")&&log[0].Contains("51.2|-84.0|0.2")&&
      bot.Vars["mh_failure_pending"]=="0","a terrain failure logs the ID and coordinates once before the next map");
c.Stop();Check(!p.Active&&!bot.Running&&bot.Commands.Last()=="/ra stop","Stop clears active intent and stops the owned macro");
Check(bot.Commands.All(s=>!s.Contains("nav load")&&!s.Contains("/lua")),"controller starts no external hunt route or Lua script");
var lootBot=new FakeBot{Meta="MapHunt App",Running=true,State="CACHE_CONFIRM"};
var lootProfile=Profile();
MapHuntPickup? checkpoint=null;
var loot=new MapHuntController(lootBot,lootProfile,()=>{},()=>checkpoint=lootProfile.PendingPickup);
lootBot.Vars["mh_schema"]="2";lootBot.Vars["tm_cache_sent"]="-1";lootBot.Vars["tm_cache_pending"]="11";lootBot.Vars["tm_cache_id"]="10";
lootBot.Vars["tm_cache_pending_template"]="1004101";lootBot.Vars["tm_cache_pending_amount"]="2";
lootBot.Pvars["mh_mm_pickup_unresolved"]="1";lootBot.Pvars["mh_mm_pickup_item"]="11";lootBot.Pvars["mh_mm_pickup_container"]="10";
lootBot.BeforeMove=()=>Check(checkpoint is {Item:11,Container:10,Amount:2},"currency move is checkpointed before native dispatch");
loot.Tick(1);loot.Tick(2);
Check(lootBot.Issued&&lootBot.Vars["tm_cache_sent"]=="-1","pending dispatch stays unconfirmed without advancing the meta");
lootBot.Inventory=2;loot.Tick(3);
Check(lootProfile.PendingPickup!=null,"inventory increase alone cannot confirm currency movement");
lootBot.Changed=true;loot.Tick(4);
Check(lootProfile.PendingPickup==null&&lootBot.Vars["tm_cache_sent"]=="1","original source change and inventory growth confirm the move");
var noteBot=new FakeBot{Meta="MapHunt App",Running=true,State="CACHE_CONFIRM",Changed=true,Inventory=114};
var noteProfile=Profile();noteProfile.PendingPickup=new(10,11,20630,5,114);
var note=new MapHuntController(noteBot,noteProfile,()=>{},()=>{});
noteBot.Vars["mh_schema"]="2";noteBot.Vars["tm_cache_pending"]="11";
note.Tick(1);
Check(noteProfile.PendingPickup==null&&noteBot.Vars["tm_cache_sent"]=="1","trade notes settle from source movement without requiring a balance increase");

var expiredBot=new FakeBot{Meta="MapHunt App",Running=true,State="CACHE_PICKUP_EXPIRED",Inventory=114,OpenContainer=0};
var expiredProfile=Profile();expiredProfile.PendingPickup=new(2149559920,2151255412,20630,5,114);
var pickupLog=new List<string>();var expired=new MapHuntController(expiredBot,expiredProfile,()=>{},()=>{},pickupLog.Add);
expiredBot.Vars["mh_schema"]="2";expiredBot.Vars["tm_cache_pending"]="2151255412";
expired.Tick(1);
Check(expiredProfile.PendingPickup==null&&expiredProfile.SkippedPickups.Single().Item==2151255412&&
      expiredBot.State=="CACHE_CONFIRM"&&expiredBot.Vars["tm_cache_sent"]=="0"&&!expiredBot.Issued&&
      pickupLog.Single().Contains("inventory 114 -> 114")&&pickupLog[0].Contains("cache visible False"),
      "vanished five-note pickup is logged and skipped without replay or an AFK hold");
expiredBot.Vars["tm_cache_sent"]="-1";expiredBot.Vars["tm_cache_id"]="2149559920";expired.Tick(2);
Check(!expiredBot.Issued&&expiredBot.Vars["tm_cache_sent"]=="0","previously skipped item is rejected if the cached ID reappears");
var deathBot=new FakeBot{Meta="MapHunt App",Running=true,State="DIRECT_WAIT"};
var deathProfile=Profile();deathProfile.Active=true;
var deathController=new MapHuntController(deathBot,deathProfile,()=>{},()=>{});
deathController.Tick(1);deathController.ObserveVitals(true);deathController.Tick(2);
deathController.ObserveVitals(false);deathController.Tick(5);deathController.Tick(13);
Check(deathBot.Commands.Count(s=>s=="/ra owncorpse status")==1&&deathBot.State=="DEATH_WAIT","death with Hunt paused asks RynthAi for travel status after settling");
deathController.ObserveRecovery("[RynthAi] Recover My Corpse: on, Travel Back To My Corpse: on; travel: off. /ra owncorpse go|stop",13.1);
deathController.Tick(14);deathController.Tick(15);
Check(deathBot.Commands.Count(s=>s=="/ra owncorpse go")==1&&deathProfile.Active,"native fallback is requested once while MapHunt owns the run");
deathController.ObserveRecovery("[RynthAi] Own corpse: travel back ended: your corpse (0x00000001) is in loot range; recovering it.",16);
deathController.Tick(25);
Check(deathBot.State=="DEATH_WAIT","arrival at the corpse cannot resume a hunt before recovery finishes");
deathController.ObserveRecovery("[RynthAi] Own corpse: recovered everything (3 items).",26);
deathController.Tick(27);Check(deathBot.State=="DEATH_WAIT","finished recovery still settles briefly");
deathBot.NativeRecoveryBusy=true;deathController.Tick(29);
Check(deathBot.State=="DEATH_WAIT","native navigation must release before Hunt restarts");
deathBot.NativeRecoveryBusy=false;deathController.Tick(30);Check(deathBot.State=="DEATH_READY","confirmed corpse recovery releases the existing native Hunt handoff");

var noDropBot=new FakeBot{Meta="MapHunt App",Running=true,State="CACHE_SEARCH"};
var noDropProfile=Profile();noDropProfile.Active=true;
var noDrop=new MapHuntController(noDropBot,noDropProfile,()=>{},()=>{});
noDrop.Tick(1);noDrop.ObserveVitals(true);noDrop.ObserveRecovery("You have retained all your items. You do not need to recover your corpse!",2);
noDrop.ObserveVitals(false);noDrop.Tick(5);noDrop.Tick(13);
Check(noDropBot.State=="DEATH_READY"&&!noDropBot.Commands.Any(s=>s.StartsWith("/ra owncorpse")),"a confirmed no-drop death returns to Hunt without a corpse trip");

var stopDeathBot=new FakeBot{Meta="MapHunt App",Running=true,State="CACHE_CONFIRM"};
var stopDeathProfile=Profile();stopDeathProfile.Active=true;stopDeathProfile.PendingPickup=new(10,11,1004101,1,0);
var stopDeath=new MapHuntController(stopDeathBot,stopDeathProfile,()=>{},()=>{});
stopDeath.Tick(1);stopDeath.ObserveVitals(true);stopDeathBot.Running=false;stopDeath.Tick(2);
stopDeath.ObserveRecovery("[RynthAi] You died — macro stopped (Stop Macro On Death is on).",2);
stopDeath.ObserveVitals(false);stopDeath.Tick(5);stopDeath.Tick(13);stopDeath.Tick(14);
Check(stopDeathBot.Commands.Count(s=>s=="/ra start")==1&&stopDeathProfile.Active&&stopDeathProfile.PendingPickup==null&&stopDeathProfile.SkippedPickups.Count==1&&
      stopDeathBot.Pvars["mh_mm_pickup_unresolved"]=="0","confirmed death stop restarts once and retires the interrupted currency pickup");

var userStopBot=new FakeBot{Meta="MapHunt App",Running=true,State="DIRECT_WAIT"};
var userStopProfile=Profile();userStopProfile.Active=true;
var userStop=new MapHuntController(userStopBot,userStopProfile,()=>{},()=>{});
userStop.Tick(1);userStop.ObserveVitals(true);userStop.ObserveManualStop();userStopBot.Running=false;userStop.Tick(2);
Check(!userStopProfile.Active&&!userStopBot.Commands.Contains("/ra start"),"explicit native stop cancels pending death recovery");
var other=new FakeBot{Meta="Other",Running=true};var old=Profile();old.Active=true;int autoPrepared=0;
var auto=new MapHuntController(other,old,()=>autoPrepared++,()=>{});auto.Begin(0,true);auto.Tick(1);
Check(other.Commands.Count==0&&autoPrepared==0&&auto.View.Phase=="Resume available","automatic resume never interrupts another running meta");
var unsupported=new FakeBot{Supported=false};var no=new MapHuntController(unsupported,Profile(),()=>throw new Exception("must not install"),()=>{});no.Begin(0);no.Tick(1);
Check(unsupported.Commands.Count==0&&no.View.Phase=="RynthAi interfaces unavailable","unsupported builds are explained without changing their DLL or starting actions");
var badFolder=new FakeBot();var install=new MapHuntController(badFolder,Profile(),()=>throw new IOException("bad path"),()=>{});
try{install.Begin(0);}catch(IOException){}
Check(badFolder.Commands.Count==0,"bad installation folder is detected before stopping any macro");
var timeoutBot=new FakeBot();var timeoutProfile=Profile();var timeout=new MapHuntController(timeoutBot,timeoutProfile,()=>{},()=>{});
timeout.Begin(0);timeout.Tick(16);timeout.Tick(17);
Check(timeout.View.Phase=="Startup not confirmed"&&!timeoutProfile.Active&&timeoutBot.Commands.Count==2,"failed meta load retains a clear explanation and does not stop a different meta");
var blankBot=new FakeBot();var blankProfile=Profile();var blank=new MapHuntController(blankBot,blankProfile,()=>{},()=>{});
blank.Begin(0);blankBot.Meta="MapHunt App";blank.Tick(.5);blankBot.Running=true;blank.Tick(16);
Check(blank.View.Phase=="Startup not confirmed"&&!blankBot.Running&&!blankProfile.Active,"blank/wrong workflow cannot masquerade as a running map hunt");
var eventBot=new FakeBot();var eventProfile=Profile();eventProfile.Active=true;eventProfile.Event=new("51.1|-84.0|0.2",5000,7,"ENCOUNTER");
var resume=new MapHuntController(eventBot,eventProfile,()=>{},()=>{});resume.Begin(0,true);eventBot.Meta="MapHunt App";resume.Tick(.5);eventBot.Running=true;eventBot.Vars["mh_schema"]="2";resume.Tick(1);
Check(eventBot.State=="ENCOUNTER"&&eventBot.Vars["tm_event_deadline"]=="5000"&&eventBot.Commands.Last()=="/ra start","nearby active event resumes after reconnect without extending its deadline");
var reviewBot=new FakeBot();reviewBot.Pvars["mh_mm_pickup_unresolved"]="1";var reviewProfile=Profile();reviewProfile.Event=eventProfile.Event;
var review=new MapHuntController(reviewBot,reviewProfile,()=>{},()=>{});review.Begin(0);reviewBot.Meta="MapHunt App";review.Tick(.5);reviewBot.Running=true;reviewBot.Vars["mh_schema"]="2";reviewBot.State="HOLD";review.Tick(1);
Check(reviewBot.State=="ENCOUNTER"&&reviewBot.Pvars["mh_mm_pickup_unresolved"]=="0"&&!reviewBot.Issued,"legacy pickup marker clears and the event resumes without replay");
reviewBot.Running=false;review.Tick(2);Check(!reviewProfile.Active,"native macro Stop also clears saved run intent");
Check(!MapHuntGeometry.TryCoordinates("1|2|0`]/quit",out _,out _)&&!MapHuntGeometry.TryCoordinates("NaN|2|0",out _,out _),"malformed checkpoint coordinates cannot become expressions");
Check(MapHuntGeometry.Approach("51.1|-84|0.2","51.1|-84|0.2")==null,"already-near cache does not create a route through its center");
string folder=Path.Combine(Path.GetTempPath(),"maphunt-app-tests-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
try
{
 var diagnostics=new MapHuntDiagnostics();
 for(int i=0;i<205;i++)diagnostics.Add("Cache diagnostic "+i.ToString("D3",CultureInfo.InvariantCulture));
 string export=diagnostics.Export(folder,"test");string[] lines=File.ReadAllLines(export);
 Check(lines.Length==203&&lines[3].EndsWith("005")&&lines[^1].EndsWith("204"),
       "diagnostic export contains only the latest 200 records");
 Check(diagnostics.Export(folder,"test")==export&&Directory.GetFiles(folder).Length==1,
       "export replaces the latest file without accumulating copies");
 string meta=Path.Combine(folder,"MetaFiles","MapHunt App.af");string nav=Path.Combine(folder,"NavProfiles","maphunt.nav");Directory.CreateDirectory(Path.GetDirectoryName(nav)!);File.WriteAllText(nav,"my route");
 MapHuntWorkflow.Install(folder,"first workflow");MapHuntWorkflow.Install(folder,"next workflow");
 Check(File.ReadAllText(meta)=="next workflow"&&File.ReadAllText(meta+".previous")=="first workflow"&&File.ReadAllText(nav)=="my route","only the app's workflow is installed, with a bounded backup; user nav is untouched");
 Check(MapHuntWorkflow.Folder("",meta,null)==folder,"RynthAi folder is discovered from its active meta path");
 string json=Path.Combine(folder,"profile.json");p.Preferences=new(true,30,130,3,true);p.Save(json);var loaded=MapHuntProfile.Load(json,"DreamWeave","Samm");
 Check(loaded.Preferences.Mesh&&loaded.Preferences.Close==30&&loaded.Preferences.Far==130&&loaded.Preferences.CombatLoot,"per-character preferences persist through a profile reload");
 bool mismatch=false;try{MapHuntProfile.Load(json,"DreamWeave","Toe");}catch(InvalidDataException){mismatch=true;}
 Check(mismatch,"a different character cannot inherit the saved run");
 File.WriteAllText(json,"malformed");bool malformed=false;try{MapHuntProfile.Load(json,"DreamWeave","Samm");}catch{malformed=true;}
 Check(malformed&&File.ReadAllText(json)=="malformed","unreadable settings remain intact for review");
 var replacement=new MapHuntProfile{Server="DreamWeave",Character="Samm",Preferences=new(true,30,130,5,true)};
 Directory.CreateDirectory(json+".tmp");
 bool writeFailed=false;
 try{replacement.BackUpAndRebuild(json);}catch(UnauthorizedAccessException){writeFailed=true;}catch(IOException){writeFailed=true;}
 Check(writeFailed&&File.ReadAllText(json)=="malformed","failed recovery preserves the original profile");
 Directory.Delete(json+".tmp");
 string backup=replacement.BackUpAndRebuild(json);
 var rebuilt=MapHuntProfile.Load(json,"DreamWeave","Samm");
 Check(File.ReadAllText(backup)=="malformed"&&rebuilt.Preferences.Threshold==5&&!rebuilt.Active&&rebuilt.Event==null&&rebuilt.PendingPickup==null,
       "explicit recovery preserves the original bytes and installs an inactive profile with imported preferences");
 bool refusedHealthy=false;
 try{replacement.BackUpAndRebuild(json);}catch(InvalidOperationException){refusedHealthy=true;}
 Check(refusedHealthy&&MapHuntProfile.Load(json,"DreamWeave","Samm").Preferences.Threshold==5,
       "recovery does not replace a healthy profile from a stale request");
}
finally{Directory.Delete(folder,true);}
if(args.Length>0)File.WriteAllText(args[0],System.Text.Json.JsonSerializer.Serialize(FakeBot.All.SelectMany(b=>b.Calls).Distinct().ToArray()));
Console.WriteLine($"All {checks} MapHunt app checks passed. Fake RynthAi only; no game/AI/Bridge calls.");

sealed class FakeBot:IMapHuntBot
{
 public static List<FakeBot> All=new();
 public FakeBot(){All.Add(this);}
 public string Meta="Other",State="HOLD";public bool Running{get;set;}public bool Supported{get;set;}=true;public bool MeshOk=true;public int MeshRequests;
 public Dictionary<string,string> Vars=new(),Pvars=new();public List<string> Commands=new(),Calls=new();public List<(double NS,double EW)> Goals=new();
 public bool NativeRecoveryBusy;
 public bool RecoveryBusy(double time)=>NativeRecoveryBusy;
 public void FinishMeshWalk(){}
 public string? MeshWalk(string folder,double north,double east){MeshRequests++;return MeshOk?"51.1|-84.0|0.2":null;}
 public uint OpenContainer{get;set;}=10;
 public uint Template(uint item)=>1004101;
 public bool IsCache(uint container)=>container==10;
 public bool Contains(uint container,uint item)=>container==10&&item==11;
 public bool Changed,Issued;
 public double Inventory;
 public Action? BeforeMove;
 public bool SourceChanged(MapHuntPickup pickup)=>Changed;
 public bool MoveCurrency(uint item){BeforeMove?.Invoke();Issued=true;return true;}
 public string? Setting(string n)=>null;
 public void Command(string s){Commands.Add(s);if(s=="/ra stop")Running=false;}
 public bool GoTo(double ns,double ew){Goals.Add((ns,ew));return true;}
 public string Evaluate(string s)
 {
  Calls.Add(s);
  if(s=="vtgetmeta[]")return Meta;if(s=="vtgetmetastate[]")return State;
  if(s.StartsWith("getinventorycountbytemplatetype["))return Inventory.ToString(CultureInfo.InvariantCulture);
  if(s is "rasetsetting[EnableNavigation,0]" or "rasetsetting[EnableLooting,1]" or "rasetsetting[LootOwnCorpse,1]" or "rasetsetting[TravelToOwnCorpse,1]")return "1";
  if(s.StartsWith("setvar[tm_cache_before_count,"))return "1";
  if(s.StartsWith("wobjectfindbyid[",StringComparison.Ordinal))return "0";
  if(s=="getunixtime[]")return "1000";
  if(s=="getcharvital_current[1]")return "100";
  if(s=="maraerecoverybusy[]")return "0";
  if(s=="getplayercoordinates[]")return "51.1|-84.0|0.2";
  if(s.StartsWith("coordinatedistanceflat["))return "1";
  if(s.StartsWith("maraemapwalk[")){MeshRequests++;return MeshOk?"1":"0";}
  if(s is "maraenavsave[]" or "maraenavmark[]" or "maraenavrestore[]")return "1";
  foreach(var pair in new[]{("getvar[",Vars),("getpvar[",Pvars)})if(s.StartsWith(pair.Item1)&&s.EndsWith(']'))return pair.Item2.GetValueOrDefault(s[pair.Item1.Length..^1],"0");
  if(s.StartsWith("testpvar["))return Pvars.ContainsKey(s[9..^1])?"1":"0";
  foreach(var pair in new[]{("setvar[",Vars),("setpvar[",Pvars)})if(s.StartsWith(pair.Item1)&&s.EndsWith(']')){string[] kv=s[pair.Item1.Length..^1].Split(',',2);pair.Item2[kv[0]]=kv[1].Trim('`');return "1";}
  if(s.StartsWith("vtsetmetastate[")){State=s[15..^1];return "1";}
  if(s.StartsWith("if[getpvar[mh_pt_cache_pickup_held]")||s.StartsWith("if[getpvar[mh_clear_held]")||s.StartsWith("if[getpvar[mh_nearby_chests_held]")||s=="vtsetsetting[EnableMeta,1]")return "1";
  throw new Exception("Unexpected expression: "+s);
 }
}

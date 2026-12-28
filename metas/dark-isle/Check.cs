using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections;
using System.Text.RegularExpressions;
var a=Assembly.LoadFrom(Path.Combine(AppContext.BaseDirectory,"RynthCore.Plugin.RynthAi.dll"));
Type T(string n)=>a.GetType("RynthCore.Plugin.RynthAi.Meta."+n,true);
var path=args[0];
if(path.EndsWith(".met")){
 var m=T("MetFileParser").GetMethod("Load").Invoke(null,new object[]{path});
 object Get(string n)=>m.GetType().GetProperty(n).GetValue(m);
 var output=T("AfFileWriter").GetMethod("SaveToString").Invoke(null,new[]{Get("Rules"),Get("EmbeddedNavs")});
 File.WriteAllText(path+".af",(string)output);
 return;
}
var root=Directory.GetParent(Path.GetDirectoryName(path)).FullName;
var text=File.ReadAllText(path);
void Require(bool value,string why){if(!value)throw new Exception(why);}
var parsed=T("AfFileParser").GetMethod("Load").Invoke(null,new object[]{path});
var parsedRules=(IList)parsed.GetType().GetProperty("Rules").GetValue(parsed);
Require(parsedRules.Count==Regex.Matches(text,@"(?m)^\s*IF:").Count,"native rule count mismatch");
Console.WriteLine("Native rules: "+parsedRules.Count);
var dict=(IDictionary)parsed.GetType().GetProperty("EmbeddedNavs").GetValue(parsed);
var loader=a.GetType("RynthCore.Plugin.RynthAi.LegacyUi.NavRouteParser",true).GetMethod("LoadFromLines");
int count=0,portals=0;
var rows=File.ReadAllLines(Path.Combine(root,"routes.csv")).Skip(1).ToArray();
Require(dict.Count==rows.Length,"missing segments");
foreach(var row in rows){
 var info=row.Split(',');
 var route=loader.Invoke(null,new object[]{dict[info[0]],(Action<string>)(msg=>throw new Exception(msg))});
 var pts=(IList)route.GetType().GetProperty("Points").GetValue(route);
 Require(pts.Count==int.Parse(info[2]),"Node count "+row);
 count+=pts.Count;
 for(int j=0;j<pts.Count;j++){
  var pt=pts[j];
  object prop(string key)=>pt.GetType().GetProperty(key).GetValue(pt);
  if(prop("Type").ToString()=="PortalNPC"){
   Require(j==pts.Count-1&&(string)prop("TargetName")==info[3],"bad portal "+row);
   portals++;
  }
 }
}
Require(portals==rows.Count(x=>x.Split(',')[3]!="walk"),"missing portal");
Console.WriteLine($"{dict.Count} segments, {count} nodes, {portals} portals");
var loot=Assembly.LoadFrom(Path.Combine(AppContext.BaseDirectory,"RynthCore.LootSdk.dll")).GetType("RynthCore.Loot.VTank.VTankLootParser",true);
var lootPath=Path.Combine(root,"LootProfiles","Dark Isle Quest.utl");
var profile=loot.GetMethod("Load",new[]{typeof(string)}).Invoke(null,new object[]{lootPath});
var rules=(IEnumerable)profile.GetType().GetProperty("Rules").GetValue(profile);
Require(rules.Cast<object>().Count()==1,"loot rule");
var rx=new Regex(File.ReadAllLines(lootPath)[7]);
foreach(var item in new[]{"Locked Gate Key","Swamp Stone","Pyreal Mote","Yellow Jewel","Sezzherei's Lair","Pyreal Bar"})Require(rx.IsMatch(item),item);
Require(!rx.IsMatch("Slimy Key")&&!rx.IsMatch("Trade Note (50,000)"),"loot scope");
var t=T("ExpressionEngine");var engine=Activator.CreateInstance(t,new object[]{null});
string E(string x)=>(string)t.GetMethod("Evaluate").Invoke(engine,new object[]{x});
void Check(string x,string exp){var got=E(x);Require(got==exp,x+" returned "+got+" expected "+exp);}
string State(string name)=>text.Split("STATE: {"+name+"} ~~ {")[1].Split("~~ }")[0];
string First(string name)=>Regex.Match(State(name),@"IF: Expr \{(.*?)\}").Groups[1].Value;
foreach(var (id,name,want) in new[]{("1342177480","Samm","1"),("1342178333","Toe","1"),("1342177480","Toe","0"),("42","Samm","0")})
 Check(First("Default").Replace("wobjectgetid[wobjectgetplayer[]]",id).Replace("wobjectgetname[wobjectgetplayer[]]",((char)96)+name+((char)96)),want);
string[] Cond(string s)=>Regex.Matches(State(s),@"IF: Expr \{(.*?)\}").Cast<Match>().Select(m=>m.Groups[1].Value).ToArray();
Require(!State("Materials").Contains("Craft")&&State("Materials").Contains("SetState {BarTown}"),"bar supply path");
Require(!text.Contains("SetState {FarmMotes}")&&State("FarmMotes").Contains("SetState {Craft}"),"manual mote entry only");
var bar=First("BarSupply");
Require(bar.Contains("Pyreal Bar")&&State("BarSupply").Contains("SetState {Prep}"),"bar continuation");
foreach(var x in new[]{"0","1"})Check(Regex.Replace(bar,@"getitemcountininventorybynamerx\[.*?\]",x),x);
foreach(var line in Cond("Materials")){
 var itemRx=Regex.Match(line,@"getitemcountininventorybynamerx\[.*?\]");
 if(itemRx.Success){Check(line.Replace(itemRx.Value,"0"),"1");Check(line.Replace(itemRx.Value,"1"),"0");}
}
var flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
string radius="0.1875",lootRadius="0.041667";
t.GetProperty("VtOptionGetter",flags).SetValue(engine,(Func<string,string>)(k=>k=="CorpseApproachRange"?lootRadius:radius));
t.GetProperty("VtOptionSetter",flags).SetValue(engine,(Func<string,string,bool>)((k,v)=>{if(k=="CorpseApproachRange"){lootRadius=v=="60"?"0.25":v;return true;} radius=v=="5"?"0.020833":v=="30"?"0.125":v; return k=="AttackDistance";}));
void Range(string state,string want){
 foreach(Match m in Regex.Matches(State(state),@"DoExpr \{([^}]+)\}"))
   if(m.Value.Contains("CorpseApproachRange")||m.Value.Contains("DIF_Patrol")||m.Value.Contains("AttackDistance")||m.Value.Contains("DIF_TravelRange"))
    E(m.Groups[1].Value.Replace("pvar[","var["));
 Require(radius==want,state+" wrong range "+radius);
}
Range("Metos","0.020833");Range("MetosP1","0.020833");Range("Motes","0.1875");Range("Nest","0.020833");Range("Ward","0.1875");Range("Beyond","0.020833");Range("Exit","0.1875");
foreach(string state in new[]{"PickRadiant","PickDazzling","PickBrilliant","Ward"}){
 var c=Cond(state)[0];
 var test=Regex.Replace(c,@"wobjectfindallinventorybynamerx\[.*?\]","listcreate[101]");
 test=Regex.Replace(test,@"getpvar\[DIF_Old\w+\]","listcreate[101]");
 Check(test,"0");Check(test.Replace("listfilter[listcreate[101]","listfilter[listcreate[101,102]"),"1");
}
foreach(var (s,n) in new[]{("CaulLink","MarketToMine"),("AerlintheLink","AerlintheMarket")}){
 var supply=State(s+"Supply");var cast=State(s+"Cast");
 Require(supply.Contains("Stamped Marketplace Gem")&&supply.Contains("SetState {"+s+"Cast}")&&supply.Contains("SetState {"+n+"}"),"Supply "+s);
 Require(cast.Contains("getplayerlandblock[]==458752")&&cast.Contains("actiontryuseitem[")&&cast.Contains("DIF_Try]>=25")&&cast.Contains("PSecsInStateGE 105"),"gem guard "+s);
 var gemRx=Regex.Match(Cond(s+"Supply")[1],@"getitemcountininventorybynamerx\[.*?\]");
 Check(Cond(s+"Supply")[1].Replace(gemRx.Value,"0"),"0");
 Check(Cond(s+"Supply")[1].Replace(gemRx.Value,"1"),"1");
}
foreach(var (state,lb,coords,next) in new[]{("CaulLinkCast",0x01f5,"93.49742|-100.94167|0","MarketToMine"),("AerlintheLinkCast",0x01f5,"93.49742|-100.94167|0","AerlintheMarket"),("WalkMarketToMine",0x01c9,"58.72417|-100.84625|0","MineToCaul"),("WalkAerlintheMarket",0x01c9,"58.72417|-100.84625|0","MineToAerlinthe"),("WalkMineToCaul",0x0904,"-97.96417|-94.7025|0.36467","CaulStart"),("WalkMineToAerlinthe",0xbae8,"84.0875|47.2|0.10835","Beach")}){
 var cond=Regex.Match(State(state),@"Expr \{(.*?getplayerlandblock.*?coordinatedistancewithz.*?)\}").Groups[1].Value;
 string sample=cond.Replace("getplayercoordinates[]",(char)96+coords+(char)96).Replace("isportaling[]","0").Replace("getcharvital_current[1]","500");
 Check(sample.Replace("getplayerlandblock[]",((long)lb*65536).ToString()),"1");
 Check(sample.Replace("getplayerlandblock[]","458752"),"0");
 Require(State(state).Contains("SetState {"+next+"}"),"route mismatch "+state);
}
Require(!Regex.IsMatch(text,@"Trade Note|Garaena|Singularity Bore|2943\]|/mp\}"),"unwanted fallback");
var landing=Regex.Match(State("Landing"),@"Expr \{(.*?coordinategetns.*?)\}").Groups[1].Value;
string At(string coords)=>landing.Replace("isportaling[]","0").Replace("getcharvital_current[1]","500").Replace("getplayercoordinates[]",(char)96+coords+(char)96);
Check(At("85.2|57.6|0"),"1");Check(At("80.2|59.4|0"),"0");Check(At("-34.79|-101.68|-0.27"),"0");
foreach(Match m in Regex.Matches(text,@"ChatMatch \{(.*)\}"))new Regex(m.Groups[1].Value);
Require(!Regex.IsMatch(text,@"(?i)MapHunt|/ub |/mp\}|/ls\}|/logout|/hom\}|/a |/s |/lua |/vt meta load|/vt vendor|autosalvage"),"prohibited action");
foreach(string n in new[]{"PickRadiant","PickDazzling","PickBrilliant","Ward","BurLizk","Landing","FinalToken","Unlock","Open","Lanaith"}){
 var s=State(n);
 Require(s.Contains("PSecsInStateGE"),"no deadline "+n);
 if(n!="Unlock")Require(s.Contains("SetState {"+n+"}"),"retry not armed "+n);
}
foreach(var pair in new[]{("5","0"),("6","1"),("12","1")})Check(pair.Item1+"-0>=6",pair.Item2);
Require(State("Landing").Contains("DIF_Done,1")&&Regex.Matches(text,"DIF_Done,1").Count==1,"landing guard");
Require(State("Exit").Contains("DIF_TravelRange")&&State("Exit").Contains("EnableMeta"),"exit");
Console.WriteLine("Rynth parser, loot rule, identity, retry, exit and landing checks passed.");

var cls=loot.GetTypeInfo().Assembly.GetType("RynthCore.Loot.AcObjectClass",true);
Require(Convert.ToInt32(Enum.Parse(cls,"Monster"))==5,"monster class");
foreach(var row in rows){
 string name=row.Split(',')[1];
 bool farm=name.StartsWith("JewelJoin")||name.StartsWith("StoneJoin")||Regex.IsMatch(name,"^(StoneEdge|Stones|Motes|Jewels[0-9]*|Fallen|FlameHunt|FlameBack|WaterHunt|WaterBack)(Back)?$");
 Require(State(name).Contains("EnableCombat"+(char)96+","+(farm?"true":"false")+"]"),"Combat mismatch "+name);
}
foreach(var name in new[]{"PickRadiant","PickDazzling","PickBrilliant","Ward","BurLizk","Spire","Recover","Exit"})
 Require(State(name).Contains("EnableCombat"+(char)96+",true]"),"Combat restore "+name);
foreach(var name in new[]{"WalkStones","WalkStonesBack","WalkStoneEdge"}){
 var body=State(name);
 Require(body.Contains("Swamp Stone")&&body.IndexOf("SetState {Prep}")<body.IndexOf("PSecsInStateGE 1"),"stone priority "+name);
 Require(!body.Contains("DIF_Hunting")&&!body.Contains("EmbedNav"),"no repeated nav loads");
}
Require(State("WalkStones").Contains("SetState {StonesBack}")&&State("WalkStonesBack").Contains("SetState {Stones}"),"patrol loop");
string[] Patrol(string name){
 var nav=rows.Select(x=>x.Split(',')).Single(x=>x[1]==name)[0];
 return text.Split("NAV: "+nav+" once")[1].Split("~~ }")[0].Split('\n').Where(x=>x.Contains("pnt ")).ToArray();
}
var forward=Patrol("Stones");
Require(forward.Length==47&&forward.Reverse().SequenceEqual(Patrol("StonesBack")),"retrace");
Require(Patrol("StoneRun135").Last()==Patrol("StoneEdge").First()&&Patrol("StoneEdge").Last()==forward.First(),"joins");
Range("StoneRun1","0.020833");Range("StoneEdge","0.125");
Range("Stones","0.125");Range("StonesBack","0.125");
Require(lootRadius=="0.25","stone loot "+lootRadius);
Range("WalkStonesBack","0.1875");Require(lootRadius=="0.041667","restore "+lootRadius);
foreach(var dest in new[]{"Recover","Exit","Default","WalkJewels38"}){
 Range("JewelJoin6","0.125");Range("Jewels38","0.125");Range("Jewels","0.125");
 Require(lootRadius=="0.25","jewel loot");Range(dest,"0.1875");Require(lootRadius=="0.041667","restore "+dest);
}
radius="0.1";lootRadius="0.3";Range("Jewels","0.1");Range("Recover","0.1");Require(lootRadius=="0.3","wide loot");
string Leg(int i)=>i%52==0?"Jewels":"Jewels"+i;
int[] legs={0,12,26,38,52};
for(int i=0;i<52;i+=2){
 var start=legs.Last(x=>x<=i);var end=legs.First(x=>x>i);
 var id=i==start?Leg(i):"JewelJoin"+i;
 var walk=State("Walk"+id);
 Require(Patrol(id).Length==end-i+1&&Patrol(id).SequenceEqual(Patrol(Leg(start)).Skip(i-start))&&Patrol(id).Last()==Patrol(Leg(end)).First(),"join "+id);
 Require(walk.Contains("SetState {"+Leg(end)+"}")&&walk.Contains("Yellow Jewel")&&walk.Contains("SetState {Prep}")&&walk.IndexOf("SetState {Prep}")<walk.IndexOf("PSecsInStateGE 1"),"jewel loop "+id);
}
Console.WriteLine("Travel, combat, pickup priority, joins and 47-point patrol tests passed.");

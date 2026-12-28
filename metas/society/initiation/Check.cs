using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections;
using System.Text.RegularExpressions;
var a=Assembly.LoadFrom(Path.Combine(AppContext.BaseDirectory,"RynthCore.Plugin.RynthAi.dll"));
Type T(string n)=>a.GetType("RynthCore.Plugin.RynthAi.Meta."+n,true);
var t=T("ExpressionEngine");
var engine=Activator.CreateInstance(t,new object[]{null});
string E(string x)=>(string)t.GetMethod("Evaluate").Invoke(engine,new object[]{x});
void Check(string x,string expected){
    var v=E(x);
    if(v!=expected)throw new Exception(x+" gave "+v+" instead of "+expected);
}
Check("listcount[listfilter[listcreate[111,222],`listcontains[listcreate[111],$1]==0`]]","1");
Check("listgetitem[listfilter[listcreate[111,222],`listcontains[listcreate[111],$1]==0`],0]","222");
Check("coordinatedistancewithz[`13.6|0.7|0`,`13.6|0.7|0`]","0");
Check("coordinatedistancewithz[`13.6|0.7|0`,`0.7|13.6|0`]>100","1");
var old="[WorldObject] 0x80000001: Tenets of the Radiant Blood";
var fresh="[WorldObject] 0x80000002: Tenets of the Radiant Blood";
E($"setvar[baseline,listcreate[`{old}`]]");
Check($"listcount[listfilter[listcreate[`{old}`],`listcontains[getvar[baseline],$1]==0`]]","0");
Check($"listgetitem[listfilter[listcreate[`{old}`,`{fresh}`],`listcontains[getvar[baseline],$1]==0`],0]",fresh);
var source=File.ReadAllText(args[0]);
string State(string name)=>source.Split("STATE: {"+name+"} ~~ {")[1].Split("~~ }")[0];
void Require(bool ok,string why){if(!ok)throw new Exception(why);}
var actor=Regex.Match(State("Default"),@"IF: Expr \{(.*?)\}").Groups[1].Value;
foreach(var (id,name,want) in new[]{("1342177480","Samm","1"),("1342178333","Toe","1"),("1342177480","Toe","0"),("42","Samm","0")})
    Check(actor.Replace("wobjectgetid[wobjectgetplayer[]]",id).Replace("wobjectgetname[wobjectgetplayer[]]",((char)96)+name+((char)96)),want);
foreach(Match m in Regex.Matches(source,@"ChatMatch \{(.*)\}"))new Regex(m.Groups[1].Value);
bool Matches(string state,string msg)=>Regex.Matches(State(state),@"ChatMatch \{(.*)\}").Cast<Match>().Any(m=>Regex.IsMatch(msg,m.Groups[1].Value));
string who="Ayesha of the Radiant Blood tells you, ";
Require(Matches("Flag",who+"carry the Corrupted Mana Shard safely")&&!Matches("Flag",who+"task for you"),"flag");
Require(Matches("Give",who+"Welcome to the Society of the Radiant Blood!")&&!Matches("Give",who+"carry the Corrupted Mana Shard safely"),"welcome");
Require(State("Give").Contains("RBI_Sent]==0") && State("Give").Contains("too busy") && State("Check").Contains("Prior submission unresolved"),"give guard");
Require(State("Plan").IndexOf("TownA")<State("Plan").IndexOf("TownC"),"shard priority");
Require(State("Door").Contains("wobjectgetisdooropen") && State("Open").Contains("wobjectgetisdooropen"),"door");
Require(!Regex.IsMatch(source,"Arturus|Eldrytch|equip|/lua |/ub |/logout|Peace",RegexOptions.IgnoreCase),"unexpected dependency");
Require(State("Retry").Contains("RBI_Recovery]>=1") && State("Exit").Contains("RBI_TravelRange"),"recovery");
var parsed=T("AfFileParser").GetMethod("Load").Invoke(null,new object[]{args[0]});
var dict=(IDictionary)parsed.GetType().GetProperty("EmbeddedNavs").GetValue(parsed);
var loader=a.GetType("RynthCore.Plugin.RynthAi.LegacyUi.NavRouteParser",true).GetMethod("LoadFromLines");
int[] counts={0,9,8,5,126,113,98,2};
if(dict.Count!=7)throw new Exception("Expected seven route segments");
foreach(DictionaryEntry it in dict){
    int id=int.Parse(it.Key.ToString().Substring(3));
    var route=loader.Invoke(null,new object[]{it.Value,(Action<string>)(msg=>throw new Exception(msg))});
    var pts=(IList)route.GetType().GetProperty("Points").GetValue(route);
    if(pts.Count!=counts[id])throw new Exception("Point count mismatch "+id);
    var portals=pts.Cast<object>().Select(x=>(string)x.GetType().GetProperty("TargetName").GetValue(x)).Where(x=>!String.IsNullOrEmpty(x)).ToArray();
    var expected=id switch {1=>"Portal to Zaikhal",3=>"Sawato Portal",4=>"Corrupted Catacombs",_=>""};
    if(String.Join("|",portals)!=expected)throw new Exception("Portal name mismatch "+String.Join("|",portals));
    Console.WriteLine(it.Key+" "+pts.Count+" points, "+portals.Length+" portal uses");
}
Console.WriteLine("Offline expression tests passed");

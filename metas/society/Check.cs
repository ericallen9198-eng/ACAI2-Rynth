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
foreach(var (state,next) in new[]{("PrepareRecall","Forge"),("PrepareHunt","Route02")}){
    string first=State(state).Split("IF: Always")[0];
    string condition=Regex.Match(first,@"IF: Expr \{(.*?)\}").Groups[1].Value;
    Check(condition.Replace("wobjectgetid[wobjectgetplayer[]]","1342177480"),"1");
    Check(condition.Replace("wobjectgetid[wobjectgetplayer[]]","1342178333"),"0");
    if(!first.Contains("SetState {"+next+"}") || first.Contains("DailyGear") || first.Contains("equip"))
        throw new Exception("Samm must bypass weapon management");
}
if(State("GiveBook").IndexOf("setpvar[IRB_BookSent,1]")<0 ||
   State("GiveBook").IndexOf("setpvar[IRB_BookSent,1]")>State("GiveBook").IndexOf("actiontrygiveitem") ||
   !State("GiveBook").Contains("getpvar[IRB_BookSent]==0") ||
   !State("Reconcile").Contains("getpvar[IRB_BookSent]==1"))throw new Exception("Book guard");
Check("1==1 && 1==0","0");
const string reminder="Jondor Torgren tells you, \"If you have a manifesto that you would be willing to allow me to copy, I will reward you with practical knowledge. Just hand it over to me for a few moments and I'll be quite happy.\"";
var ack=Regex.Match(State("TalkJondor"),@"ChatMatch \{(.*)\}").Groups[1].Value;
if(!ack.Contains("manifesto") || !Regex.IsMatch(reminder,ack)
    || !Regex.IsMatch("Jondor Torgren tells you, I am a simple scholar",ack)
    || Regex.IsMatch(reminder.Replace("Jondor Torgren","Another NPC"),ack)
    || Regex.IsMatch("Jondor Torgren tells you, come back later",ack)
    || !State("TalkJondor").Split("SetState {PrepareRecall}")[0].Contains(ack)
    || !State("TalkJondor").Contains("SetState {PrepareRecall}"))
    throw new Exception("Jondor pre-book acknowledgement regression");
foreach(Match m in Regex.Matches(State("GiveBook"),@"ChatMatch \{(.*)\}"))
    if(Regex.IsMatch(reminder,m.Groups[1].Value))throw new Exception("Reminder matched book exchange");
var flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
string radius="0.125";
t.GetProperty("VtOptionGetter",flags).SetValue(engine,(Func<string,string>)(k=>radius));
t.GetProperty("VtOptionSetter",flags).SetValue(engine,(Func<string,string,bool>)((k,v)=>{
    radius=v=="5"?"0.020833":v;
    return k=="AttackDistance";
}));
void Range(string state,string expected){
    foreach(Match m in Regex.Matches(State(state),@"DoExpr \{([^}]+)\}"))
        if(m.Value.Contains("AttackDistance")||m.Value.Contains("IRB_TravelRange"))
            E(m.Groups[1].Value.Replace("pvar[","var["));
    if(radius!=expected)throw new Exception(state+" range "+radius+" expected "+expected);
}
foreach(var end in new[]{"Route03","Recover","Exit","Default"}){
    foreach(var leg in new[]{"01","02","04","05","06"})Range("Route"+leg,"0.020833");
    Range(end,"0.125");
}
radius="0.0125";
Range("Route02","0.0125");
Range("Exit","0.0125");
foreach(Match m in Regex.Matches(source,@"ChatMatch \{(.*)\}"))new Regex(m.Groups[1].Value);
foreach(var key in new[]{"IRB_OldHead","IRB_OldLetter","IRB_OldBook"})
    if(Regex.Matches(source,"setpvar\\["+key+",").Count!=1)throw new Exception("Inventory baseline reset");
var parsed=T("AfFileParser").GetMethod("Load").Invoke(null,new object[]{args[0]});
var dict=(IDictionary)parsed.GetType().GetProperty("EmbeddedNavs").GetValue(parsed);
var loader=a.GetType("RynthCore.Plugin.RynthAi.LegacyUi.NavRouteParser",true).GetMethod("LoadFromLines");
int[] counts={0,9,7,48,15,11,10,46,79,9,60,9,7};
if(dict.Count!=12)throw new Exception("Expected twelve route segments");
foreach(DictionaryEntry it in dict){
    int id=int.Parse(it.Key.ToString().Substring(3));
    var route=loader.Invoke(null,new object[]{it.Value,(Action<string>)(msg=>throw new Exception(msg))});
    var pts=(IList)route.GetType().GetProperty("Points").GetValue(route);
    if(pts.Count!=counts[id])throw new Exception("Point count mismatch "+id);
    var portals=pts.Cast<object>().Select(x=>(string)x.GetType().GetProperty("TargetName").GetValue(x)).Where(x=>!String.IsNullOrEmpty(x)).ToArray();
    var expected=id switch {1 or 6 or 11=>"Portal to Zaikhal",7=>"Sharvale Portal",8=>"Halls of Metos",9=>"Surface Portal",_=>""};
    if(String.Join("|",portals)!=expected)throw new Exception("Portal name mismatch "+String.Join("|",portals));
    Console.WriteLine(it.Key+" "+pts.Count+" points, "+portals.Length+" portal uses");
}
Console.WriteLine("Offline expression tests passed");

using RynthIntelligence;
static class Routes {
 public static void Test(Action<bool,string> check,Notice start,Notice won,Notice npc){
   check(!Dereth.Suggest(start).Review,"town drop");
   check(Dereth.Suggest(start with{Place="Mansion"}).Review,"special location");
   check(Dereth.Suggest(start with{Coordinates="39.2N, 75.3W"}).Review,"conflicting drop");
   check(Plan.Next(npc,new(CaptainReceipt:true))==Step.Resume,"NPC payout");
   check(Plan.Next(npc,new())==Step.InspectReward,"verify NPC");
   Pose tn=new(0x00070133,60,-70);
   Pose near=new(0xA9B40001,132,60);
   check(Guidance.Describe(start,tn,false).Contains("Holtburg portal"),"network");
   check(Guidance.Describe(start,default,false).Contains("Waiting"),"portal transition");
   check(Guidance.Describe(start,tn,true).Contains("respawn"),"death");
   check(!Guidance.Describe(won,tn,false).Contains("portal"),"no travel after end");
   check(Guidance.Describe(start,new(0x79E9011D,0,0),false).Contains("Interior"),"dungeon");
   check(Guidance.Describe(start,new(0x80800001,0,0),false).Contains("Distant"),"far");
   check(Math.Abs(near.North-42.3)<.001&&Math.Abs(near.East-33.8)<.001,"radar coordinates");
   check(Guidance.Describe(start,near,false).Contains("0 yd"),"at site");
   check(Guidance.Describe(start with{Place="Mansion"},tn,false).Contains("Verify"),"unverified");
   Pose west=near with {X=92};
   check(Approach.Local(start,west,out var delta)&&Math.Abs(delta.X-40)<.01,"local east approach");
   check(!Approach.Local(won,near,out _)&&!Approach.Local(start,tn,out _),"only active outdoors");
   check(Approach.Label(west,delta,"[]",_=>default).StartsWith("E  40 yd"),"compass");
   check(Approach.Label(west,delta,"",_=>default).Contains("incomplete"),"unavailable");
   check(Approach.Label(west,delta,"[9,12]",id=>id==12?west with{X=110}:default).Contains("avoid"),"portal after unknown");
   check(Approach.Label(west,delta,"[9]",_=>west with{X=91}).Contains("no portal"),"depart pad");
   check(Approach.Label(west,delta,"[9]",_=>west with{X=110,Y=70}).Contains("no portal"),"off line");
   check(Approach.Label(west,default,"[]",_=>default).Contains("unverified"),"no false credit");
   var walks=NetworkGuide.Routes;
   check(walks.Count==196&&walks.DistinctBy(w=>(w.Town,w.Arrival)).Count()==196,"all routes");
   check(walks.All(w=>w.Points.Length>=2&&w.Points.All(v=>float.IsFinite(v.X)&&float.IsFinite(v.Y))),"usable geometry");
   foreach(var walk in walks.Where(w=>w.Town=="Holtburg")){
       var g=new NetworkGuide();
       var a=new Pose(walk.Cell,walk.Points[0].X,walk.Points[0].Y);
       check(g.Describe(start,a,false).Contains(walk.Arrival),"select "+walk.Arrival);
       var end=new Pose(0x00070124,walk.Points[^1].X,walk.Points[^1].Y);
       check(g.Describe(start,end,false).Contains("verify destination"),"portal end");
       check(g.Describe(start,end,true).Contains("respawn"),"dead");
       check(g.Describe(start,end,false).Contains("unknown"),"reset approach");
       check(g.Describe(start,tn,false).Contains("A1"),"new entry");
       check(g.Describe(start,new(0x00070124,150,-150),false).Contains("off route"),"lost path");
       check(!g.Describe(won,tn,false).Contains("portal"),"terminal");
       check(g.Describe(null,tn,false)=="","clear");
   }
   var log=new Opening();int reads=0;
   string Read()=> (++reads).ToString();
   check(log.Observe(start,Read)=="1"&&log.Observe(start,Read)=="1","capture once");
   check(log.Observe(won,Read)=="1"&&log.Observe(won,Read)=="","no late capture");
   check(log.Observe(start,Read)=="2"&&log.Observe(start with{At=start.At.AddHours(1)},Read)=="3","new and expired");
   check(log.Observe(start with{Phase=Phase.Review},Read)==""&&reads==3,"no review capture");
   check(Opening.Label("MapHunt App.af","ENCOUNTER")=="MapHunt App.af / ENCOUNTER","checkpoint label");
   foreach(var name in new[]{"Samm","Toe"}){
     var a=new Activity(name,Guid.NewGuid(),name=="Toe"?"MapHunt":"Quest","stage 3");
     var o=new Outing(a,start);
     var paid=new Evidence(CrateReceived:true,XpReceived:true);
     check(o.Resume(name,a.Session,paid)==null,"no premature resume");
     check(o.Update(won)&&!o.Update(start),"no reopening");
     check(o.Resume(name,Guid.NewGuid(),paid)==null,"other session");
     check(o.Resume("Keyfer",a.Session,paid)==null,"other character");
     check(o.Resume(name,a.Session,paid)==a&&o.Resume(name,a.Session,paid)==null,"restore once");
   }
 }
}





using RynthIntelligence;
using ACAI2.Protocol;
static class Trips{
    public static void Test(Action<bool,string> check,Notice start,Notice won){
        var t=start.At;
        Pose far=new(0x80800001,0,0),tn=new(0x00070133,60,-70),near=new(0xA9B40001,132,60);
        Travel trip=new();
        void Begin(){
            trip=new();trip.Arm(t);trip.Signal(start,t,0);
        }
        Move Step(long ms,Pose where,bool running=false,bool walking=false,bool dead=false,bool portal=false)
            =>trip.Tick(ms,where,portal,dead,running,walking);
        trip.Signal(start,t,0);
        check(!trip.Live,"default observer");
        trip.Arm(t);trip.Signal(start,t.AddMinutes(1),0);
        check(!trip.Live&&trip.Armed,"stale");
        foreach(var bad in new[]{start with{Place="Mansion"},start with{Channel="Allegiance"},won,
            start with{Phase=Phase.Review},start with{Objective="Open event • objective unknown"},start with{At=t.AddSeconds(-1)}})
            trip.Signal(bad,t,0);
        check(!trip.Live&&trip.Armed,"disallowed announcements");
        trip.Signal(start,t,0);
        check(trip.Live&&!trip.Armed&&trip.Target?.Coords=="42.3N, 33.8E","fresh launch");
        check(Step(0,far,true)==Move.Pause,"pause");
        check(Step(750,far)==Move.None&&Step(1400,far)==Move.Recall,"wait for pause");
        trip.Signal(start,t,1500);
        check(Step(2000,far)==Move.None&&Step(3000,tn,portal:true)==Move.None,"no repeated recall");
        check(Step(4000,tn)==Move.Portals&&Step(4500,tn)==Move.Go,"Town Network exit");
        check(Step(9000,tn,walking:true)==Move.None,"walk active");
        check(Step(12000,near,walking:true)==Move.Stop&&!trip.Live&&trip.Status.StartsWith("Arrived"),"arrival");
        trip.Signal(start,t,14000);
        check(!trip.Live,"one shot");
        Begin();check(Step(0,far,walking:true)==Move.None&&!trip.Live,"other trip");
        Begin();check(Step(0,near,true)==Move.None&&!trip.Live,"already there");
        Begin();check(Step(0,near with{X=62})==Move.Go,"local shortcut");
        check(trip.Finish("cancel")==Move.Stop&&trip.Finish("cancel")==Move.None,"single cancel");
        Begin();check(Step(0,far)==Move.Recall&&Step(18000,far)==Move.Recall&&Step(36000,far)==Move.None&&!trip.Live,"recall limit");
        Begin();Step(0,tn);Step(500,tn);trip.Signal(won,t,800);
        check(Step(900,tn)==Move.Stop&&!trip.Live,"victory stops travel");
        Begin();Step(0,tn);Step(500,tn);
        check(Step(5000,tn,walking:true,dead:true)==Move.Stop,"death release");
        check(Step(6000,far)==Move.None&&Step(7600,far)==Move.Recall,"respawn return");
        Begin();Step(0,tn);Step(500,tn);
        check(Step(28000,tn,walking:true)==Move.Stop&&!trip.Live,"stall");
        Begin();Step(0,tn);Step(500,tn);Step(6000,tn);
        check(Step(7500,tn)==Move.Go&&Step(12500,tn)==Move.None&&!trip.Live,"bounded retry");
        Begin();check(Step(180001,far)==Move.None&&!trip.Live,"deadline");
        Begin();check(trip.Tick(0,far,false,false,true,null)==Move.None&&!trip.Live,"missing nav");
        Begin();Step(0,far,true);
        check(Step(1500,far,true)==Move.None&&!trip.Live,"failed pause");
        var special=Announcements.Parse(DreamWeaveEventParser.TulmadaRally,t)!;
        check(Destination.From(special)?.Coords=="58.5N, 10.3W","valley landing");
        trip=new();trip.Signal(start,t.AddMinutes(1),0,true);
        check(trip.Live,"manual go");
    }
}

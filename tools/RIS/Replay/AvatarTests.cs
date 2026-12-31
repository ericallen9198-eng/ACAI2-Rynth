using RynthIntelligence;
static class AvatarTests {
 public static void Run(Action<bool,string> check){
    foreach(var s in new[]{"[Allegiance] Gones says, \"Avatar at mansion in 5 mins\"","[Allegiance] Gones says, \"avatar!\"","[Allegiance Event] Defend your Allegiance Avatar!"})
        check(AvatarWatch.Signal(s,false)!="","call");
    foreach(var s in new[]{"[Allegiance] Gones says, \"no avatar today\"","[Allegiance] Gones says, \"Avatar tomorrow?\"","[Allegiance] Someone says, \"Gones says, Avatar up\"","[Allegiance Event] Avatar defeated","[World Event] Avatar now","[Allegiance] Gones says, \"Avatar now\"\n/tn","[Allegiance] Gones says, \"absorption now\""})
        check(AvatarWatch.Signal(s,false)=="","ignore");
    var a=new AvatarWatch{Until=2700000};
    check(Enumerable.Range(0,500).Count(_=>a.ReserveLine())==160,"log cap");
    var log=new List<string>();
    a.Sample(false,false,77,log.Add);a.Sample(true,false,77,log.Add);a.Sample(true,true,0,log.Add);
    a.Sample(null,true,0,log.Add);a.Sample(false,false,88,log.Add);
    check(a.Waiting&&a.Deaths==1&&a.Ports==1,"death hold");
    a.Sample(false,true,0,log.Add);a.Sample(false,false,77,log.Add);
    check(!a.Waiting&&a.Ports==2,"return");
    var cast=AvatarWatch.Signal("You cast Armor Other VII on Allegiance Avatar, refreshing Armor Other VII",true);
    a.Cue(cast,1);a.Cue(cast,2);
    check(a.Casts.Count==1,"unique cast");
    check(AvatarWatch.Signal("[Fellowship] Someone says, \"stam pls\"",true)=="Stamina mention","no transcript");
    check(AvatarWatch.Signal("You receive a Reward Crate.",false)=="","idle");
    a.Cue(AvatarWatch.Signal("You receive a Reward Crate.",true),100);
    check(a.Until==90100,"wrap up");
 }
}

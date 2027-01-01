using RynthIntelligence;
static class DefenseTests {
 public static void Run(Action<bool,string> check,Notice start){
    Field f=new();
    check(f.Limit==12,"default");
    f.Boundary([(9,1),(9,2),(9,3),(9,4)]);
    check(f.Wisps==0,"cluster");
    void Ring(double radius)=>f.Boundary(Enumerable.Range(0,8).Select(i=>(radius*Math.Cos(i*Math.PI/4),radius*Math.Sin(i*Math.PI/4))).ToList());
    Ring(20);check(f.Limit==15&&f.Wisps==8,"margin");
    f.Boundary([]);check(f.Limit==12&&f.Wisps==0,"lost markers");
    Ring(35);
    check(!f.Outside(29)&&f.Outside(39)&&f.ShouldFight(false),"fight within large wisp ring without lock");
    f.Boundary([]);
    check(!f.Outside(29),"missing marker scan does not pull to spawn");
    check(!new Field().Outside(24),"no tight fallback leash");
    var captain=new Field(); captain.GuardCaptain();
    check(!captain.ShouldFight(false)&&captain.ShouldFight(true)&&captain.Outside(9),"captain remains protected");
    Ring(9);check(f.Limit==5,"small ring");
    var mob=new Enemy(11,"Burun Warrior",400,4,3);
    check(f.Score(mob)<0,"wait for start");
    f.Started=true;f.Factions=Field.Families("Slay at Town (1N, 2E) - the Buruns and the Shadows pour in!");
    check(f.Score(mob)>0,"family");
    check(f.Pick([mob with{Center=10}],0,22)==null,"no chase");
    foreach(var name in new[]{"Town Bunny","Burun's Mule","Wisp","Allegiance Avatar","Wild Rat"})
        check(f.Score(mob with{Name=name})<0,name);
    f.Before.Add(11);check(f.Score(mob)<0,"baseline");f.Before.Clear();
    check(f.Pick([mob,mob with{Id=12,Level=600}],0,22)?.Id==12,"prefer higher");
    check(f.Score(mob with{Level=2})<0,"low level");
    check(Participation.Damage("Critical hit!  You graze Burun Warrior for 2308 points of bludgeoning damage!",mob.Name),"bow");
    check(Participation.Damage("You drain Burun Warrior for 3062 points with Curse of Raven Fury.",mob.Name),"drain");
    check(!Participation.Damage("You drain Fake Burun Warrior for 3062 points with Curse of Raven Fury.",mob.Name),"substring");
    check(!Participation.Damage("You drain Burun Warrior for 0 points with Curse of Raven Fury.",mob.Name),"zero");
    RewardWatch box=new();
    box.See(5,1,"Chest",4,0,false);box.MarkEnd(10);
    check(!box.Eligible(6,"Vault",4,0),"no baseline");
    box.BaselineReady=true;
    check(box.Eligible(6,"Skeleton Vault",4,0)&&box.Eligible(7,"Christmas Tree",6,0)&&box.Eligible(8,"Event Chest",8,0),"new world objects");
    check(!box.Eligible(5,"Chest",4,0)&&!box.Eligible(9,"Event Crate",4,0)&&!box.Eligible(7,"Tree",24,0)&&!box.Eligible(8,"Chest",5,16),"exclude inventory, old, distant and creatures");
    RewardWatch watch=new();
    check(watch.See(1,1,"Chest",8,0,false)==null,"baseline chest");
    watch.MarkEnd(10);watch.MarkEnd(100);
    check(watch.Until==90010&&watch.See(1,1,"Chest",8,0,false)?.Late==false,"old");
    check(watch.See(2,1,"Vault",8,0,false)?.Late==true,"new");
    check(watch.See(2,1,"Vault",8,0,false)==null&&watch.See(3,1,"Tree",8,8,false)==null&&watch.See(4,1,"Tree",8,0,true)==null,"filters");
    foreach(string name in new[]{"Samm","Toe"}){
        var map=DefenseSettings.Plan(name);map["EnableNavigation"]="1";map["MonsterRange"]="35";
        var settings=new DefenseSettings();
        string Read(string key)=>map[key];
        bool Write(string key,string val){map[key]=val;return true;}
        check(settings.Apply(name,Read,Write)==""&&map["MonsterRange"]==(name=="Toe"?"28":"22"),name);
        Write("EnableCombat","1");settings.Expect("EnableCombat","1");Write("MonsterRange","31");
        check(settings.Restore(Read,Write)==""&&map["EnableCombat"]=="0"&&map["MonsterRange"]=="31"&&map["EnableNavigation"]=="1","restore");
        check(settings.Apply(name,Read,(k,v)=>k!="MonsterRange"&&Write(k,v))!=""&&settings.Restore(Read,Write)==""&&map["EnableNavigation"]=="1","rollback");
    }
    Travel travel=new();travel.Return(start,Destination.From(start)!,0,5);
    check(travel.Live&&!travel.Arrived&&travel.Tick(1000,default,false,true,false,false)==Move.None,"death wait");
 }
}

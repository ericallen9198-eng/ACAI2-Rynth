using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using RynthIntelligence;

static class Checks {
    public static async Task Run(){
        using var limit=new CancellationTokenSource(20000);
        var ct=limit.Token;
        void Verify(bool ok,string name){
            if(!ok)throw new InvalidOperationException(name);
            Console.WriteLine("PASS "+name);
        }
        var frame=new Frame{Tag=Frame.Magic,Player=Frame.Samm,Pid=Environment.ProcessId,Login=Guid.NewGuid(),Sequence=1,MaxHp=500};
        Verify(Marshal.SizeOf<Frame>()==84&&frame.Valid(Frame.Samm,1),"wire layout");
        Verify(!frame.Valid(Frame.Toe,1)&&!frame.Valid(Frame.Samm,2000)&&!frame.Valid(Frame.Samm,-1),"identity and age");
        Spot point=new(0x12340001,190,0,1);
        Verify(point.Range(new(0x13340002,1,0,1))==3&&float.IsInfinity(point.Range(new(0x12340101,190,0,1))),"landblock edge and interior isolation");
        Verify(World.Classify(8|16,"",true)==Kind.Player&&World.Classify(0x40000,"Gate",false)==Kind.Portal&&World.Classify(16,"Rat",true)==Kind.Mob,"flags");
        Verify(World.Classify(0,"Victory Chest",false)==Kind.Event&&World.Classify(0x2000,"Chest",false)==null&&World.Classify(16,"Allegiance Avatar",true)==Kind.Event,"candidates");
        foreach(var self in new[]{Frame.Samm,Frame.Toe}){
            string mine=Frame.Name(self)+"'s Mule";
            uint other=self==Frame.Samm?Frame.Toe:Frame.Samm;
            Verify(World.Identify(self,8,16,mine,true,self).Kind==Kind.OwnMule,"own mule overrides player flag");
            Verify(World.Identify(self,8,16,mine.Replace("'","’"),false,0).Kind==Kind.OwnMule,"exact mule fallback");
            Verify(World.Identify(self,8,16,mine,true,other).Kind==Kind.Uncertain,"owner conflict");
            Verify(World.Identify(self,8,16,"Another's Mule",false,other)==(Kind.OtherMule,"Other mule"),"other mule redacted");
            Verify(World.Identify(self,8,16,"Player Name",false,0)==(Kind.Player,""),"player redacted");
            Verify(World.Identify(self,16,16,"Lich",true,self).Kind==Kind.OwnPet&&World.Identify(self,16,16,"Lich",true,other).Kind==Kind.OtherPet,"pets by owner");
            Verify(World.Identify(self,8,16,"Allegiance Avatar",false,0).Kind==Kind.Avatar,"avatar overrides player");
            Verify(World.Identify(self,0,16,"Guard",false,0).Kind==Kind.Npc&&World.Identify(self,16,16,"Wight",true,0).Kind==Kind.Mob,"NPC and mob");
        }
        var memory=new WorldMemory();
        long sec=Stopwatch.Frequency;
        World Sight(params Nearby[] entries){
            var sample=new World{Total=100,Inspected=100};
            foreach(var entry in entries)sample.Add(entry);
            return sample;
        }
        var mob=new Nearby(Kind.Mob,11,202,300,point,10,"Golem");
        var later=mob with{Level=0,Point=point with{Y=5}};
        memory.Observe(Sight(mob),sec);
        memory.Observe(Sight(later),3*sec);
        Verify(memory.Movement(later,3*sec).Contains("moved")&&memory.Level(later,3*sec).Contains("remembered"),"movement and same-object level");
        var similar=later with{Id=12};
        Verify(memory.Level(similar,3*sec).Contains("estimate"),"level estimate labeled");
        memory.Observe(Sight(later,similar with{Level=500}),4*sec);
        Verify(memory.Level(similar with{Id=13},4*sec)=="?","conflicting levels excluded");
        var partial=new World(){Total=100,Inspected=40};
        memory.Observe(partial,5*sec);memory.Observe(partial,6*sec);
        memory.Observe(Sight(),7*sec);
        Verify(!memory.Describe(true,7*sec).Contains("out of view"),"partial and single misses");
        memory.Observe(Sight(),8*sec);
        Verify(memory.Describe(true,8*sec).Contains("out of view"),"second complete miss");
        memory.Observe(Sight(mob),9*sec);
        Verify(memory.Describe(true,9*sec).Contains("seen again"),"reappearance");
        memory.Observe(Sight(later with{Template=999}),10*sec);
        Verify(memory.Level(later with{Template=999},10*sec)=="?","reused ID");
        memory.Expire(71*sec);
        Verify(memory.Count==0&&!memory.Describe(true,71*sec).Contains("Golem"),"memory expiry");
        for(uint j=1;j<=300;j++)memory.Observe(Sight(mob with{Id=j}),j*sec/10);
        Verify(memory.Count==256,"bounded memory");
        memory.Clear();Verify(memory.Count==0,"login reset");
        World full=new(){Total=100,Inspected=100};
        for(int k=0;k<World.Caps.Length;k++)for(int j=30;j>30-World.Caps[k]-1;j--)
            full.Add(new((Kind)k,(uint)(k*100+j),23,300,point,j,k==1?"PrivatePlayer":"Synthetic"));
        var data2=new byte[World.Limit];
        Verify(full.Encode(data2)==World.Limit&&full.Items.All(o=>o.Range<30),"nearest per category");
        Verify(!System.Text.Encoding.ASCII.GetString(data2).Contains("PrivatePlayer")&&World.Decode(data2)?.Items.Count==World.Max,"player name omitted");
        Verify(World.Decode(data2.AsSpan(0,42))==null,"truncated");
        data2[0]=255;Verify(World.Size(data2)==-1,"oversize rejected");
        var situation=Tactics.From(frame with{Hp=450},full,95,0,12);
        World ringTest=new(){Total=4,Inspected=4};
        ringTest.Add(mob with{Id=31,Range=4.5f});
        ringTest.Add(mob with{Id=32,Range=4.6f});
        ringTest.Add(mob with{Id=33,Range=2,Label="Captain Tulmada",Template=1008758});
        ringTest.Add(mob with{Id=34,Range=1});
        var healthy=Tactics.From(frame,ringTest,99,0,15) with{HpPct=98,HpChange=0};
        Verify(healthy.CaptainNearby&&healthy.InRing==2&&healthy.Within5yd==3,"ring and friendly");
        string Advice(Tactics input,string mode="auto")=>Knowledge.Card(input,BloodRules.Default,mode);
        Verify(Advice(healthy).Contains("Hold the pack")&&Advice(healthy with{HpPct=84}).Contains("restore HP")&&Advice(healthy with{InRing=1}).Contains("Prefer Hecatomb"),"sacrifice thresholds");
        Verify(!Advice(healthy,"war").Contains("Raven")&&Advice(healthy with{Style="archer"}).Contains("Blunt bow")&&!Advice(healthy with{Style="archer"},"rogue").Contains("Blunt bow"),"build separation");
        var bow=new BowEvidence();
        bow.Flags(true,1,0,1);
        for(int j=0;j<5;j++)bow.Chat("Critical hit! You graze Drift Wight for 35 points of bludgeoning damage!",2);
        for(int j=0;j<3;j++)bow.Chat("Drift Wight evaded your attack.",3);
        bow.Chat("[General] Example evaded your attack.",4);
        var archerFrame=frame with{Player=Frame.Toe,Cell=0x72C90025,X=90,Y=90,Z=80,Hp=500,Flags=bow.Flags(true,1,0,5)};
        World behind=new(){Total=2,Inspected=2};
        behind.Add(mob with{Id=1,Range=14,Point=new(archerFrame.Cell,90,76,80)});
        behind.Add(mob with{Id=2,Range=4,Point=new(archerFrame.Cell,90,94,80)});
        var hitPacket=new byte[40];hitPacket[0]=6;"Hurler"u8.CopyTo(hitPacket.AsSpan(2));
        Verify(IncomingFire.Attacker(hitPacket)==null,"zero damage ignored");
        hitPacket[20]=45;
        Verify(IncomingFire.Attacker(hitPacket)=="Hurler"&&IncomingFire.Attacker(hitPacket.AsSpan(0,28))==null,"defender notification and truncation");
        var pos=new Spot(archerFrame.Cell,90,90,80);
        var shooter=new Spot(archerFrame.Cell,90,74,80);
        int ObserveFire(Spot where,bool duplicate=false,bool turn=false,bool incomplete=false,bool late=false,bool wait=false){
            var radar=new World{Total=3,Inspected=incomplete?2:3};
            radar.Add(mob with{Id=1,Label="Hurler",Point=where,Range=16});
            if(duplicate)radar.Add(mob with{Id=2,Label="Hurler",Point=where,Range=16});
            var detector=new IncomingFire();
            Spot Locate(uint id,string name)=>where;
            Verify((detector.Step(new(pos,1,0,1000),radar,Locate)&~IncomingFire.Watch)==IncomingFire.Enabled,"presence alone is not fire");
            detector.Record(hitPacket,1100);
            int state=detector.Step(new(pos,1,0,late?1700:1250),null,Locate);
            if(turn)return detector.Step(new(pos,0,1,1500),null,Locate);
            if(wait)for(int tick=1500;tick<=5500;tick+=250)state=detector.Step(new(pos,1,0,tick),null,Locate);
            return state;
        }
        int fired=ObserveFire(shooter);
        Verify(Tactics.From(archerFrame with{Flags=fired},behind,100,0,12) is {LikelyRearFire:true,RecentPhysicalHit:true,BowPlan:"guard"}&&
            Tactics.From(archerFrame with{Player=Frame.Samm,Flags=fired},behind,100,0,12).LikelyRearFire,"Both profiles, hit and rear shooter");
        foreach(int state in new[]{ObserveFire(shooter,true),ObserveFire(shooter,turn:true),ObserveFire(shooter,incomplete:true),ObserveFire(shooter,late:true),ObserveFire(shooter,wait:true),ObserveFire(shooter with{Y=87}),ObserveFire(shooter with{Y=105}),ObserveFire(default)})
            Verify((state&IncomingFire.Rear)==0,"reject ambiguous, nearby, front, stale or missing attacker");
        var sensor=new IncomingFire();
        var threats=new World{Total=1,Inspected=1};
        threats.Add(mob with{Id=9,Label="Jadeback Frosthurler",Point=shooter,Range=16});
        int TickThreat(long at,bool north=true)=>sensor.Step(new(pos,north?1:0,north?0:1,at),threats,(_,_)=>shooter);
        var ev=new byte[24];ev[0]=20;"Jadeback Frosthurler"u8.CopyTo(ev.AsSpan(2));
        Verify(IncomingFire.Level(TickThreat(1000))==1&&IncomingFire.Attacker(ev,true)=="Jadeback Frosthurler","yellow and defender evade name");
        sensor.Record(ev,1080,true);
        var orange=TickThreat(1250);
        Verify(IncomingFire.Level(orange)==2&&(orange&IncomingFire.Physical)==0&&Tactics.From(archerFrame with{Flags=orange},threats,99,0,10).Evades==0,"orange does not affect outgoing accuracy");
        var actual=new byte[56];ev.CopyTo(actual,0);actual[36]=5;
        sensor.Record(actual,1330);sensor.Record(ev,1360,true);
        sensor.MagicLine("You resist the spell cast by Virindi Master",1400);
        sensor.MagicLine("Critical hit! Virindi Master burns you for 42 points with Flame Bolt VII.",1410);
        var red=TickThreat(1500);
        Verify(IncomingFire.Level(red)==3&&IncomingFire.Magic(red)=="Spell hit + resist","red priority and mixed magic");
        var turned=TickThreat(1750,false);
        Verify(IncomingFire.Level(turned)==0&&IncomingFire.Magic(turned)=="Spell hit + resist","magic independent of facing");
        sensor=new IncomingFire();
        sensor.MagicLine("[General] Test says, You resist the spell cast by X",1800);
        sensor.MagicLine("You cast Heal Self on you",1810);
        Verify(IncomingFire.Magic(TickThreat(1900,false))=="","ignore chat and friendly cast");
        sensor.MagicLine("Virindi casts Drain I and drains 3 points of your mana.",2000);
        Verify(IncomingFire.Magic(TickThreat(2150,false))=="Spell hit"&&IncomingFire.Magic(TickThreat(6300,false))=="","drain and expiry");
        var guard=Tactics.From(archerFrame,behind,100,0,12);
        var adjust=guard with{RearDistant=0};
        Verify(guard.RearDistant==1&&guard.RearClose==0&&guard.BowPlan=="guard"&&guard.Evades==3&&guard.Outcomes==8,"rear arc and bow evidence");
        Verify(adjust.FrequentEvades&&Knowledge.BowTip(adjust).Contains("5 percentage")&&!(adjust with{Outcomes=7}).FrequentEvades,"accuracy threshold");
        Verify(Codex.Choose(guard,"bow",BloodRules.Default).Contains("hunters_echo")&&Codex.Choose(adjust,"bow",BloodRules.Default).Contains("fastaim")&&Codex.Choose(healthy,"blood",BloodRules.Default).Contains("exsanguinate"),"situational picks");
        Verify(Tactics.From(archerFrame with{Flags=bow.Flags(true,0,1,30010)},behind,100,0,12) is {RearClose:1,RearDistant:0,Outcomes:0},"turn and expiry");
        Verify(Codex.Test(situation),"SQLite lookup, profile validation and numeric isolation");
        var body=System.Text.Json.JsonSerializer.Serialize(Advisor.Body(situation));
        Verify(!body.Contains("Synthetic")&&!body.Contains("PrivatePlayer")&&!body.Contains("Samm")&&
          !body.Contains("Login")&&!body.Contains("Cell")&&!body.Contains("Pid")&&body.Contains("\"store\":false"),"redacted context only");
        Verify(situation.Style=="caster"&&Tactics.From(frame with{Player=Frame.Toe},full,0,0,10).Style=="archer","tactical styles");
        var urgent=situation with{HpPct=42,HpChange=-35};
        Verify(!Advisor.ShouldAsk(situation with{HpPct=100,HpChange=0,WorldTrial=false,AvatarWatch=false},"")&&Advisor.ShouldAsk(urgent,"")&&!Advisor.ShouldAsk(urgent,urgent.Signal)&&!Advisor.ShouldAsk(urgent with{Seconds=1},""),"fresh window and no repeated prompts");
        var folder=Directory.CreateTempSubdirectory("RIS-review-");
        try{
            var b=new Briefing(folder.FullName);
            long now=1700000100L;
            Frame prev=new(){At=1,Login=Guid.NewGuid(),Player=Frame.Toe,Hp=400,MaxHp=500};
            Totals t=new(){Xp=1000};
            for(int i=1;i<=650;i++){
                var next=prev;next.At+=System.Diagnostics.Stopwatch.Frequency;
                var y=t;y.Xp+=100;if(i==20||i==30)y.Deaths++;
                b.Record(prev,next,t,y,null,now+i);prev=next;t=y;
                if(i==120)b.Flush();
            }
            b.Record(prev,prev with{Login=Guid.NewGuid(),At=prev.At+1},t,new Totals{Xp=999999},null,now+651);
            b.Flush();b=new Briefing(folder.FullName);
            var stats=b.Window(Frame.Toe,now+700,12);
            Verify(stats.Seconds==650&&stats.Xp==65000&&stats.Deaths==2&&stats.Gaps==1&&b.Window(Frame.Samm,now+700,12).Seconds==0,"saved history and login isolation");
            var issue=b.Next(Frame.Toe,now+700)!;
            Verify(issue.Problem=="Repeated deaths","review selection");
            b.Save(Frame.Toe,issue,"Test cover.",now+700);
            Verify(b.Next(Frame.Toe,now+701)==null&&b.Report(Frame.Toe,now+701,12).Contains("Test cover."),"review deduplication");
        }finally{foreach(var file in folder.GetFiles())file.Delete();folder.Delete();}
        var tmp=Directory.CreateTempSubdirectory("RIS-meter-");
        try{
            var ledger=new Budget(tmp.FullName);
            Verify(ledger.Update(true)?.Calls==1&&new Budget(tmp.FullName).Update(true)==null,"restart-safe cooldown");
            Verify(ledger.Update(false,1000,100)?.Dollars==0.00032m,"token estimate");
            File.WriteAllBytes(Path.Combine(tmp.FullName,"usage.json"),System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(ledger.Read() with{Calls=Budget.Cap,Last=0}));
            Verify(ledger.Update(true)==null,"shared request limit");
            File.WriteAllBytes(Path.Combine(tmp.FullName,"usage.json"),System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(ledger.Read() with{Input=8000000,Calls=1,Last=0}));
            Verify(ledger.Update(true)==null,"estimated cost guard");
        }finally{
            File.Delete(Path.Combine(tmp.FullName,"usage.json"));File.Delete(Path.Combine(tmp.FullName,"meter.lock"));tmp.Delete();
        }
        using var fixture=System.Text.Json.JsonDocument.Parse("""{"usage":{"prompt_tokens":300,"completion_tokens":14},"choices":[{"finish_reason":"stop","message":{"content":"Hold position."}}]}""");
        Verify(Advisor.Parse(fixture.RootElement)==("Hold position.",300,14),"plain reply");
        var name="RIS.check."+Guid.NewGuid().ToString("N");
        var server=new StreamState(Frame.Samm);
        var read=server.Receive(name,ct);
        using(var raw=new NamedPipeClientStream(".",name,PipeDirection.Out,PipeOptions.Asynchronous)){
            await raw.ConnectAsync(ct);
            byte[] data=new byte[84];
            frame.Sequence=1500;frame.At=Stopwatch.GetTimestamp();
            MemoryMarshal.Write(data,in frame);
            await raw.WriteAsync(data.AsMemory(0,20),ct);
            await raw.WriteAsync(data.AsMemory(20),ct);
            await raw.WriteAsync(data,ct);
            await read.WaitAsync(ct);
            Verify(server.Count==1&&server.Describe(true).Contains("received 1/1 "),"fragmented delivery and duplicate rejection");
        }
        const string facet="Facets:\nFacet 1 - War Magic\nFacet 4 (active) - Life Magic, Summoning\nPK facet - always player killer";
        const string ability="Your class abilities:  [skill/affinity/gear]\nExsanguinate 1/3  155.2% burst dmg  [155.2/0/0]  2 charges kept  [2/0/0]\nlimits: blood charges 0/5\nPoints: 0 available, 43 lifetime earned.";
        var collector=new FacetSync();
        Verify(collector.Feed(facet,100)==null,"no unsolicited sync");
        collector.Command("/abilities",100);
        Verify(collector.Feed(ability,101)==null,"no unpaired ranks");
        collector.Command("/facet",102);
        Verify(collector.Feed(facet,103)?.Contains("155.2%")==true,"reverse pairing");
        collector.Command("/facet 1",104);
        collector.Command("/abilities",105);
        Verify(collector.Feed(ability,106)==null,"switch invalidates pairing");
        collector.Command("/facet",140000);
        Verify(collector.Feed(facet,140001)?.Contains("155.2%")==false,"expired report");
        using var tx=new Telemetry(Frame.Samm,name);
        for(int i=0;i<10000;i++)tx.Publish(frame);
        for(int round=0;round<2;round++){
            using var session=CancellationTokenSource.CreateLinkedTokenSource(ct);
            string captured="";
            var stream=new StreamState(Frame.Samm){Import=(player,text)=>{captured=player==Frame.Samm?text:"";return "test";}};
            read=stream.Receive(name,session.Token);
            while(!tx.Connected)await Task.Delay(20,ct);
            frame.Hp=410+round;
            tx.Sync.Command("/facet",200);
            foreach(var line in facet.Split('\n'))tx.Listen(line,201);
            tx.Sync.Command("/abilities",202);
            tx.Listen(ability.Replace("limits:", "[General] PRIVATE\nYou hit an enemy!\nlimits:"),203);
            frame.Cell=point.Cell;tx.Publish(frame,full,new Totals{Xp=1234567});
            while(!stream.Describe(false).Contains("HP "+frame.Hp+"/500"))await Task.Delay(20,ct);
            Verify(captured.Contains("155.2%")&&!captured.Contains("PRIVATE")&&!captured.Contains("limits:")&&!captured.Contains("enemy"),"paired extension with world and no chat");
            Verify(stream.Describe(false).Contains("shown 72/83"),"world extension received");
            Verify(stream.Count<=2,round==0?"bounded backlog while offline":"reconnect after server loss");
            tx.Publish(frame,full,new Totals{Xp=1234567});
            while(stream.ReadTactics()==null)await Task.Delay(20,ct);
            var reading=stream.ReadTactics()!;
            Verify(stream.Accept(reading,"Fixture")&&!stream.Accept(reading with{Login=Guid.NewGuid()},"Wrong"),"advice login gate");
            await Task.Delay(2100,ct);
            Verify(!stream.Accept(reading,"Stale"),"discard stale reply");
            Verify(stream.Describe(false).Contains("stale"),"mark silent sender stale");
            session.Cancel();
            try{await read;}catch(OperationCanceledException){}
            Verify(!stream.Advice().Contains("Fixture"),"forget on disconnect");
            Verify(stream.Describe(false).Contains("waiting"),"clear live status");
            tx.Publish(frame);
            while(tx.Connected)await Task.Delay(20,ct);
        }
        tx.Dispose();await tx.Completion.WaitAsync(ct);
        Verify(!tx.Connected,"stop reconnect worker");
        using var extra=CancellationTokenSource.CreateLinkedTokenSource(ct);
        var passive=new ThreatListener(name+".extra");
        var listening=passive.Run(extra.Token);
        using var sender=new Telemetry(0,name+".extra");
        while(!sender.Connected)await Task.Delay(25,ct);
        sender.Publish(new Frame{Flags=red});
        while(!passive.Describe().Contains("Red | rear hit"))await Task.Delay(25,ct);
        Verify(passive.Describe().Contains("Spell hit + resist"),"anonymous alert-only session");
        extra.Cancel();
        try{await listening.WaitAsync(ct);}catch(OperationCanceledException)when(!ct.IsCancellationRequested){}
        Verify(passive.Describe()=="","passive cleanup");
    }
}

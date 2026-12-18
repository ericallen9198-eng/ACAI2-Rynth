using ACAI2.Protocol;
using ACAI2.Rynth.Core.Keyfer;

internal static class MuleLifeChecks
{
    private sealed class Host:IItemHandoffNative
    {
        public HandoffPosition Here=new(65537,0,0,0);
        public CarriedItem Bow=new(123,77,"Oak Long Bow",1,256,444,false,["Legendary Blood Thirst"],false,true,"cached","Slash");
        public HandoffPlayer Player=new(88,"Torrent",new(65537,1,0,0));
        public bool Duplicate,Absent;
        public int Sent;
        public HandoffFrame Read(uint itemId=0,uint recipientId=0)=>new("",Here,Absent?[]:Duplicate?[Bow,Bow with{Id=124}]:[Bow],[Player]);
        public void Acquire(){}
        public void Release(bool resume){}
        public bool HeldAndIdle()=>true;
        public bool RenewHold()=>true;
        public bool Give(uint item,uint recipient)
        {
            if(item!=123||recipient!=88)throw new Exception("wrong object");
            Sent++;return true;
        }
    }
    internal static void Run(Action<bool,string> check)
    {
        string root=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString());
        var now=DateTime.UtcNow;
        var host=new Host();
        ItemHandoff Open()=>new(root,"DreamWeave","Keyfer Sutherland","login",host);
        var book=Open();
        ChatObservation Chat(string speaker,string msg,string channel="Tell")=>new(){Channel=channel,Speaker=speaker,Message=msg};
        string? Say(string who,string msg,string channel="Tell")=>book.DeliveryChat(Chat(who,msg,channel),now,now);
        try
        {
            const string q="hey Keyfer you know you been pulling legendary keys, and you told me about that nice slash bow... can you give that to Torrent when he comes by?";
            check(Say("Other",q)==null&&Say("Toe",q,"General")==null,"no delivery authority for others or General");
            host.Duplicate=true;
            check(Say("Toe",q)!.Contains("More than one"),"ambiguous slash bow stays put");
            host.Duplicate=false;
            check(Say("Toe",q)!.Contains("Oak Long Bow for Torrent?"),"descriptive request resolves exact bow and recipient");
            check(Say("Samm","confirm delivery")!.Contains("again")&&Say("Toe","Keyfer confirm delivery","Allegiance")!.Contains("again"),"draft is scoped to owner and channel");
            check(Say("Toe","confirm delivery")!.Contains("holding"),"two-step reservation");
            book=Open();
            check(book.Begin(new("Tell","Toe",host.Bow.Name),now).Contains("reserved"),"cannot give reserved bow to another player");
            now=now.AddSeconds(7);
            List<string> sent=[];
            book.OfferNearby(now,sent.Add);
            book.OfferNearby(now.AddSeconds(6),sent.Add);
            check(sent.Count==1&&sent[0].StartsWith("/t Torrent, "),"one offer after restart");
            check(Say("Other","ready for delivery")==null&&Say("Torrent","ready for delivery","Allegiance")==null&&Say("Torrent","yes")==null,"no acceptance by another speaker, public chat, or casual yes");
            var player=host.Player;
            host.Player=player with{Position=new(65537,8,0,0)};
            check(Say("Torrent","ready for delivery")!.Contains("close")&&!book.Active,"recipient walked away");
            host.Player=player with{Id=90};
            check(Say("Torrent","ready for delivery")!.Contains("close")&&!book.Active,"changed player identity rejected");
            host.Player=player;
            Say("Torrent","ready for delivery");
            check(book.Active&&host.Sent==0,"acceptance starts native guard");
            book.Tick(now.AddSeconds(2));
            host.Absent=true;
            book.ObserveNative("You give Torrent Oak Long Bow.",now.AddSeconds(3));
            book.Tick(now.AddSeconds(4));
            book=Open();
            book.OfferNearby(now.AddMinutes(5),sent.Add);
            check(host.Sent==1&&sent.Count==1&&Say("Toe","deliveries")!.Contains("delivered"),"exact receipt and ownership loss survive restart without replay");

            check(Say("Toe","did Torrent ever pick up his bow?")!.Contains("delivered"),"private status lookup uses confirmed delivery");
            host.Absent=false;
            Say("Samm","hold slash bow for Torrent");Say("Samm","confirm delivery");
            Say("Samm","redirect delivery for Torrent to Soot");Say("Samm","confirm delivery");
            check(Say("Samm","deliveries")!.Contains("Soot: Oak Long Bow (waiting)"),"redirection needs confirmation");
            check(Say("Toe","cancel delivery for Soot")=="cancelled.","owner can free a reservation");
            var floor=new ConversationFloor();
            check(floor.MentionOnly(Chat("Soot","Keyfer said he had one","General")),"mention in passing is not an invitation");
            var ask=Chat("Toe","Keyfer got a bow?","Allegiance");
            floor.Hear(ask,now);floor.Spoke("Allegiance","Toe","I've got a slash bow",now);
            var follow=Chat("Toe","what spells are on it?","Allegiance");
            int ticket=floor.Hear(follow,now.AddSeconds(3));
            check(floor.Join(follow,now.AddSeconds(3),false),"invited follow-up");
            var unrelated=Chat("Toe","who is going to Yaraq?","Allegiance");
            floor.Hear(unrelated,now.AddSeconds(4));
            check(!floor.Current("Allegiance",ticket)&&!floor.Join(unrelated,now.AddSeconds(4),false),"stale reply dropped after topic switch");
            var ding=Chat("Friend","ding 500","Local");
            for(int i=0;i<12;i++)floor.Hear(ding,now);
            check(!floor.Join(ding,now,true),"busy room suppresses interjections");
            floor.Hear(ding,now.AddMinutes(3));
            check(floor.Join(ding,now.AddMinutes(3),true),"room can open naturally");
            var ledger=new CarriedInventoryLedger("DreamWeave","Keyfer Sutherland","login",root);
            ledger.Update(Enumerable.Range(1,448).Select(n=>host.Bow with{Id=(uint)(1000+n),Name="Rock",Details="",CachedSpells=[]}).Append(host.Bow).ToArray(),now);
            check(ledger.Snapshot("slash bows",now).Items[0].Item.Id==123&&ledger.Find("legendary blood thirst",now)!.Length==1,"match element and spell across 449 items");
            var target=host.Bow with{Id=600,CachedSpells=["Legendary Defender"],Details="Slash, Damage 42"};
            var other=target with{Id=601,CachedSpells=["Epic Blood Thirst"]};
            {
                var ids=new PackAppraiser(root,"DreamWeave","Keyfer Sutherland");
                var talk=new InventoryQuestions();
                var cold=host.Bow with{Name="Silver Tetsubo",CachedSpells=[],Details="",ItemType=1};
                var warm=cold with{Details="Bludgeon, Damage 37, Wield Two Handed Combat 400",CachedSpells=["Epic Blood Thirst"],SpellDetails="Complete spell list"};
                var replies=new List<string>();
                void Scan(params CarriedItem[] pack)
                {
                    ledger.Update(pack,now);
                    ids.Observe(pack,now,(c,w,s)=>replies.Add(c+"/"+w+"/"+s));
                }
                string? AskId()=>ids.Ask(ledger,talk,"Tell","Samm","show me the full ID on Silver Tetsubo",now);
                int requests=0;
                bool Request(CarriedItem i){requests++;return i.Id==cold.Id;}
                Scan(cold,cold with{Id=222});
                check(AskId()!.Contains("2 matches"),"full ID does not choose between duplicate names");
                Scan(cold);
                ids.Control("appraise manual");
                ids.Tick(now,true,Request);
                check(requests==0&&AskId()!.Contains("Let me check"),"manual mode queues exact request only");
                ids.Tick(now.AddSeconds(1),false,Request);
                check(requests==0,"paused native activity blocks ID");
                ids.Tick(now.AddSeconds(2),true,Request);
                ids.Tick(now.AddSeconds(4),true,Request);
                check(requests==1,"one pending ID at a time");
                Scan(warm);
                check(replies.Count==1&&replies[0].StartsWith("Tell/Samm/")&&replies[0].Contains("400")&&replies[0].Contains("Epic Blood Thirst"),"native appraisal returns to the original tell");
                ids.Save();
                ids=new PackAppraiser(root,"DreamWeave","Keyfer Sutherland");
                Scan(cold);
                check(AskId()!.Contains("Last known"),"persistent ID is labelled and rechecked");
                Scan(warm with{Created=9876});
                check(replies.Count==1,"never deliver a replacement object as a pending ID");
                ids.Control("appraise off");
                Scan(cold);
                ids.Tick(now.AddSeconds(8),true,Request);
                check(requests==1,"appraisal off stops new ID requests");
            }
            var spells=new InventoryQuestions();
            string? Query(string q,string who="Samm")=>spells.Inspection(ledger,"Tell",who,q,now);
            var mace=target with{Id=222,ItemType=1,Name="Heavy Mace",CachedSpells=["Epic Strength","Legendary Blood Thirst"],Details="Damage 50"};
            var helm=mace with{Id=223,ItemType=2,Name="Iron Helm",Details="AL 245"};
            var decoy=mace with{Id=224,Name="Sword",CachedSpells=["Epic Focus","Major Strength"]};
            ledger.Update([mace,helm,decoy],now);
            check(Query("Do you have any Epic Strength?")!.Contains("2 pieces"),"exact spell across equipment types");
            check(Query("What are their names?","Toe")==null,"private spell groups stay with the asker");
            check(Query("What are the weapons?")!.Contains("Heavy Mace"),"weapon follow-up filters armor");
            check(Query("Any other spells on the mace?")!.Contains("Legendary Blood Thirst"),"inspect a narrowed weapon");
            ledger.Update([mace with{Created=999},decoy],now);
            check(Query("check the first one")!.Contains("can't verify"),"ordinal cannot jump to a reused object ID");
            ledger.Update([decoy],now);
            check(Query("Keyfer, got any Epic Strength?")!.Contains("can't confirm"),"split tier and attribute are never a spell");
            ledger.Update(Enumerable.Range(1,32).Select(n=>mace with{Id=(uint)n,Name="Weapon "+n.ToString("D2"),Details="Damage "+n}).ToArray(),now);
            check(Query("Got any Epic Strength?")!.Contains("next")&&Query("next") is string page&&!page.Contains("Weapon 01")&&page.Contains("Weapon "),"page through more than 24 results");
            check(Query("compare them")!.Contains("1) Weapon 32")&&Query("inspect the second one")!.Contains("Weapon 31"),"ordinals follow comparison order");
            check(Query("Do you have any slash bows?")!.Contains("can't match"),"new stock requests leave the previous spell group");
            Query("Got any Epic Strength?");
            ledger.Unavailable(now);
            check(Query("what are their names?")!.Contains("few seconds"),"stale scans never list old inventory");
            var questions=new InventoryQuestions();
            const string question="Keyfer do you have any slash bows?";
            const string inspectText="nice can you check that one out for me?";
            const string said="/a I've got a few slash bows in my packs, but the quantities are unknown. One has Legendary Defender cached on it, which is a nice little bonus.";
            void Discuss()
            {
                questions.For(ledger,"Allegiance","Samm",question,now);
                questions.Spoken(ledger,"Allegiance","Samm",said,now);
            }
            string? Inspect()=>questions.Inspection(ledger,"Allegiance","Samm",inspectText,now);
            ledger.Update([other,target],now); Discuss();
            check(Inspect() is string detail&&detail.Contains("Legendary Defender")&&detail.Contains("Damage 42")&&!detail.Contains("Epic Blood"),"Samm's check that one out resolves the described slash bow even with duplicate names");
            check(questions.Inspection(ledger,"Tell","Samm",inspectText,now)==null,"no guild inspection leaked into tells");
            ledger.Update([other,target with{Created=500}],now);
            check(Inspect()!.Contains("can't verify"),"do not substitute a new bow after ID reuse");
            ledger.Update([target,target with{Id=602}],now);Discuss();
            check(Inspect()!.Contains("2 matches"),"multiple Legendary Defender bows need clarification");
            ledger.Unavailable(now);
            check(Inspect()!.Contains("scan"),"never inspect stale remembered gear");
            ledger.Update([host.Bow],now);
            var cfg=new KeyferSettings{DataRoot=root};
            var diary=new MuleDiary(cfg);
            diary.ObserveNotice("Soot says, \"Toe has been slain by Troll.\"",now);
            diary.ObserveNotice("Toe has been slain by Olthoi Soldier.",now);
            string recap=diary.Recall(Chat("Toe","who died?"),ledger,now);
            check(recap.Contains("Olthoi Soldier")&&!recap.Contains("Troll"),"observed killer is dynamic and quoted deaths do not count");
            diary.Record(now,"finish","Yaraq 21.5S 1.7W");
            diary.WatchRequest(Chat("Soot","if you find a slash bow let me know"),now);
            diary=new MuleDiary(cfg);
            check(diary.Recall(Chat("Soot","hi"),ledger,now).Contains(host.Bow.Name)&&diary.Recall(Chat("Soot","hi","Allegiance"),ledger,now)==""&&diary.Recall(Chat("Toe","hi"),ledger,now)=="","private wish survives restart and is scoped");
            check(diary.Recall(Chat("Toe","what did I miss?"),ledger,now).Contains("Yaraq"),"historical event recap retains coordinates");
        }
        finally{if(Directory.Exists(root))Directory.Delete(root,true);}
    }
}

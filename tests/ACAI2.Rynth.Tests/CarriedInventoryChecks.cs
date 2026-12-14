using ACAI2.Rynth.Core.Keyfer;
using ACAI2.Bridge;
using ACAI2.Protocol;

internal static class CarriedInventoryChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var now=DateTime.UtcNow;string root=Path.Combine(Path.GetTempPath(),"carried-test-"+Guid.NewGuid().ToString("N"));
        var axe=new CarriedItem(0x80200001,1001,"Frost War Axe",1,1,1700000000,false,["Epic Heart Thirst"],false);
        try
        {
            var ledger=new CarriedInventoryLedger("DreamWeave","Keyfer Sutherland","native-1",root);
            check(!ledger.Snapshot("your weapon",now).Available,"fresh inventory is unavailable until the native sampler runs");
            var bag=new CarriedItem(20,1002,"Backpack",1,512,0,false,[],false);
            var graph=new Dictionary<uint,uint[]>{{1,[20]},{20,[axe.Id]}};
            int reads=0;
            int Contents(uint id,uint[] buffer){reads++;var a=graph.GetValueOrDefault(id,[]);Array.Copy(a,buffer,a.Length);return a.Length;}
            OwnedInventoryEntry Metadata(uint id)=>id==20?new(bag,1,0,true):new(axe,20,0,false);
            var carried=CarriedInventoryReader.Read(1,Contents,Metadata);
            check(carried.Length==2&&reads==2&&carried.Any(x=>x.Id==axe.Id),"safe cached ownership walk reaches high-ID items inside a closed pack without a live count call");
            ledger.Update(carried,now);var unknown=ledger.Snapshot("favorite weapon in your packs",now);
            check(unknown.Available&&unknown.Items[0].Item.Id==axe.Id&&unknown.Items[0].Origin==null,"current weapon preference can use carried items without inventing their old source");
            ledger.ObserveOrigin(axe,500,"Legendary Weapon Chest","cell 0x12340001",now);
            var known=ledger.Snapshot("frost war axe",now);
            check(known.Items.Single(x=>x.Item.Id==axe.Id).Origin?.Source=="Legendary Weapon Chest"&&known.Items.Single(x=>x.Item.Id==axe.Id).EntireStackSourceKnown,"exact current object receives its native observed source");
            var duplicate=axe with{Id=0x80200002};ledger.Update([axe,duplicate],now);
            check(ledger.Snapshot("axe",now).Items.Single(x=>x.Item.Id==duplicate.Id).Origin==null,"same-name duplicate never inherits another object's source");
            ledger.Save(now,true);var reloaded=new CarriedInventoryLedger("DreamWeave","Keyfer Sutherland","native-2",root);
            check(!reloaded.Snapshot("axe",now).Available,"loading provenance does not claim current ownership after restart");
            reloaded.Update([axe],now);
            check(reloaded.Snapshot("axe",now).Items[0].Origin?.Source=="Legendary Weapon Chest","matching creation stamp restores an origin after a fresh post-login scan");
            reloaded.Update([axe with{Created=1700000001}],now);
            check(reloaded.Snapshot("axe",now).Items[0].Origin==null,"reused object ID with a different creation stamp cannot inherit provenance");
            var noStamp=axe with{Id=999,Created=0};ledger.ObserveOrigin(noStamp,501,"Unearthed Cache","",now);ledger.Update([axe,noStamp],now);ledger.Save(now,true);
            check(ledger.Snapshot("axe",now).Items.Single(x=>x.Item.Id==999).Origin!=null,"continuous live object without a creation stamp can retain observed source in this session");
            var noStampReload=new CarriedInventoryLedger("DreamWeave","Keyfer Sutherland","native-3",root);noStampReload.Update([noStamp],now);
            check(noStampReload.Snapshot("axe",now).Items[0].Origin==null,"missing creation stamp does not prove continuity across a restart");
            ledger.Forget(123,now);check(ledger.Snapshot("axe",now).Available,"unrelated landscape deletions do not invalidate carried inventory");
            ledger.Forget(axe.Id,now);check(!ledger.Snapshot("axe",now).Available,"deleted carried objects invalidate the current view");ledger.Update([axe with{Created=axe.Created+1}],now);
            check(ledger.Snapshot("axe",now).Items[0].Origin==null,"deleted/recreated object with a different creation stamp never retains its prior source");
            ledger.Update([axe],now);ledger.ObserveOrigin(axe,501,"Corpse of Keyfer Sutherland","",now);
            check(ledger.Snapshot("axe",now).Items[0].Origin?.Source=="Legendary Weapon Chest","own-corpse recovery preserves the item's verified original acquisition source");
            var stack=axe with{Id=777,Template=2000,Name="Mana Scarab",Count=20,ItemType=4096,Stackable=true};ledger.ObserveOrigin(stack,502,"Unearthed Cache","",now);ledger.Update([stack],now);
            check(!ledger.Snapshot("scarab",now).Items[0].EntireStackSourceKnown,"a stack's observed source does not certify every unit's origin");
            ledger.Update([stack with{Count=40},stack with{Id=778,Count=1}],now);var split=ledger.Snapshot("scarab",now);
            check(split.Items.Single(x=>x.Item.Id==777).Item.Count==40&&!split.Items.Single(x=>x.Item.Id==777).EntireStackSourceKnown&&split.Items.Single(x=>x.Item.Id==778).Origin==null,"merge counts stay current and split IDs never inherit unproven origins");
            var unreadStack=stack with{Id=779,Count=1,QuantityKnown=false};ledger.ObserveOrigin(unreadStack,502,"Unearthed Cache","",now);ledger.Update([unreadStack],now);
            var unknownQuantity=ledger.Snapshot("scarab",now).Items[0];
            check(!unknownQuantity.Item.QuantityKnown&&unknownQuantity.Origin?.ObservedQuantity==null&&!unknownQuantity.EntireStackSourceKnown,"unavailable quantities remain explicitly unknown in current view and origin memory");
            check(!ledger.Snapshot("packs",now.AddSeconds(20)).Available,"stale current inventory cannot masquerade as current packs");
            ledger.Unavailable(now);check(!ledger.Snapshot("packs",now).Available,"failed native reads clear current ownership instead of reusing old contents");
            ledger.Update(Enumerable.Range(1,100).Select(i=>axe with{Id=(uint)i}).ToArray(),now);var excerpt=ledger.Snapshot("packs",now);
            check(excerpt.TotalItems==100&&excerpt.Items.Length==24&&excerpt.IsExcerpt,"only a bounded excerpt of the complete owned scan is included per question");
            var acid=axe with{Id=50000,Name="Acid Tetsubo",CachedSpells=["Epic Heart Thirst","Acid Protection"]};
            ledger.Update(Enumerable.Range(1,100).Select(i=>axe with{Id=(uint)i}).Append(acid).ToArray(),now);
            var named=ledger.Snapshot("Is the Acid Tetsubo in your packs?",now);
            check(named.FocusName=="Acid Tetsubo"&&named.FocusMatches==1&&named.Items[0].Item.Id==acid.Id,"exact named lookup searches the entire owned scan, beyond a 24-item excerpt");
            check(ledger.NamedItem("Macid Tetsubos",now)==null&&ledger.NamedItem("the \"ACID TETSUBO\"?",now)==acid.Name,"full-name matching respects word boundaries and case without per-item regex allocation");
            var questions=new InventoryQuestions();
            questions.For(ledger,"Tell","Toe","Acid Tetsubo",now);
            var follow=questions.For(ledger,"Tell","Toe","what spells are on it?",now);
            check(follow?.FocusName==acid.Name&&follow.Items[0].Item.CachedSpells.Contains("Acid Protection"),"spell follow-up keeps the exact named item and its cached spell evidence");
            check(questions.For(ledger,"Allegiance","Toe","what spells are on it?",now)?.FocusName==null&&questions.For(ledger,"Tell","Samm","what spells are on it?",now)?.FocusName==null,"private item topics do not cross channel or speaker boundaries");
            ledger.Update([acid],now.AddMinutes(6));
            check(questions.For(ledger,"Tell","Toe","what spells are on it?",now.AddMinutes(6))?.FocusName==null,"item topics expire even when ownership is still fresh");
            ledger.Update([acid,acid with{Id=50001}],now);
            check(ledger.Snapshot("Acid Tetsubo",now).FocusMatches==2,"same-name objects are explicitly counted rather than silently selecting one");
            ledger.Update([axe],now);
            check(ledger.Snapshot("spells on it",now,"Acid Tetsubo").FocusMatches==0,"a remembered name never resurrects ownership after the item leaves");
            check(!CarriedInventoryLedger.Valid(acid with{CachedSpells=Enumerable.Repeat("spell",33).ToArray()}),"optional spell context has a strict 32-name bound");
            var ask=new KeyferAsk{Server="DreamWeave",Character="Keyfer Sutherland",InstanceId="native-1",Channel="Tell",InventoryObservation=excerpt};
            check(CarriedInventoryContext.For(ask,now) is CarriedSnapshot,"Bridge accepts a fresh same-client carried snapshot");
            ask.InstanceId="wrong";check(CarriedInventoryContext.For(ask,now) is not CarriedSnapshot,"Bridge rejects foreign-session inventory");ask.InstanceId="native-1";
            ask.Channel="Discord";check(CarriedInventoryContext.For(ask,now) is not CarriedSnapshot,"Discord cannot inject a game inventory snapshot");ask.Channel="Tell";
            check(CarriedInventoryContext.For(ask,now.AddMinutes(1)) is not CarriedSnapshot,"Bridge rejects stale inventory context");
            ask.InventoryObservation=excerpt with{IsExcerpt=false};check(CarriedInventoryContext.For(ask,now) is not CarriedSnapshot,"truncated lists cannot claim to be complete inventory");
            ask.InventoryObservation=excerpt with{FocusName="Acid Tetsubo",FocusMatches=0,Items=[null!]};
            check(CarriedInventoryContext.For(ask,now) is not CarriedSnapshot,"malformed focused payload with a null item is rejected without throwing");
            bool failed=false;try{CarriedInventoryReader.Read(1,(_,_)=>2048,Metadata);}catch(InvalidOperationException){failed=true;}check(failed,"full enumeration buffer is rejected as potentially truncated");
            graph[20]=[axe.Id,axe.Id];check(CarriedInventoryReader.Read(1,Contents,Metadata).Length==2,"duplicate enumeration does not double-count a stack");
            failed=false;try{CarriedInventoryReader.Read(1,Contents,id=>Metadata(id) with{Container=900});}catch(InvalidOperationException){failed=true;}check(failed,"moving ownership invalidates a scan instead of counting another player's item");
            ledger.ForgetAll(now);check(!ledger.Snapshot("packs",now).Available,"lost lifecycle events conservatively invalidate origins and ownership");
            var cap=new CarriedInventoryLedger("DreamWeave","Keyfer Sutherland","cap",root);
            for(int i=1;i<=1100;i++)cap.ObserveOrigin(axe with{Id=(uint)i,Name=new string('界',160)},500,new string('界',160),"",now);
            check(cap.Save(now,true),"bounded source journal can be saved without ordinary chat");
            var file=Directory.GetFiles(root,"origins.json",SearchOption.AllDirectories).Single();
            check(new FileInfo(file).Length<=524288&&!File.ReadAllText(file).Contains("CachedSpells"),"source journal is capped at 512 KiB and stores no full inventory/appraisal transcript");
        }
        finally{if(Directory.Exists(root))Directory.Delete(root,true);}
    }
}

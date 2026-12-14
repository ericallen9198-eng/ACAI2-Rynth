using ACAI2.Rynth.Core.Keyfer;

internal static class ItemHandoffChecks
{
    private sealed class Native: IItemHandoffNative
    {
        public HandoffFrame Frame=new("",new(0x12340001,10,10,1),[new(123,99,"Acid Tetsubo",1,1,12345,false,[],false)],[new(456,"Toe",new(0x12340001,11,10,1))]);
        public int Gives,Acquires,Releases;public bool Idle=true,Held=true,Accepted=true,Resumed;
        public Action? BeforeGive;
        public HandoffFrame Read(uint itemId=0,uint recipientId=0)=>Frame;
        public void Acquire()=>Acquires++;
        public bool HeldAndIdle()=>Idle&&Held;
        public bool RenewHold()=>Held;
        public bool Give(uint item,uint recipient){BeforeGive?.Invoke();if(item!=123||recipient!=456)throw new Exception("wrong native IDs");Gives++;return Accepted;}
        public void Release(bool resume){Releases++;Resumed=resume;}
    }
    internal static void Run(Action<bool,string> check)
    {
        foreach(string raw in new[]{"Toe tells you, \"give me the Acid Tetsubo\"","Samm tells you, \"Keyfer, hand me the Acid Tetsubo please\"","[Allegiance] Toe says, \"Keyfer give me Acid Tetsubo\""})
            check(ItemHandoff.TryRequest(raw,out var r)&&r.Item=="Acid Tetsubo","fixed item handoff parses exact owner request");
        foreach(string raw in new[]{"[General] Toe says, \"Keyfer give me Acid Tetsubo\"","Stranger tells you, \"give me Acid Tetsubo\"","[Allegiance] Stranger says, \"Toe tells you, give me Acid Tetsubo\"","[Allegiance] Toe says, \"give me Acid Tetsubo\"","Toe tells you, \"give me Acid Tetsubo /quit\""})
            check(!ItemHandoff.TryRequest(raw,out _),"handoff rejects nonowners, spoofed envelopes, unaddressed public speech and command suffixes");
        string root=Path.Combine(Path.GetTempPath(),"handoff-"+Guid.NewGuid().ToString("N"));
        var now=DateTime.UtcNow;var request=new HandoffRequest("Tell","Toe","Acid Tetsubo");
        try
        {
            Native native=new();ItemHandoff New()=>new(root,"DreamWeave","Keyfer Sutherland","session-1",native);
            var giver=New();
            giver.Begin(request with{Speaker="Stranger"},now);check(!giver.Active&&native.Acquires==0,"typed native handoff still rejects nonowner recipients");
            giver.Begin(request,now);check(native.Gives==0&&native.Acquires==1,"handoff waits for the native hold and does not send on capture/start");
            giver.Begin(request,now);check(native.Acquires==1,"duplicate request cannot acquire or dispatch a second handoff");
            native.BeforeGive=()=>check(Directory.GetFiles(root,"handoff-pending.json",SearchOption.AllDirectories).Length==1,"durable exact-item checkpoint exists before native give");
            giver.Tick(now.AddSeconds(2));native.Idle=false;native.Frame=native.Frame with{Position=new(0x12340001,10.8,10,1)};giver.Tick(now.AddSeconds(3));check(native.Gives==1,"own give busy state and bounded native approach do not abort or repeat the pending handoff");
            giver.ObserveNative("You give Toe Wrong Weapon.",now.AddSeconds(3));
            giver.ObserveNative("You give Samm Acid Tetsubo.",now.AddSeconds(3));
            giver.ObserveNative("You give Toe Acid Tetsubo.",now); // stale/pre-dispatch observation
            giver.ObserveNative("Stranger tells you, \"You give Toe Acid Tetsubo.\"",now.AddSeconds(3));
            native.Frame=native.Frame with{Items=[]};check(giver.Tick(now.AddSeconds(4))==null,"item disappearance plus a quoted player message cannot falsely confirm transfer");
            giver.ObserveNative("You give Toe Acid Tetsubo.",now.AddSeconds(4));
            var success=giver.Tick(now.AddSeconds(5));check(success?.Reply=="Handed you the Acid Tetsubo."&&native.Resumed&&!giver.Active,"native acknowledgment plus ownership loss completes handoff and releases owned pause");
            check(Directory.GetFiles(root,"handoff-pending.json",SearchOption.AllDirectories).Length==0,"confirmed transfer settles its checkpoint");
            native=new();giver=New();giver.Begin(request,now);giver.Tick(now.AddSeconds(2));
            var restarted=New();restarted.Begin(request,now.AddSeconds(4));check(native.Gives==1&&!restarted.Active&&restarted.Status.Contains("review"),"restart never replays an unresolved handoff");
            var timeout=giver.Tick(now.AddSeconds(18));check(timeout?.Reply.Contains("couldn't confirm")==true&&!native.Resumed,"unconfirmed transfer times out without another send or macro resume");
            giver.Begin(request,now.AddSeconds(25));check(!giver.Active&&native.Gives==1,"new remote requests cannot replay an uncertain handoff");giver.Clear();
            native=new(){Accepted=false};giver=New();giver.Begin(request,now);giver.Tick(now.AddSeconds(2));check(native.Gives==1&&giver.Status.Contains("wasn't confirmed")&&!native.Resumed,"native false return is treated as uncertain, not permission to resend");giver.Clear();
            native=new();giver=New();giver.Begin(request,now);giver.Tick(now.AddSeconds(2));native.Held=false;giver.Tick(now.AddSeconds(3));check(giver.Status.Contains("hold was interrupted")&&native.Gives==1&&!native.Resumed,"lost hold after dispatch retains uncertainty without repeating");giver.Clear();
            native=new();giver=New();giver.Begin(request,now);native.Frame=native.Frame with{Items=[native.Frame.Items[0] with{Created=999}]};giver.Tick(now.AddSeconds(2));check(native.Gives==0&&!giver.Active,"reused item ID cannot satisfy the bound creation identity");
            native=new();giver=New();giver.Begin(request,now);native.Frame=native.Frame with{Players=[new(789,"Toe",new(0x12340001,11,10,1))]};giver.Tick(now.AddSeconds(2));check(native.Gives==0&&!giver.Active,"recipient ID replacement cannot receive the bound request");
            native=new();giver=New();giver.Begin(request,now);giver.Stop();check(native.Gives==0&&!native.Resumed,"session interruption before dispatch releases without restarting a macro");
            foreach(string mode in new[]{"equipped","duplicate","container","stack","unknown","far","missing","not-player","busy"})
            {
                native=new();var frame=native.Frame;var item=frame.Items[0];
                native.Frame=mode switch{
                    "equipped"=>frame with{Items=[item with{Equipped=true}]},
                    "duplicate"=>frame with{Items=[item,item with{Id=124}]},
                    "container"=>frame with{Items=[item with{ItemType=512}]},
                    "stack"=>frame with{Items=[item with{Count=5,Stackable=true}]},
                    "unknown"=>frame with{Items=[item with{ItemType=0,QuantityKnown=false,Stackable=null}]},
                    "far"=>frame with{Players=[new(456,"Toe",new(0x12340001,20,10,1))]},
                    "missing"=>frame with{Items=[]},
                    "not-player"=>frame with{Players=[]},
                    _=>frame with{Blocker="Stop chest pulling first."}
                };
                giver=New();giver.Begin(request,now);check(!giver.Active&&native.Gives==0&&native.Acquires==0,"handoff refuses "+mode+" before any native action");
            }
            native=new(){Idle=false};giver=New();giver.Begin(request,now);giver.Tick(now.AddSeconds(11));check(!giver.Active&&native.Gives==0,"continuous busy activity cannot stall a handoff indefinitely");
            native=new();giver=New();giver.Begin(request,now);native.Frame=native.Frame with{Position=new(0x12340001,11,10,1)};giver.Tick(now.AddSeconds(2));check(native.Gives==0&&!giver.Active,"movement cancels before native dispatch");
            native=new();giver=New();giver.Begin(request,now);giver.Tick(now.AddSeconds(2));native.Frame=native.Frame with{Items=[],RecipientOwnsItem=true};check(giver.Tick(now.AddSeconds(3))?.Reply.StartsWith("Handed you")==true,"exact native recipient ownership can confirm a transfer without its chat result");
            check(double.IsPositiveInfinity(HandoffPosition.Distance(new(0x12340101,10,10,1),new(0x12340102,10,10,1))),"different interior coordinate frames are never treated as nearby");
        }
        finally{if(Directory.Exists(root))Directory.Delete(root,true);}
    }
}

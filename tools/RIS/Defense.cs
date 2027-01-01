namespace RynthIntelligence;
public sealed partial class RisPlugin {
    sealed class Trial(Notice n,Destination target,long now){
        public Notice Start=n;
        public Destination Center=target;
        public Field Field=new();
        public RewardWatch Rewards=new();
        public DefenseSettings Settings=new();
        public long Expires=now+20*60_000,Scan,Check,Wait,OutsideSince;
        public bool OnSite,Prepared,OwnMacro,Settling,FinishSeen,Combat;
        public int Trips,Legs,Jumps;
        public long AirUntil;
        public uint Locked,Shared;
        public int Before=-1;
        public bool Sent,Completed;

        public volatile string Focus="";
        public int Hits;
        public volatile bool Paid,Hunt;
        public bool Victory,Returning,WasRunning,Stationary;
        public Destination? Origin;
        public long NextUse;
        public string Outcome="";
    }
    volatile Trial? trial;
    volatile bool defend;
    volatile string trialHud="";
    void Observe(Notice n,string raw,DateTime utc,long now,bool manual=false){
        if(trial==null){
            travel.Signal(n,utc,now,manual);
            if(!defend||!travel.Live||travel.Site!=n.Site||travel.Target==null)return;
            trial=new(n,travel.Target,now);totals.Trials++;
            if(trial.Center.Valley&&ActivityReader.Running(Host)==true){
                trial.WasRunning=true;
                if(Host.TryGetPlayerPose(out var block,out var px,out var py,out _,out _,out _,out _,out _)){
                    Pose start=new(block,px,py);
                    if(start.Outdoor)trial.Origin=new("Previous hunt",start.North,start.East);
                }
                LocalCommand("/ra hunt status");
            }
            Host.Log("[RIS] Defense requested | "+n.Place+" | "+opening);
        }
        var t=trial;
        if(t.Start.Site!=n.Site||t.Rewards.Ended)return;
        if(n.Terminal){t.Completed=n.Phase==Phase.Completed;t.Victory=n.SpeakToCaptain;t.FinishSeen=true;return;}
        if(n.Phase is Phase.Started or Phase.Progress){
            t.Field.Started=true;
            var families=Field.Families(raw);
            if(families.Length>0)t.Field.Factions=families;
        }
    }
    void Hit(Session who,string line){
        var t=trial;
        if(t!=null&&ReferenceEquals(who,owner)&&t.WasRunning&&!t.OnSite&&!t.Returning&&line.StartsWith("[RynthAi] Outdoor hunt: on,",StringComparison.Ordinal))t.Hunt=true;
        if(t!=null&&ReferenceEquals(who,owner)&&t.Victory&&!t.Returning&&t.Center.Valley&&(t.FinishSeen||t.Rewards.Ended)&&ValleyRoute.Paid(line.Trim())){
            if(!t.Paid)Interlocked.Increment(ref totals.Payouts);t.Paid=true;return;
        }
        if(t==null||!ReferenceEquals(who,owner)||!t.OnSite||t.FinishSeen||t.Rewards.Ended)return;
        var focus=t.Focus;
        if(focus.Length>0&&Participation.Damage(line,focus)&&Interlocked.Increment(ref t.Hits)==1)
            {Interlocked.Increment(ref totals.Participation);Host.Log("[RIS] First matching damage | "+focus+" | credit unverified");}
    }
    bool LocalCommand(string cmd){
        dispatching=true;
        try{return Host.InvokeChatParser(cmd);}finally{dispatching=false;}
    }
    void ReleaseLock(Trial t){
        t.Focus="";
        if(t.Locked!=0){LocalCommand("/ra targetlock off");t.Locked=0;}
    }
    bool Release(Trial t,Session who){
        t.Focus="";
        if(Host.GetPlayerId()!=who.Id||!ReferenceEquals(who,owner))return false;
        EventHost api=new(Host);
        if(t.OwnMacro&&ActivityReader.Running(Host)==true)ActivityReader.Pause(Host);
        t.OwnMacro=false;
        ReleaseLock(t);
        string failed=t.Settings.Restore(api.Get,api.Set);
        t.Combat=false;t.Prepared=false;t.Settling=false;
        if(failed.Length!=0)Host.Log("[RIS] Check restoration | "+failed);
        return failed.Length==0;
    }
    void EndTrial(Session who,string reason,bool overrideNav=false){
        if(trial is {} t){
            if(!Release(t,who))reason+=" | check settings";
            Host.Log($"[RIS] {reason} | matching hits {t.Hits} | candidates {t.Rewards.Count}");
        }
        trial=null;defend=false;trialHud="";
        var stop=travel.Finish(reason);
        if(!overrideNav)Dispatch(who,stop);
    }
    void ToggleCombat(Trial t,EventHost api,bool on){
        if(t.Combat==on)return;
        string wanted=on?"1":"0";
        if(!api.Set("EnableCombat",wanted)||api.Get("EnableCombat")!=wanted)
            throw new InvalidOperationException("Combat switch failed");
        t.Settings.Expect("EnableCombat",wanted);t.Combat=on;
    }
    void ReturnToEvent(Trial t,Session who,long now,string reason){
        if(t.Stationary){EndTrial(who,"Local defense ended | "+reason);return;}
        if(!Release(t,who)||++t.Trips>4){EndTrial(who,"Check event position");return;}
        t.OnSite=false;t.OutsideSince=0;t.Wait=now+1000;t.Check=0;
        if(t.Center.Valley&&reason=="Death"){
            t.Center=Destination.From(t.Start)!;t.Legs=t.Jumps=0;t.AirUntil=0;
        }
        travel.Return(t.Start,t.Center,now,t.Field.Limit);
        Host.Log("[RIS] "+reason+" | return to "+t.Center.Name);
    }
    void Defend(Session who,long now,bool haveVitals){
        if(trial is not {} t)return;
        EventHost api=new(Host);
        if(t.FinishSeen&&!t.Rewards.Ended){
            if(!Release(t,who)){EndTrial(who,"Check event settings");return;}
            Dispatch(who,travel.Finish("Event ended"));
            t.Rewards.MarkEnd(now);t.Scan=0;
        }
        if(t.Returning){
            if(travel.Live||!haveVitals||dead||Host.IsPortaling())return;
            bool arrived=travel.Arrived;if(arrived)totals.Returns++;else totals.ReturnFailures++;
            EndTrial(who,t.Outcome+(arrived?" | returned":" | return failed"));
            if(arrived&&ReferenceEquals(owner,who)&&Host.GetPlayerId()==who.Id&&ActivityReader.Running(Host)==false){
                if(t.Hunt)LocalCommand("/ra hunt start");
                if(ActivityReader.Running(Host)==false)api.Run();
            }
            return;
        }
        if(t.Center.Valley&&t.Rewards.Ended&&(t.Paid||!t.Victory||now>=t.Rewards.Until)){
            t.Outcome=t.Paid?"Tulmada reward confirmed":"Tulmada payout unconfirmed";
            Host.Log("[RIS] "+t.Outcome);
            if(t.WasRunning&&t.Origin!=null&&ActivityReader.Running(Host)==false){
                t.Returning=true;travel.Return(t.Start,t.Origin,now,7);return;
            }
            EndTrial(who,t.Outcome);return;
        }
        if(t.Rewards.Ended&&now>=t.Rewards.Until){
            EndTrial(who,$"Done | {t.Hits} hits | {t.Rewards.Count} candidates | payout unconfirmed");return;
        }
        if(!t.Rewards.Ended&&now>=t.Expires){EndTrial(who,"Event timeout | take control");return;}
        if(!haveVitals||!Host.HasIsPortaling||Host.IsPortaling())return;
        if(t.OnSite&&dead&&!t.Rewards.Ended){ReturnToEvent(t,who,now,"Death");return;}
        if(dead||travel.Live)return;
        if(!t.OnSite&&!t.Rewards.Ended){
            if(!travel.Arrived){EndTrial(who,travel.Status);return;}
            t.OnSite=true;t.Scan=0;t.Wait=now+600;
        }
        if(!Host.TryGetPlayerPose(out var cell,out var x,out var y,out var z,out _,out _,out _,out _))return;
        Pose here=new(cell,x,y);
        if(!here.Outdoor){
            if(t.OnSite&&!t.Rewards.Ended)ReturnToEvent(t,who,now,"Left area");
            return;
        }
        if(t.Rewards.Ended){
            bool scanDue=now>=t.Scan;
            if(scanDue){
                t.Scan=now+2000;
                if(t.Center.Distance(here)<=65)api.Scan(t.Rewards,t.Center,t.Center.Valley,out _);
            }
            if(t.Victory&&t.Center.Valley){
                trialHud="Claiming Tulmada reward | waiting for confirmation";
                if(api.CaptainId!=0&&now>=t.NextUse&&ValleyRoute.Floor(here,z)&&
                   Host.GetPlayerId()==who.Id&&ReferenceEquals(owner,who)&&!t.Paid&&ActivityReader.Running(Host)==false){
                    t.NextUse=now+5000;
                    bool used=Host.UseObject(api.CaptainId);
                    Host.Log("[RIS] Tulmada interaction | accepted="+used);
                }
                return;
            }
            if(!t.Center.Valley&&t.Completed&&t.OnSite&&scanDue){
                if(t.Sent&&api.Crates()>t.Before){
                    totals.Payouts++;EndTrial(who,"Event Crate received | unopened");return;
                }
                if(!t.Sent&&api.SharedId!=0&&api.SharedId==t.Shared&&now>=t.NextUse&&
                   ReferenceEquals(owner,who)&&Host.GetPlayerId()==who.Id&&ActivityReader.Running(Host)==false){
                    t.Before=api.Crates();
                    if(t.Before>=0){
                        t.NextUse=now+5000;
                        t.Sent=Host.UseObject(t.Shared);
                        Host.Log($"[RIS] Shared reward 0x{t.Shared:X8} accepted={t.Sent}");
                    }
                }
                t.Shared=api.SharedId;
            }
            trialHud=t.Sent?"Waiting for Event Crate":$"Reward watch | {t.Rewards.Count} candidates\n"+t.Rewards.Latest;
            return;
        }
        if(t.Center.Valley&&!t.Stationary&&!t.Prepared){
            if(now<t.Wait||now<t.AirUntil)return;
            bool floor=ValleyRoute.Floor(here,z);
            if(floor){
                t.Center=ValleyRoute.Hold;t.Field.GuardCaptain();
            }else if(ValleyRoute.Launch(here,z)){
                if(Walking()!=false||ActivityReader.Running(Host)!=false||++t.Jumps>2||
                   !LocalCommand("/ra jumpsw 354 1000")){EndTrial(who,"Check Valley jump");return;}
                t.AirUntil=now+9500;trialHud="Descending to Tulmada";
                Host.Log("[RIS] Valley jump | checking floor after descent");return;
            }else if(!ValleyRoute.Upper(here,z)){
                if(t.OutsideSince==0)t.OutsideSince=now;
                if(now-t.OutsideSince>9000)EndTrial(who,"Unrecognized Valley elevation");
                return;
            }
            if(!floor||t.Center.Distance(here)>5){
                if(++t.Legs>5){EndTrial(who,"Check Valley approach");return;}
                t.OnSite=false;t.OutsideSince=0;
                travel.Return(t.Start,floor?t.Center:ValleyRoute.Rim,now,floor?5:4);return;
            }
        }
        if(now>=t.Scan){
            t.Scan=now+4000;
            api.Scan(t.Rewards,t.Center,t.Center.Valley,out var captain);
            if(!t.Center.Valley)api.Markers(t.Field,t.Center);
            else if(api.FightingCaptain)t.Field.Started=true;
        }
        if(!t.Stationary&&t.Field.Outside(t.Center.Distance(here))){
            if(t.OutsideSince==0)t.OutsideSince=now;
            ReleaseLock(t);
            if(now-t.OutsideSince>=(t.Center.Valley?500:3000))ReturnToEvent(t,who,now,"Outside guard radius");
            return;
        }
        if(t.Stationary&&t.Center.Distance(here)>60){EndTrial(who,"Left Tulmada | local defense released");return;}
        t.OutsideSince=0;
        if(now<t.Wait||now<t.Check)return;
        t.Check=now+(t.Hits==0?350:750);
        var running=ActivityReader.Running(Host);
        if(!t.Prepared){
            if(running==null){EndTrial(who,"RynthAi unavailable");return;}
            if(!t.Settling){
                if(running==true)ActivityReader.Pause(Host);
                if(!LocalCommand("/ra hunt stop")){EndTrial(who,"Could not suspend hunting");return;}
                t.Settling=true;t.Wait=now+600;return;
            }
            if(running==true){EndTrial(who,"Macro still active");return;}
            var error=t.Settings.Apply(who.Name,api.Get,api.Set);
            if(error!=""){EndTrial(who,error);return;}
            t.Prepared=true;t.OwnMacro=true;
            if(!t.Center.Valley)ToggleCombat(t,api,true);
            if(!api.Run()){EndTrial(who,"Could not start defense");return;}
            t.Wait=now+500;trialHud="Local defense | waiting for targets";return;
        }
        if(running!=true){EndTrial(who,"Macro stopped | manual control");return;}
        if(api.Get("EnableNavigation")!="0"||api.Get("EnableMeta")!="0"||api.Get("EnableLooting")!="0"){
            EndTrial(who,"Settings changed | manual control");return;
        }
        var enemies=api.Enemies(t.Center,here);
        if(!t.Field.Started){
            foreach(var e in enemies)if(t.Field.Before.Count<256)t.Field.Before.Add(e.Id);
        }
        var picked=t.Field.Pick(enemies,t.Locked,who.Name=="Toe"?28:22);
        if(picked==null||picked.Id!=t.Locked){
            ReleaseLock(t);
            if(picked!=null&&api.Select(picked)&&LocalCommand("/ra targetlock")){
                t.Locked=picked.Id;t.Focus=picked.Name;
                Host.Log($"[RIS] Preferred | {picked.Name} | level {picked.Level} | {picked.Range:F0} yd");
            }
        }
        ToggleCombat(t,api,t.Field.ShouldFight(t.Locked!=0));
        var boundary=t.Stationary?"stationary":t.Field.Wisps>0?$"{t.Field.Wisps} wisps":"fallback";
        var status=!t.Center.Valley&&t.Focus.Length==0?"Local combat":!t.Field.Started?"Waiting for start":t.Focus.Length==0?"Watching spawns":t.Focus;
        trialHud=$"{status} | {t.Hits} matching hits\n{(t.Center.Valley?t.Field.Limit:t.Field.GuardRadius):F0} yd guard ({boundary}) | credit unverified";
    }
}

namespace ACAI2.Rynth.MapHunt.Core;

// Called on the plugin pump only. Chat/render callbacks only enqueue explicit user requests.
public sealed class MapHuntController(IMapHuntBot bot,MapHuntProfile profile,Action prepareMeta,Action save,Action<string>? log=null)
{
    public const string MetaName="MapHunt App";
    private string startup="";
    private bool blocked,recovering;
    private double deadline,nextCheckpoint;
    private MapHuntRecovery? deathRecovery;
    private static readonly string[] CacheTraceChannels=["open","bound","failure"];
    private readonly string[] cacheTraceSeen=new string[CacheTraceChannels.Length];
    private bool deathWatched,wasDead,deathPrepared;
    private long lastWalk=long.MinValue;
    private (long Token,double At)? direct;
    public MapHuntView View {get;private set;}=MapHuntView.Idle;
    private double Num(string code)=>double.TryParse(bot.Evaluate(code),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out double n)&&double.IsFinite(n)?n:0;
    private void Set(string key,double n)=>bot.Evaluate("setvar["+key+","+MapHuntGeometry.Number(n)+"]");
    private string State=>bot.Evaluate("vtgetmetastate[]");
    public bool Owns
    {
        get {string s=bot.Evaluate("vtgetmeta[]").Replace('\\','/').Split('/').Last();if(s.EndsWith(".af",StringComparison.OrdinalIgnoreCase)||s.EndsWith(".met",StringComparison.OrdinalIgnoreCase))s=Path.GetFileNameWithoutExtension(s);return s.Equals(MetaName,StringComparison.OrdinalIgnoreCase);}
    }
    public void ImportPreferences()
    {
        double Read(string key,double fallback)=>Num("testpvar["+key+"]")==1?Num("getpvar["+key+"]"):fallback;
        profile.Preferences=new(Read("meshnav",profile.Preferences.Mesh?1:0)==1,(int)Read("maphunt_close",profile.Preferences.Close),(int)Read("maphunt_far",profile.Preferences.Far),(int)Read("maphunt_threshold",profile.Preferences.Threshold),Read("maphunt_combat_loot",profile.Preferences.CombatLoot?1:0)==1);
        profile.Preferences=profile.Preferences.Validated();Publish("Ready","Use Rynth Outdoor Hunt to collect treasure maps.","",false);
    }
    public void Preferences(MapHuntPreferences value)
    {
        profile.Preferences=value.Validated();ApplyPreferences();save();View=View with {Preferences=profile.Preferences};
    }
    private void ApplyPreferences()
    {
        var p=profile.Preferences.Validated();
        bot.Evaluate("setpvar[meshnav,"+(p.Mesh?1:0)+"]");bot.Evaluate("setpvar[maphunt_close,"+p.Close+"]");bot.Evaluate("setpvar[maphunt_far,"+p.Far+"]");bot.Evaluate("setpvar[maphunt_threshold,"+p.Threshold+"]");
        bot.Evaluate("setpvar[maphunt_combat_loot,"+(p.CombatLoot?1:0)+"]");
    }
    public void Begin(double time,bool automatic=false)
    {
        if(startup.Length>0||deathRecovery!=null&&profile.Active&&!blocked)return;
        blocked=false;
        if(!bot.Supported){blocked=true;Notice("RynthAi interfaces unavailable","MapHunt needs the stock RynthAi Script and RynthNav interfaces.");return;}
        if(bot.RecoveryBusy(time)){Notice("Waiting for recovery","Resume once RynthAi finishes corpse recovery.");return;}
        if(automatic&&bot.Running&&!Owns){blocked=true;Notice("Resume available","Another macro is running. Press Start / Resume when you are ready.");return;}
        deathRecovery=null;deathWatched=false;wasDead=false;deathPrepared=false;
        prepareMeta(); // install only this app's AF before stopping anything, so a bad path cannot interrupt a run
        profile.Active=true;save();Cleanup();Set("mh_schema",0);Set("mh_heartbeat",0);ApplyPreferences();
        bot.Command("/ra stop");bot.Command("/ra meta load MapHunt App.af");startup="load";deadline=time+15;lastWalk=long.MinValue;
        Notice("Starting","Loading the MapHunt workflow...");
    }
    public void Stop()
    {
        blocked=true;deathRecovery=null;deathWatched=false;profile.Active=false;profile.Event=null;save();startup="";Cleanup();if(Owns)bot.Command("/ra stop");Notice("Stopped","Preferences saved. This run will not restart after login.");
    }
    private void ClearMotion(){bot.Command("/ub clearmotion");direct=null;}
    public void Cleanup(bool clearMotion=true)
    {
        bot.FinishMeshWalk();
        if(!Owns)return;
        if(clearMotion)ClearMotion();else direct=null;
        bot.Evaluate("rasetsetting[EnableNavigation,0]");
        bot.Evaluate("if[getpvar[mh_pt_cache_pickup_held]==1,rasetsetting[`LootChestsMacroOff`,getpvar[mh_pt_cache_old_pickup]]]");bot.Evaluate("setpvar[mh_pt_cache_pickup_held,0]");
        bot.Evaluate("if[getpvar[mh_clear_held]==1,rasetsetting[MonsterRange,getpvar[mh_clear_old_range]]]");
        bot.Evaluate("setpvar[mh_clear_held,0]");
        bot.Evaluate("if[getpvar[mh_nearby_chests_held]==1,rasetsetting[LootNearbyChests,getpvar[mh_old_nearby_chests]]]");
        bot.Evaluate("setpvar[mh_nearby_chests_held,0]");
    }
    public void ObserveVitals(bool dead)
    {
        if(dead&&!wasDead&&deathWatched&&profile.Active)
        {
            deathRecovery=new MapHuntRecovery();
            deathPrepared=false;
        }
        wasDead=dead;
    }
    public void ObserveRecovery(string line,double now)
    {
        if(!deathWatched||!profile.Active)return;
        if(deathRecovery==null&&((line.StartsWith("[RynthAi] Your corpse is at ",StringComparison.Ordinal)&&!line.Contains(", died ",StringComparison.Ordinal))||
            line=="[RynthAi] You died — macro stopped (Stop Macro On Death is on)."||
            line.Contains("You do not need to recover your corpse",StringComparison.OrdinalIgnoreCase)))
            deathRecovery=new MapHuntRecovery();
        deathRecovery?.Observe(line,now);
    }
    public void ObserveManualStop()
    {
        deathWatched=false;
        if(deathRecovery==null)return;
        deathRecovery=null;
        blocked=true;
        profile.Active=false;
        profile.Event=null;
        save();
        Notice("Stopped","Automatic corpse recovery handoff cancelled.");
    }
    private void RecoverDeath(double time,string state)
    {
        var recovery=deathRecovery!;
        Set("mh_recovery_busy",1);
        if(wasDead||Num("getcharvital_current[1]")<=0)
        {
            Publish("Recovering after death","Waiting for respawn.",state,bot.Running);
            return;
        }
        if(!deathPrepared)
        {
            deathPrepared=true;
            Cleanup(clearMotion:!recovering);
            profile.Event=null;
            save();
            bot.Evaluate("rasetsetting[EnableLooting,1]");
            bot.Evaluate("rasetsetting[LootOwnCorpse,1]");
            bot.Evaluate("rasetsetting[TravelToOwnCorpse,1]");
            RetireInterruptedPickup("Interrupted before a confirmed pickup");
            if(state!="DEATH_WAIT")bot.Evaluate("vtsetmetastate[DEATH_WAIT]");
        }
        if(recovery.Advance(bot,time,recovering))
        {
            deathRecovery=null;
            Set("mh_recovery_busy",0);
            bot.Evaluate("vtsetmetastate[DEATH_READY]");
            Publish("Recovering after death","Corpse recovery settled. Preparing Outdoor Hunt.",state,true);
            return;
        }
        if(recovery.Failure is { } failure)
        {
            blocked=true;deathWatched=false;profile.Active=false;save();
            if(bot.Running){bot.Evaluate("vtsetmetastate[HOLD]");bot.Command("/ra stop");}
            Notice("Corpse recovery needs attention",failure);
            return;
        }
        Publish("Recovering after death","Waiting for RynthAi to finish recovering your corpse.",state,bot.Running);
    }
    public void Tick(double time)
    {
        if(blocked)return;
        recovering=bot.RecoveryBusy(time);
        if(startup.Length>0)
        {
            if(time>deadline)
            {
                startup="";blocked=true;profile.Active=false;save();Cleanup();if(Owns)bot.Command("/ra stop");
                Notice("Startup not confirmed","Check RynthAi and the app's workflow folder, then press Start / Resume.");return;
            }
            else if(startup=="load"&&Owns&&!bot.Running)
            {
                Set("mh_recovery_busy",recovering?1:0);
                RetireInterruptedPickup("Interrupted before a confirmed pickup");
                bot.Evaluate("vtsetsetting[EnableMeta,1]");bot.Evaluate("vtsetmetastate[Default]");bot.Command("/ra start");startup="arm";deadline=time+15;
            }
            else if(startup=="arm"&&Owns&&bot.Running&&Num("getvar[mh_schema]")==2){startup="";RestoreEvent();}
        }
        if(!Owns){deathWatched=false;deathRecovery=null;bot.FinishMeshWalk();if(startup.Length==0)Notice(profile.Active?"Resume available":"Ready","MapHunt is not the loaded meta. Press Start / Resume to use it.");return;}
        double utc=Num("getunixtime[]");string state=State;Set("mh_recovery_busy",recovering?1:0);Set("mh_heartbeat",utc);
        if(startup.Length>0)return;
        if(deathRecovery==null&&deathWatched&&profile.Active&&(state is "MAP_DEATH" or "DEATH_WAIT"))
        {
            deathRecovery=new MapHuntRecovery();
            deathPrepared=false;
        }
        if(deathRecovery!=null&&profile.Active){RecoverDeath(time,state);return;}
        if(state!="MAP_MESH_WAIT")bot.FinishMeshWalk();
        if(!bot.Running)
        {
            if(profile.Active){Cleanup();profile.Active=false;save();}
            deathWatched=false;
            Notice("Stopped","Press Start / Resume to continue.");return;
        }
        deathWatched=profile.Active;
        if(log!=null&&state.StartsWith("CACHE_",StringComparison.Ordinal))ReadCacheDiagnostics();
        if(!recovering&&Num("getvar[mh_schema]")==2)
        {
            if(state=="CACHE_CONFIRM")HandlePickup();
            else if(state=="CACHE_PICKUP_EXPIRED")
            {
                if(profile.PendingPickup!=null)HandlePickup();
                if(Num("getvar[tm_cache_sent]")!=1)
                {
                    if(profile.PendingPickup is { } pending)RetirePickup(pending,"Confirmation timed out");
                    else log?.Invoke("Currency confirmation expired without a saved pickup. Original request skipped.");
                    Set("mh_pickup_expired",1);
                    Set("tm_cache_sent",0);
                }
                bot.Evaluate("vtsetmetastate[CACHE_CONFIRM]");
            }
        }
        if(state=="MAP_FAILURE_LOG"&&Num("getvar[mh_failure_pending]")==1)
        {
            double id=Num("getvar[mh_failure_id]");
            string location=bot.Evaluate("getvar[mh_snag_pos]");
            string failureLocation=bot.Evaluate("getplayercoordinates[]");
            if(!MapHuntGeometry.TryCoordinates(location,out _,out _))location="unavailable";
            if(!MapHuntGeometry.TryCoordinates(failureLocation,out _,out _))failureLocation="unavailable";
            log?.Invoke($"Map {id:0} skipped after two detours. Snag {location}. Final position {failureLocation}. Coordinates NS|EW|Z.");
            Set("mh_failure_pending",0);
        }
        if((state is "DIRECT_WAIT" or "MAP_MESH_WAIT")&&Num("getvar[tm_walk_ack]")==1&&
            Num("coordinatedistanceflat[getplayercoordinates[],getvar[tm_watch_pos]]")>=3)
        {
            bot.Evaluate("setvar[tm_watch_pos,getplayercoordinates[]]");
            Set("mh_progress_at",utc);
        }
        if(state=="MAP_CLEAR")
        {
            double offset=Num("coordinatedistanceflat[getplayercoordinates[],getvar[mh_clear_anchor]]");
            int range=Math.Clamp((int)Math.Floor(27-offset),1,27);
            if(Num("ragetsetting[MonsterRange]")!=range)bot.Evaluate($"rasetsetting[MonsterRange,{range}]");
        }
        long token=(long)Num("getvar[mh_walk_token]");
        if(token!=lastWalk&&Num("getcharvital_current[1]")>0&&!recovering)
        {
            if(state=="MAP_MESH_WAIT")
            {
                lastWalk=token;
                double heading=Num("getvar[tm_mesh_heading]"),step=Num("getvar[tm_mesh_step]");
                string? end=null;
                if(heading>=0&&heading<360&&step>=4&&step<=180&&
                    MapHuntGeometry.TryCoordinates(bot.Evaluate("getplayercoordinates[]"),out double ns,out double ew))
                {
                    double angle=heading*Math.PI/180, offset=step/240;
                    end=bot.MeshWalk(profile.RynthAiFolder,ns+Math.Cos(angle)*offset,ew+Math.Sin(angle)*offset);
                }
                bool ok=MapHuntGeometry.TryCoordinates(end,out _,out _);
                if(ok)bot.Evaluate("setvar[tm_walk_target,`"+end+"`]");
                Set("tm_walk_ack",ok?1:-1);
            }
            else if(state=="DIRECT_WAIT")
            {
                lastWalk=token;ClearMotion();double heading=Num("getvar[tm_mesh_heading]");
                if(heading<0||heading>=360){Set("tm_walk_ack",-1);}
                else{bot.Command("/ub face "+MapHuntGeometry.Number(heading));direct=(token,time+1);}
            }
            else if(state is "CACHE_RETURN_WAIT" or "CACHE_APPROACH_WAIT" or "DIGSITE_RETURN_WAIT")
            {
                lastWalk=token;MoveToTarget(state);
            }
        }
        if(direct is { } d)
        {
            if(state!="DIRECT_WAIT"||recovering)ClearMotion();
            else if(time>=d.At){bot.Command("/ub setmotion Forward 1");Set("tm_walk_ack",1);direct=null;}
        }
        if(profile.Active&&time>=nextCheckpoint)
        {
            nextCheckpoint=time+5;
            string anchor=bot.Evaluate("getvar[tm_cache_anchor]");
            profile.Event=Num("getpvar[mh_tm_dig_active]")==1&&MapHuntGeometry.TryCoordinates(anchor,out _,out _)?new(anchor,Num("getvar[tm_event_deadline]"),Num("getvar[tm_doubloon_before]"),state):null;save();
        }
        var current=new MapHuntPreferences(Num("getpvar[meshnav]")==1,(int)Num("getpvar[maphunt_close]"),(int)Num("getpvar[maphunt_far]"),(int)Num("getpvar[maphunt_threshold]"),Num("getpvar[maphunt_combat_loot]")==1).Validated();
        if(current!=profile.Preferences){profile.Preferences=current;save();}
        Publish(Phase(state),bot.Evaluate("getvar[mh_status]"),state,true);
    }
    private void ReadCacheDiagnostics()
    {
        for(int i=0;i<CacheTraceChannels.Length;i++)
        {
            string row=bot.Evaluate("getvar[mh_cache_trace_"+CacheTraceChannels[i]+"]");
            if(row is "" or "0"||row==cacheTraceSeen[i])continue;
            cacheTraceSeen[i]=row;
            log?.Invoke(row);
        }
    }
    private void MoveToTarget(string state)
    {
        string target=bot.Evaluate("getvar[tm_walk_target]");
        (double NS,double EW)? goal=MapHuntGeometry.TryCoordinates(target,out double ns,out double ew)?(ns,ew):null;
        if(state=="CACHE_APPROACH_WAIT")goal=MapHuntGeometry.Approach(target,bot.Evaluate("getplayercoordinates[]"));
        bool ok=goal.HasValue&&bot.GoTo(goal.Value.NS,goal.Value.EW);
        Set("tm_walk_ack",ok?1:-1);
    }
    private double Inventory(uint template)=>Num($"getinventorycountbytemplatetype[{template}]");
    private void HandlePickup()
    {
        uint item=(uint)Num("getvar[tm_cache_pending]");
        if(profile.PendingPickup is { } pending)
        {
            if(item!=pending.Item||!bot.SourceChanged(pending)||
                (pending.Template==1004101&&Inventory(pending.Template)<=pending.InventoryBefore))return;
            Set("tm_cache_sent",1);
            log?.Invoke($"Pickup confirmed for cache {pending.Container}, item {pending.Item}, template {pending.Template}.");
            profile.PendingPickup=null;
            save();
            return;
        }
        if(Num("getvar[tm_cache_sent]")!=-1)return;
        uint container=(uint)Num("getvar[tm_cache_id]");
        uint template=(uint)Num("getvar[tm_cache_pending_template]");
        if(profile.SkippedPickups.Any(p=>p.Container==container&&p.Item==item))
        {
            Set("mh_pickup_expired",1);
            Set("tm_cache_sent",0);
            return;
        }
        if(item==0||container==0||template==0||bot.OpenContainer!=container||!bot.IsCache(container)||
            !bot.Contains(container,item)||bot.Template(item)!=template||
            (template is not (1004101 or 20630)&&Num($"wobjectgetobjectclass[wobjectfindbyid[{item}]]")!=15)||
            Num("getpvar[mh_mm_pickup_unresolved]")!=1||item!=Num("getpvar[mh_mm_pickup_item]")||
            container!=Num("getpvar[mh_mm_pickup_container]"))
        {
            log?.Invoke($"Pickup not sent for cache {container}, item {item}, template {template}: source validation failed (open cache {bot.OpenContainer}).");
            Set("tm_cache_sent",0);
            return;
        }
        double before=Inventory(template);
        Set("tm_cache_before_count",before);
        profile.PendingPickup=new(container,item,template,Math.Max(1,(int)Num("getvar[tm_cache_pending_amount]")),before);
        save();
        if(bot.MoveCurrency(item))
        {
            log?.Invoke($"Pickup requested from cache {container}, item {item}, template {template}, stack {profile.PendingPickup.Amount}, inventory before {before:0}.");
            return;
        }
        log?.Invoke($"Cache {container} refused currency item {item} (template {template}). Continuing with other rewards.");
        profile.PendingPickup=null;
        save();
        Set("tm_cache_sent",0);
    }
    private void RetirePickup(MapHuntPickup pickup,string reason)
    {
        string cache=bot.Evaluate($"wobjectfindbyid[{pickup.Container}]");
        double current=Inventory(pickup.Template);
        log?.Invoke($"{reason}. Cache {pickup.Container}, item {pickup.Item}, template {pickup.Template}, stack {pickup.Amount}, " +
            $"inventory {pickup.InventoryBefore:0} -> {current:0}, cache visible {cache!="0"}, open cache {bot.OpenContainer}. Pickup skipped without resend.");
        profile.SkipPickup(pickup);
        profile.PendingPickup=null;
        save();
    }
    private void RetireInterruptedPickup(string reason)
    {
        if(profile.PendingPickup is { } pickup)RetirePickup(pickup,reason);
        else if(Num("getpvar[mh_mm_pickup_unresolved]")==1)
        {
            uint container=(uint)Num("getpvar[mh_mm_pickup_container]"),item=(uint)Num("getpvar[mh_mm_pickup_item]");
            log?.Invoke($"Clearing a legacy currency marker for cache {container}, item {item}. Original request skipped without resend.");
            if(container!=0&&item!=0){profile.SkipPickup(new(container,item,0,1,0));save();}
        }
        bot.Evaluate("setpvar[mh_mm_pickup_unresolved,0]");
    }
    private void RestoreEvent()
    {
        var e=profile.Event;
        if(e==null||e.Deadline<=Num("getunixtime[]")||Num("getcharvital_current[1]")<=0||recovering||Num("getpvar[mh_mm_pickup_unresolved]")!=0||!MapHuntGeometry.TryCoordinates(e.Anchor,out _,out _))return;
        if(Num("coordinatedistanceflat[getplayercoordinates[],`"+e.Anchor+"`]")>55)return;
        bot.Evaluate("setvar[tm_cache_anchor,`"+e.Anchor+"`]");Set("tm_event_deadline",e.Deadline);Set("tm_doubloon_before",e.Doubloons);
        bot.Evaluate("setpvar[mh_tm_dig_active,1]");Set("tm_anchor_forced",0);Set("tm_anchor_retry_at",0);Set("tm_anchor_failures",0);Set("tm_aun_loot_active",0);
        if(e.State.StartsWith("CACHE_",StringComparison.Ordinal)){Set("tm_cache_deadline",Num("getunixtime[]")+300);bot.Evaluate("vtsetmetastate[CACHE_PREP]");}
        else bot.Evaluate("vtsetmetastate[ENCOUNTER]");
    }
    public void Fault(string message)
    {
        blocked=true;startup="";
        try{Cleanup();if(Owns)bot.Command("/ra stop");}catch{}
        Notice("Needs attention",message.Length>240?message[..240]:message);
    }
    private void Notice(string phase,string detail)=>Publish(phase,detail,"",false);
    private void Publish(string phase,string detail,string state,bool running)=>View=new(phase,detail,state,running,profile.Preferences);
    public static string Phase(string state)=>state switch
    {
        "HOLD"=>"Needs attention","HUNT" or "HUNT_COUNT"=>"Rynth Outdoor Hunt",
        _ when state.StartsWith("HUNT_",StringComparison.Ordinal)=>"Switching modes",
        "MAP_BATCH" or "MAP_SCAN_NEXT" or "MAP_SCAN_DELAY" or "MAP_SCAN_RANK"=>"Batching maps",
        "ENCOUNTER" or "ENCOUNTER_INIT"=>"Fighting dig event","MAP_DEATH" or "DEATH_WAIT" or "DEATH_READY"=>"Recovering after death",
        "CACHE_SPAWN_WAIT"=>"Waiting for cache to spawn",
        _ when state.StartsWith("CACHE_",StringComparison.Ordinal)=>"Collecting treasure",
        _ when state.StartsWith("DIGSITE_",StringComparison.Ordinal)=>"Returning to digsite",
        _ when state.StartsWith("RECOVERY_",StringComparison.Ordinal)=>"Recovering map attempt",
        _ when state.StartsWith("DIG_",StringComparison.Ordinal)=>"Digging",
        _=>"Following map"
    };
}

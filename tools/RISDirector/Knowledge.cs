using System.Text.Json;
using RynthIntelligence;

internal sealed record BloodRules(int TopUp,int RingMin,int HecMin,int Targets,int Critical,bool Ring,bool Hec,bool Imperil,bool Yield,bool Bolt,bool Bludge,bool Verified){
    public static BloodRules Default=>new(90,92,90,2,60,true,true,true,false,true,false,false);
    public static BloodRules Parse(JsonElement root){
        int N(string key,int min,int max)=>Math.Clamp(root.GetProperty(key).GetInt32(),min,max);
        bool B(string key)=>root.GetProperty(key).GetBoolean();
        int top=N("TopUp",75,100);
        return new(top,Math.Max(top,N("RavenHp",85,100)),Math.Max(top,N("HecHp",65,100)),
            N("RingCount",1,8),N("Critical",20,85),B("Ring"),B("Hec"),B("Imperil"),B("Yield"),B("Bolts"),B("Bludge"),true);
    }
    public static BloodRules Saved(){
        try{
            var path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "RynthBloodMage",$"DreamWeave-{Frame.Samm:X8}.json");
            using var input=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
            if(input.Length>65536)return Default;
            using var json=JsonDocument.Parse(input);
            return Parse(json.RootElement);
        }catch(Exception){return Default;}
    }
}

internal static class Knowledge {
    public const string Books="Books (community cue) can mean the Captain Tulmada World Event. Verify the formal notice. Town Network to Eastham, Patriarch's Valley portal at 17.6N 63.5E, then descend from the rim to the crater floor. The landing alone is not participation. Defend the Captain and speak to him after victory.";
    const string Shared="These are preferred tactics, not live proof of a facet, spell, charge count, aggro, equipment, or line of sight. Do not claim an ability is ready or assume the caster is taking damage just because creatures are close.";
    const string War="Alternate War facet: use conventional ranged magic and cover. On a difficult Drift stone activation, regain combat immediately and fall back down the hall for separation. Never transfer Blood Mage sacrifices to War.";
    const string Archer="High-defense archer. Blunt bow handles mixed resistance. Quiver manages fletching. Shooting triggers abilities automatically. Never recommend crafting, manual ability activation, changes to equipment or casting. Recommend only positioning or accuracy. Keep enemies in front, especially confirmed shooters. LikelyRearFire means a physical hit matched a distant rear attacker in the last four seconds. Projectile type is inferred. Rear counts are possible threats within 5 and 5-40 yards, never proof of ranged fire. Accuracy trades arrow speed for hits. Baseline 50%, current slider unknown. Only raise by five percentage points at a time for repeated evades. Only lower for known very low missile defense, never infer it from hits. Never chase at events.";
    public static string BowTip(Tactics t){
        if(t.LikelyRearFire)return "Recent physical hit from a likely rear shooter. Face the threat or shield your back within the fight.";
        if(t.PhysicalThreat==2)return "You evaded a likely rear attack. Face the shooter if safe.";
        if(t.PhysicalThreat==1)return "Ranged candidate behind you. Check for incoming shots.";
        if(t.RearDistant>0)return "Check behind for shooters. Face confirmed ranged threats and keep your back protected.";
        if(t.RearClose>0)return "Turn to keep the pack in front. Protect your back without leaving the fight.";
        if(t.Pressure)return "Guard your back and face incoming fire. Use nearby cover if available.";
        if(t.FrequentEvades)return "If still fighting the same enemy and below maximum, raise accuracy by 5 percentage points once (max 100%). Wait for fresh shots before another change.";
        if(t.Outcomes==12&&t.Evades==0)return "Only if missile defense is known to be very low, try less accuracy for faster arrows.";
        return "Keep a clear lane and protect your back. Usual accuracy is 50%.";
    }
    const string Blood="Preferred Blood Mage. Deliberate close packs benefit Curse of Raven Fury: eight radial projectiles, possible multiple hits on large targets. Never recommend making space solely for proximity. At five Blood Charges, rank-one Exsanguinate empowers Raven Fury or Martyr's Hecatomb at three times the normal pool bonus; Weakened Blood can bypass 25% drain resistance. Do not advise Harm. Health before spending; excess drains can support pets.";
    public static string Local()=> "Samm | "+Blood+"\n"+War+"\n"+Settings(BloodRules.Saved())+"\nToe | "+Archer+"\n"+Books+"\n"+Shared;
    static string Settings(BloodRules b)=>
        $"{(b.Verified?"Saved":"Fallback")} thresholds: top up below {b.TopUp}%, emergency heal below {b.Critical}%, Raven Fury at {b.RingMin}%+ with {b.Targets}+ valid enemies inside 4.5 game units, Hecatomb at {b.HecMin}%+. "+
        $"Enabled preferences: Raven={b.Ring}, Hecatomb={b.Hec}, Bolt={b.Bolt}, Imperil with Malediction={b.Imperil}, Magic Yield VII={b.Yield}, bludgeoning vulnerability={b.Bludge}. Respect disabled options.";
    internal static string Card(Tactics t,BloodRules b,string build){
        string scene=t.CaptainNearby?"Captain Tulmada is friendly both as NPC and combatant. Stand beside him on the crater floor, hit nearby Drifted mobs without chasing, never target the Captain or enable roaming. Speak to him after victory. ":t.AvatarWatch?"Allegiance Avatar is an ally. Healing can interrupt its opening buff cycle. On death wait still for automatic return. ":
            t.WorldTrial?"Stay inside the event boundary. Secure a hit on a real event enemy early; do not chase or target town wildlife. ":"";
        if(t.Style=="caster"&&t.AvatarWatch)scene+="Healing interrupts the opening ally buff cycle; support the party if enabled. ";
        if(build=="unknown")return Shared+" "+scene+"Unverified loadout. Give positioning advice only.";
        if(t.Style=="archer"&&!t.FacingKnown)scene+="No live facing or bow read. Do not claim any current accuracy or orientation. ";
        if(t.Style=="archer")return Shared+" "+(t.AvatarWatch?"Avatar is friendly. On death wait still for automatic return. ":scene)+(build=="rogue"?"Rogue selected. Unknown skills, use generic survival advice only.":Archer+" Priority: "+BowTip(t));
        if(build=="war")return Shared+" "+scene+War;
        var priority=t.HpPct<b.Critical?"Prioritize immediate self-healing.":t.HpPct<b.TopUp?"Use Drain Health I when in range to restore HP before another sacrifice.":
            t.HpChange<=-20?"Health dropping fast: stabilize before spending.":
            b.Ring&&t.InRing>=b.Targets&&t.HpPct>=b.RingMin?"Hold the pack for Raven Fury if targets are eligible. Do not kite a healthy pack.":
            t.InRing>=b.Targets&&t.HpPct<b.RingMin?"Recover HP to the ring threshold; avoid spending yet.":
            b.Hec&&t.HpPct>=b.HecMin?"Prefer Hecatomb for a lone or distant valid target.":b.Bolt?"Prefer Bloodstone Bolt for safe ranged pressure.":"Maintain health.";
        return Shared+" "+scene+(build=="auto"?"Assume Blood Mage conditionally; if War, avoid Blood Mage suggestions. ":"")+Blood+" "+Settings(b)+" InRing counts nearby candidates, not guaranteed hits. Use Drain Health I when recovering; no generic backpedaling suggestion. "+" "+priority;
    }

    public static string Build(string style){
        var key=style=="caster"?"RIS_SAMM_FACET":"RIS_TOE_FACET";
        var value=Environment.GetEnvironmentVariable(key)?.ToLowerInvariant();
        return (style,value) switch{("caster","war")=>"war",("caster","blood")=>"blood",("archer","rogue")=>"rogue",("archer","bow")=>"bow",_=>"auto"};
    }
    public static string Context(Tactics t){
        string build=Codex.Resolve(t.Style,Build(t.Style));
        return "PhysicalThreat 1 means possible rear ranged enemy, 2 likely rear attack evaded, 3 likely rear damaging hit. Only physical threats depend on facing. SpellHit and SpellResisted are independent recent outcomes. Never advise turning against magic. "+Card(t,t.Style=="caster"?BloodRules.Saved():BloodRules.Default,build)+Codex.Prompt(t,build);
    }
}

using ACAI2.Rynth.Core.Keyfer;
using System.Text.Json;
namespace ACAI2.Rynth.Plugin;

public sealed partial class PilotPlugin
{
    private DateTime nextInventoryWarning;
    private DateTime nextInventoryPoll,nextInventoryDetails;
    private CachedSpellNames? spellNames;
    private readonly System.Collections.Concurrent.ConcurrentQueue<uint> deletedInventoryIds=new();
    private int deletedInventoryCount,lostInventoryEvents;
    private void QueueInventoryDelete(uint id)
    {
        if(Interlocked.Increment(ref deletedInventoryCount)>1024){Interlocked.Decrement(ref deletedInventoryCount);Interlocked.Exchange(ref lostInventoryEvents,1);return;}
        deletedInventoryIds.Enqueue(id);
    }
    private void DrainInventoryDeletes(KeyferSession session,DateTime now)
    {
        if(Interlocked.Exchange(ref lostInventoryEvents,0)!=0){chestItems.Clear();receiptIds.Clear();session.ForgetItemOrigins(now);}
        while(deletedInventoryIds.TryDequeue(out uint id)){Interlocked.Decrement(ref deletedInventoryCount);chestItems.Remove(id);receiptIds.Remove(id);session.ForgetItem(id,now);}
    }
    private readonly Dictionary<uint,(uint Template,string Name,string[] Spells)> inventoryDetails=[];
    private void ResetInventoryObservation(){nextInventoryPoll=nextInventoryDetails=DateTime.MinValue;spellNames=null;inventoryDetails.Clear();while(deletedInventoryIds.TryDequeue(out _))Interlocked.Decrement(ref deletedInventoryCount);Interlocked.Exchange(ref lostInventoryEvents,0);}
    private static readonly string[] MaterialLabels=",Ceramic,Porcelain,Cloth,Linen,Satin,Silk,Velvet,Wool,Gem,Agate,Amber,Amethyst,Aquamarine,Azurite,BlackGarnet,BlackOpal,Bloodstone,Carnelian,Citrine,Diamond,Emerald,FireOpal,GreenGarnet,GreenJade,Hematite,ImperialTopaz,Jet,LapisLazuli,LavenderJade,Malachite,Moonstone,Onyx,Opal,Peridot,RedGarnet,RedJade,RoseQuartz,Ruby,Sapphire,SmokeyQuartz,Sunstone,TigerEye,Tourmaline,Turquoise,WhiteJade,WhiteQuartz,WhiteSapphire,YellowGarnet,YellowTopaz,Zircon,Ivory,Leather,ArmoredilloHide,GromnieHide,ReedSharkHide,Metal,Brass,Bronze,Copper,Gold,Iron,Pyreal,Silver,Steel,Stone,Alabaster,Granite,Marble,Obsidian,Sandstone,Serpentine,Wood,Ebony,Mahogany,Oak,Pine,Teak".Split(',');
    private static readonly string[] SetLabels="Invalid,Test,Test2,Unknown3,CarraidasBenediction,NobleRelic,AncientRelic,AlduressaRelic,Ninja,EmpyreanRings,ArmMindHeart,ArmorPerfectLight,ArmorPerfectLight2,Soldiers,Adepts,Archers,Defenders,Tinkers,Crafters,Hearty,Dexterous,Wise,Swift,Hardened,Reinforced,Interlocking,Flameproof,Acidproof,Coldproof,Lightningproof,SocietyArmor,ColosseumClothing,GraveyardClothing,OlthoiClothing,NoobieArmor,AetheriaDefense,AetheriaDestruction,AetheriaFury,AetheriaGrowth,AetheriaVigor,RareDamageResistance,RareDamageBoost,OlthoiArmorDRed,OlthoiArmorCRat,OlthoiArmorCRed,OlthoiArmorDRat,AlduressaRelicUpgrade,AncientRelicUpgrade,NobleRelicUpgrade,CloakAlchemy,CloakArcaneLore,CloakArmorTinkering,CloakAssessPerson,CloakLightWeapons,CloakMissileWeapons,CloakCooking,CloakCreatureEnchantment,CloakCrossbow,CloakFinesseWeapons,CloakDeception,CloakFletching,CloakHealing,CloakItemEnchantment,CloakItemTinkering,CloakLeadership,CloakLifeMagic,CloakLoyalty,CloakMace,CloakMagicDefense,CloakMagicItemTinkering,CloakManaConversion,CloakMeleeDefense,CloakMissileDefense,CloakSalvaging,CloakSpear,CloakStaff,CloakHeavyWeapons,CloakThrownWeapon,CloakTwoHandedCombat,CloakUnarmedCombat,CloakVoidMagic,CloakWarMagic,CloakWeaponTinkering,CloakAssessCreature,CloakDirtyFighting,CloakDualWield,CloakRecklessness,CloakShield,CloakSneakAttack,Ninja_New,CloakSummoning,ShroudedSoul,DarkenedMind,CloudedSpirit,MinorStingingShroudedSoul,MinorSparkingShroudedSoul,MinorSmolderingShroudedSoul,MinorShiveringShroudedSoul,MinorStingingDarkenedMind,MinorSparkingDarkenedMind,MinorSmolderingDarkenedMind,MinorShiveringDarkenedMind,MinorStingingCloudedSpirit,MinorSparkingCloudedSpirit,MinorSmolderingCloudedSpirit,MinorShiveringCloudedSpirit,MajorStingingShroudedSoul,MajorSparkingShroudedSoul,MajorSmolderingShroudedSoul,MajorShiveringShroudedSoul,MajorStingingDarkenedMind,MajorSparkingDarkenedMind,MajorSmolderingDarkenedMind,MajorShiveringDarkenedMind,MajorStingingCloudedSpirit,MajorSparkingCloudedSpirit,MajorSmolderingCloudedSpirit,MajorShiveringCloudedSpirit,BlackfireStingingShroudedSoul,BlackfireSparkingShroudedSoul,BlackfireSmolderingShroudedSoul,BlackfireShiveringShroudedSoul,BlackfireStingingDarkenedMind,BlackfireSparkingDarkenedMind,BlackfireSmolderingDarkenedMind,BlackfireShiveringDarkenedMind,BlackfireStingingCloudedSpirit,BlackfireSparkingCloudedSpirit,BlackfireSmolderingCloudedSpirit,BlackfireShiveringCloudedSpirit,ShimmeringShadowsSet,BrownSocietyLocket,YellowSocietyLocket,RedSocietyBand,GreenSocietyBand,PurpleSocietyBand,BlueSocietyBand,GauntletGarb,ParagonMissile,ParagonCaster,ParagonMelee".Split(',');
    private CarriedItem ReadCarriedItem(uint id,out uint owner,out uint wearer,out bool? mayContain)
    {
        if(!Host.TryGetObjectName(id,out string name)||!Host.TryGetObjectWcid(id,out uint template)||
            !Host.TryGetObjectOwnershipInfo(id,out owner,out wearer,out _))throw new InvalidOperationException("Inventory metadata unavailable");
        int? maximum=Host.TryGetObjectIntProperty(id,11,out int max)?max:null;
        bool stackRead=Host.TryGetObjectIntProperty(id,12,out int n);
        bool quantityKnown=stackRead&&n>0||maximum.HasValue&&maximum<=1;
        int count=stackRead&&n>0?n:1; // placeholder only when QuantityKnown is false
        bool? stackable=maximum.HasValue?maximum>1:count>1?true:null;
        bool a=Host.TryGetObjectIntProperty(id,6,out int slots),b=Host.TryGetObjectIntProperty(id,7,out int packs);
        mayContain=slots>0||packs>0?true:a&&b?false:null;
        uint type=Host.TryGetObjectIntProperty(id,1,out int t)?unchecked((uint)t):0;
        if((type&512u)!=0)mayContain=true; // known container type overrides a cold zero capacity
        long created=Host.TryGetObjectIntProperty(id,98,out int c)&&c>0?c:0;
        string[] spells=inventoryDetails.TryGetValue(id,out var d)&&d.Template==template&&d.Name==name?d.Spells:[];
        string spellStatus="Optional display-cache names; an empty list does not prove no spells.";
        if(Host.HasGetObjectSpellIds&&Host.HasHasAppraisalData&&Host.HasAppraisalData(id))
        {
            var ids=new uint[33];int size=Host.GetObjectSpellIds(id,ids,ids.Length);
            if(size>=0&&size<ids.Length)
            {
                spellNames??=new(Host);
                var resolved=ids.Take(size).Select(spellNames.Name).ToArray();
                spells=resolved.OfType<string>().ToArray();
                spellStatus=resolved.All(x=>x!=null)?"Complete spell list from native cached appraisal; not a fresh identify.":"Partial native cached spell list; some names are not available yet. Do not infer missing spells.";
            }
            else spellStatus="Native cached spell list unavailable or exceeds 32; optional display-cache names may be incomplete.";
        }
        // Optional identify cache. Unknown values stay absent.
        var fields=new List<string>();
        if(Host.HasHasAppraisalData&&Host.HasAppraisalData(id))
        {
            if(Host.TryGetObjectIntProperty(id,44,out int damage))fields.Add("Damage "+damage);
            if(Host.TryGetObjectIntProperty(id,28,out int armor))fields.Add("AL "+armor);
            if(Host.TryGetObjectIntProperty(id,45,out int mask))
            {
                string[] elements=["Slash","Pierce","Bludgeon","Cold","Fire","Acid","Lightning"];
                for(int bit=0;bit<elements.Length;bit++)if((mask&(1<<bit))!=0)fields.Add(elements[bit]);
            }
            if(Host.TryGetObjectIntProperty(id,105,out int raw))fields.Add("Raw workmanship "+raw);
            if(Host.TryGetObjectIntProperty(id,131,out int mat)&&mat>0&&mat<MaterialLabels.Length)fields.Add(MaterialLabels[mat]);
            if(Host.TryGetObjectIntProperty(id,265,out int set)&&set>0&&set<SetLabels.Length)fields.Add(SetLabels[set]+" set");
            ExtraStats(id,fields);
        }
        return new(id,template,name,count,type,created,wearer==Host.GetPlayerId(),spells,stackable,quantityKnown,spellStatus,string.Join(", ",fields));
    }
    private void SampleCarriedInventory(KeyferSession session,uint player,DateTime now)
    {
        if(now<nextInventoryPoll)return;nextInventoryPoll=now.AddSeconds(3);
        spellNames??=new(Host);spellNames.Budget=32;
        try
        {
            if(Host.GetPlayerId()!=player)throw new InvalidOperationException("Character changed");
            if(!Host.HasGetContainerContents||!Host.HasGetObjectOwnershipInfo||!Host.HasGetObjectWcid||!Host.HasGetObjectIntProperty)
                throw new InvalidOperationException("Cached inventory APIs unavailable");
            if(now>=nextInventoryDetails)
            {
                nextInventoryDetails=now.AddSeconds(30);inventoryDetails.Clear();
                // Optional cached spell names only. The authoritative owned IDs,
                // counts and templates below never come from this display export.
                if(Host.HasGetPluginExportJson)
                {
                    try
                    {
                        string? json=Host.GetPluginExportJson("RynthAi","RynthPluginGetInventoryJson");
                        if(json is {Length:>0 and <=1048576})
                        {
                            using var doc=JsonDocument.Parse(json);
                            if(doc.RootElement.TryGetProperty("schema",out var schema)&&schema.GetString()=="rynthcore.inventory/1"&&doc.RootElement.TryGetProperty("items",out var exportedItems)&&exportedItems.ValueKind==JsonValueKind.Array&&exportedItems.GetArrayLength()<=2048)
                                foreach(var x in exportedItems.EnumerateArray())
                                    if(x.TryGetProperty("appraisal",out var a)&&a.ValueKind==JsonValueKind.Object&&a.TryGetProperty("spells",out var list)&&list.ValueKind==JsonValueKind.Array)
                                    {
                                        uint id=x.GetProperty("id").GetUInt32(),type=x.GetProperty("wcid").GetUInt32();string name=x.GetProperty("name").GetString()??"";
                                        var spells=list.EnumerateArray().Where(s=>s.ValueKind==JsonValueKind.String).Select(s=>s.GetString()??"").Where(s=>CarriedInventoryLedger.Text(s,100)).Take(32).ToArray();
                                        if(id!=0&&type!=0&&CarriedInventoryLedger.Text(name,160))inventoryDetails[id]=(type,name,spells);
                                    }
                        }
                    }catch{inventoryDetails.Clear();}
                }
            }
            var items=CarriedInventoryReader.Read(player,Host.GetContainerContents,id=>
            {
                var item=ReadCarriedItem(id,out uint container,out uint wield,out bool? pack);
                return new OwnedInventoryEntry(item,container,wield,pack);
            });
            if(Host.GetPlayerId()!=player||items.Length==0)throw new InvalidOperationException("Character changed or inventory is not confirmed");
            session.ObserveInventory(items,now);
        }
        catch(Exception ex)
        {
            session.InventoryUnavailable(now);
            if(now>=nextInventoryWarning){nextInventoryWarning=now.AddMinutes(1);Local("[Keyfer] Pack scan unavailable: "+ex.GetType().Name+" "+ex.Message);}
        }
    }
    private bool ObjectBelongsToPlayer(uint id,uint player)
    {
        var seen=new HashSet<uint>();
        for(int depth=0;id!=0&&depth<16&&seen.Add(id);depth++)
        {
            if(id==player)return true;
            if(!Host.TryGetObjectOwnershipInfo(id,out uint owner,out uint wearer,out _))return false;
            if(wearer==player)return true;id=owner;
        }
        return false;
    }
}

using System.Numerics;
using System.Runtime.InteropServices;
using ACAI2.Rynth.Ui;
using ImGuiNET;
using RynthCore.PluginCore;
using RynthCore.PluginSdk;

namespace ACAI2.Rynth.QuiverToolbar;

public sealed unsafe class QuiverLauncher : RynthPluginBase
{
    internal static readonly ToolbarWindow Window = new("quiver-tender", "Quiver Tender", "\uE532", 300, 140);
    public override uint MinimumApiVersion => 92;

    private const uint MissileWeapons = 47, Fletching = 37;
    private const uint WeaponSlot = 0x00400000, AmmoSlot = 0x00800000, ContainerType = 0x200;
    private const uint CreatureType = 0x10;
    private const uint MacroRunning = 1, Combat = 1 << 2, Crafting = 1 << 7;
    private const uint BusyActivities = (1 << 1) | Combat | (1 << 3) | (1 << 4) |
        (1 << 5) | (1 << 6) | Crafting | (1 << 9);
    private const int PeaceMode = 1;
    private const int RefillBelow = 1000, RefillTo = 5000;
    private const double SafeDistanceMetres = 10 * 0.9144;

    private readonly uint[] contents = new uint[256];
    private uint character, lastHealth, lastCell;
    private Vector3 lastPosition;
    private bool trained, refill, holding, confirmationArmed;
    private long nextTick, nextSkill, nextInventory, hurtAt, killAt, quietSince, retryAt, peaceBy;
    private long holdBy, movedAt, leaseUntil, avoidRecipeUntil;
    private ArrowRecipe? avoidRecipe;
    private Pending? pending;
    private Inventory? inventory;
    private HudState display = new(false, null, "Waiting for a missile character.");

    private sealed record HudState(bool Visible, int? Count, string Detail);
    private sealed record Stack(uint Id, uint Template, string Name, int Count, int Max, bool Equipped);
    private sealed record Inventory(bool Bow, bool AmmoSlotFilled, Stack[] Arrows, Dictionary<string, uint> Inputs)
    {
        internal int Count => Arrows.Sum(stack => stack.Count);
    }

    private enum ActionKind { Craft, Equip, Merge }
    private sealed record Pending(ActionKind Kind, uint Target, int Before, long WaitUntil, long Expires,
        ArrowRecipe? Recipe = null);

    // The published RynthAi interfaces are append-only. Only these prefixes are used.
    [StructLayout(LayoutKind.Sequential)]
    private struct AiActivity
    {
        internal uint Version, Size;
        internal delegate* unmanaged[Cdecl]<uint*, int> Read;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AiYield
    {
        internal uint Version, Size;
        internal delegate* unmanaged[Cdecl]<uint, int> Hold;
        internal delegate* unmanaged[Cdecl]<int> Release;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AiScript
    {
        internal uint Version, Size;
        private nint evaluate, getSetting, setSetting, getSettings, running, setRunning, goTo, navStop, findNearest;
        internal delegate* unmanaged[Cdecl]<uint, double> DistanceTo;
    }

    internal void Draw()
    {
        var state = Volatile.Read(ref display);
        if (state.Count is int count)
            ImGui.TextUnformatted($"{count:N0} arrows");
        ImGui.TextWrapped(state.Detail);
    }

    public override void OnRender()
    {
        var state = Volatile.Read(ref display);
        if (state.Visible)
            QuiverHud.Draw(state.Count);
    }

    public override void OnKillNotification(string? deathMessage)
        => Interlocked.Exchange(ref killAt, Environment.TickCount64);

    public override void OnCombatDamage(uint damage, uint damageType, bool crit, bool isAttacker)
    {
        if (!isAttacker)
            Interlocked.Exchange(ref hurtAt, Environment.TickCount64);
    }

    public override void OnLogout() => Reset(0);
    public override void Shutdown() => DisarmConfirmation();

    private void Reset(uint player)
    {
        DisarmConfirmation();
        character = player;
        trained = refill = holding = false;
        nextSkill = nextInventory = lastHealth = lastCell = 0;
        hurtAt = killAt = quietSince = retryAt = peaceBy = holdBy = movedAt = leaseUntil = avoidRecipeUntil = 0;
        pending = null;
        inventory = null;
        avoidRecipe = null;
        Show("Waiting for a missile character.");
    }

    private void Show(string detail)
    {
        var next = new HudState(trained, inventory?.Count, detail);
        if (next != Volatile.Read(ref display))
            Volatile.Write(ref display, next);
    }

    public override void OnTick()
    {
        long now = Environment.TickCount64;
        if (now < nextTick)
            return;
        nextTick = now + 125;
        uint player = Host.GetPlayerId();
        if (character != player)
            Reset(player);
        if (player == 0)
            return;

        var yield = (AiYield*)Host.GetPluginInterface("RynthAi", "RynthAi.Yield", 1);
        if (yield != null && (yield->Version < 1 || yield->Size < sizeof(AiYield) ||
                yield->Hold == null || yield->Release == null))
            yield = null;
        if (holding && now >= leaseUntil)
            holding = false;
        try
        {
            Tick(now, yield);
        }
        catch (Exception error)
        {
            Release(yield);
            retryAt = now + 5000;
            Show("Waiting for Rynth to respond.");
            Host.Log("Quiver Tender: " + error.Message);
        }
    }

    private void Tick(long now, AiYield* yield)
    {
        if (now >= nextSkill)
        {
            nextSkill = now + 2000;
            if (Host.TryGetObjectSkill(character, MissileWeapons, out _, out int training))
                trained = training is 2 or 3;
        }
        if (!trained)
        {
            Release(yield);
            inventory = null;
            Show("Waiting for trained Missile Weapons.");
            return;
        }

        if (Host.IsPortaling() ||
            !Host.TryGetPlayerVitals(out uint health, out _, out _, out _, out _, out _) || health == 0)
        {
            Release(yield);
            quietSince = 0;
            Show("Waiting for the character to recover.");
            return;
        }
        if (lastHealth > health)
            Interlocked.Exchange(ref hurtAt, now);
        lastHealth = health;
        if (!Host.TryGetPlayerPose(out uint cell, out float x, out float y, out float z,
                out _, out _, out _, out _))
        {
            Release(yield);
            quietSince = 0;
            Show("Waiting for world position.");
            return;
        }
        var position = new Vector3(x, y, z);
        if (cell != lastCell || Vector3.DistanceSquared(position, lastPosition) > 0.04f)
        {
            lastPosition = position;
            lastCell = cell;
            movedAt = now;
        }

        if (now >= nextInventory)
        {
            nextInventory = now + (holding || pending != null ? 200 : 450);
            inventory = ReadInventory();
        }
        var pack = inventory;
        if (pack == null)
        {
            Release(yield);
            Show("Waiting for inventory.");
            return;
        }

        int count = pack.Count;
        if (count < RefillBelow)
            refill = true;
        else if (count >= RefillTo)
            refill = false;

        var activity = (AiActivity*)Host.GetPluginInterface("RynthAi", "RynthAi.Activity", 1);
        uint flags = 0;
        if (activity == null || activity->Version < 1 || activity->Size < sizeof(AiActivity) ||
            activity->Read == null || activity->Read(&flags) != 1 || yield == null)
        {
            Release(yield);
            Show("Waiting for RynthAi with action pacing.");
            return;
        }

        var equipped = pack.Arrows.FirstOrDefault(stack => stack.Equipped);
        var spare = pack.Arrows.Where(stack => !stack.Equipped).OrderByDescending(stack => stack.Count).ToArray();
        var merge = pack.Bow ? MergeTarget(equipped, spare) : null;
        bool equip = pack.Bow && !pack.AmmoSlotFilled && spare.Length > 0;
        ArrowRecipe? recipeToCraft = refill && pack.Bow ? SelectRecipe(pack, now) : null;
        bool safe = (flags & (Combat | Crafting)) == 0 &&
            now - Volatile.Read(ref hurtAt) >= 4000 && now - movedAt >= 450;
        if (safe && (holding || pending != null || recipeToCraft != null || equip || merge != null))
            safe = ThreatClear();
        if (!safe)
        {
            quietSince = 0;
            Release(yield);
        }

        if (pending is { } active)
        {
            if (Confirmed(pack, active))
            {
                DisarmConfirmation();
                pending = null;
            }
            else if (now >= active.Expires)
            {
                pending = null;
                Release(yield);
                retryAt = now + 2500;
                if (active.Recipe is { } recipe)
                {
                    avoidRecipe = recipe;
                    avoidRecipeUntil = now + 60_000;
                }
                Show("Waiting before retrying an unconfirmed action.");
                return;
            }
            else
            {
                if (holding && now < active.WaitUntil && now < holdBy)
                    Renew(yield, now);
                else
                    Release(yield);
                Show(active.Kind == ActionKind.Craft ? "Fletching arrows." : "Tending arrow stacks.");
                return;
            }
        }

        if (!safe || now < retryAt || (flags & BusyActivities) != 0 || Host.GetBusyState() != 0)
        {
            if (safe && holding && peaceBy > now && (flags & (BusyActivities & ~(1u << 6))) == 0)
                Renew(yield, now);
            else
                Release(yield);
            quietSince = 0;
            Show(refill ? "Refill queued. Waiting for a clear opening." : "Monitoring arrow reserve.");
            return;
        }

        quietSince = quietSince == 0 ? now : quietSince;
        int mode = Host.GetCurrentCombatMode();
        long lastKill = Volatile.Read(ref killAt);
        bool afterFight = lastKill > 0 && now - lastKill < 12_000;
        if (!pack.Bow || (!holding && now - quietSince < 650) ||
            (mode != PeaceMode && !holding && !afterFight))
        {
            Show(!pack.Bow && refill ? "Refill queued. Waiting for a bow." : "Monitoring arrow reserve.");
            return;
        }

        if (recipeToCraft == null && !equip && merge is null)
        {
            Release(yield);
            Show(refill ? "Refill queued. Waiting for compatible heads, shafts, or Fletching skill." : "Reserve on track.");
            return;
        }

        // Only a queued refill can request a stance change. Routine maintenance waits for Peace.
        if (mode != PeaceMode && recipeToCraft == null)
        {
            Release(yield);
            return;
        }
        if (!holding)
        {
            if (mode != PeaceMode && (flags & MacroRunning) == 0)
                return; // Do not change stance during manually controlled fights.
            if (!Renew(yield, now))
                return;
            holdBy = now + 4500;
            peaceBy = 0;
        }
        else if (now >= holdBy || !Renew(yield, now))
        {
            Release(yield);
            retryAt = now + 650;
            return;
        }

        if (mode != PeaceMode)
        {
            if (peaceBy == 0)
            {
                peaceBy = now + 2000;
                if (!Host.ChangeCombatMode(PeaceMode))
                    Refused(yield, now);
            }
            else if (now >= peaceBy)
                Refused(yield, now);
            return;
        }

        // Check again directly before sending an action. Each server action is sent once.
        if (now - Volatile.Read(ref hurtAt) < 4000 || !ThreatClear())
        {
            Release(yield);
            quietSince = 0;
            return;
        }

        long wait = now + 2800, expires = now + 10_000;
        if (equip)
        {
            uint id = spare[0].Id;
            if (Host.WieldItem(id, AmmoSlot))
                pending = new Pending(ActionKind.Equip, id, 0, wait, expires);
            else
                Refused(yield, now);
        }
        else if (recipeToCraft is { } craft)
        {
            int before = CountRecipeArrows(pack, craft);
            confirmationArmed = Host.ArmConfirmation(RynthCoreHost.ConfirmationKind.CraftInteraction, 90, 2200) == 1;
            if (!confirmationArmed)
            {
                Refused(yield, now);
                return;
            }
            if (Host.UseObjectOn(pack.Inputs[craft.Heads], pack.Inputs[craft.Shafts]))
                pending = new Pending(ActionKind.Craft, 0, before, wait, expires, craft);
            else
                Refused(yield, now);
        }
        else if (merge is { } move)
        {
            if (Host.MergeStackInternal(move.Source.Id, move.Destination.Id))
                pending = new Pending(ActionKind.Merge, move.Destination.Id, move.Destination.Count, wait, expires);
            else
                Refused(yield, now);
        }
        nextInventory = now + 150;
    }

    private bool Renew(AiYield* yield, long now)
    {
        if (yield->Hold(1000) != 1)
        {
            Release(yield);
            return false;
        }
        holding = true;
        leaseUntil = now + 1000;
        return true;
    }

    private void Release(AiYield* yield)
    {
        DisarmConfirmation();
        if (holding && yield != null)
            yield->Release();
        holding = false;
        peaceBy = 0;
    }

    private void DisarmConfirmation()
    {
        if (!confirmationArmed)
            return;
        confirmationArmed = false;
        Host.ArmConfirmation(RynthCoreHost.ConfirmationKind.CraftInteraction, 0, 0);
    }

    private void Refused(AiYield* yield, long now)
    {
        Release(yield);
        quietSince = 0;
        retryAt = now + 3000;
        Show("Waiting to retry an item action.");
    }

    private bool ThreatClear()
    {
        var script = (AiScript*)Host.GetPluginInterface("RynthAi", "RynthAi.Script", 1);
        if (script == null || script->Version < 1 || script->Size < sizeof(AiScript) || script->DistanceTo == null ||
            !Host.HasGetLiveObjectIds || !Host.HasObjectIsAttackable)
            return false;
        uint[] objects = Host.GetLiveObjectIds();
        if (objects.Length == 0)
            return false;
        foreach (uint id in objects)
        {
            if (id == character || !Host.TryGetItemType(id, out uint type) || (type & CreatureType) == 0 ||
                !Host.ObjectIsAttackable(id) || !Host.TryGetObjectPosition(id, out _, out _, out _, out _))
                continue;
            if (Host.TryGetObjectBitfield(id, out uint bitfield) && (bitfield & 0x8) != 0)
                continue; // Another player.
            double distance = script->DistanceTo(id);
            if (!double.IsFinite(distance) || distance < 0 || distance <= SafeDistanceMetres)
                return false;
        }
        return true;
    }

    private Inventory? ReadInventory()
    {
        if (!Host.HasGetContainerContents || !Host.TryGetWieldedItems(out var equipment))
            return null;
        var locations = new Dictionary<uint, uint>();
        foreach (var item in equipment)
            locations[item.Id] = item.Location;
        bool bow = equipment.Any(item => (item.Location & WeaponSlot) != 0 && IsArrowType(item.Id));
        bool equippedAmmo = equipment.Any(item => (item.Location & AmmoSlot) != 0);

        var seen = new HashSet<uint>();
        var packs = new Queue<uint>();
        packs.Enqueue(character);
        while (packs.TryDequeue(out uint pack))
        {
            int length = Host.GetContainerContents(pack, contents);
            if (length == contents.Length)
                return null; // A truncated inventory must never trigger a refill.
            for (int i = 0; i < length; i++)
            {
                uint item = contents[i];
                if (item != 0 && seen.Add(item) && Host.TryGetItemType(item, out uint type) && (type & ContainerType) != 0)
                    packs.Enqueue(item);
            }
        }
        seen.UnionWith(locations.Keys);

        var arrows = new List<Stack>();
        var inputs = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase);
        foreach (uint id in seen)
        {
            bool isEquipped = locations.TryGetValue(id, out uint slot);
            bool isArrow = IsArrowType(id) && Host.TryGetObjectIntProperty(id, 9, out int slots) &&
                ((uint)slots & AmmoSlot) != 0;
            if (isArrow)
            {
                if (!Host.TryGetObjectIntProperty(id, 12, out int amount) || amount < 1)
                    return null;
                Host.TryGetObjectWcid(id, out uint template);
                Host.TryGetObjectIntProperty(id, 11, out int max);
                Host.TryGetObjectName(id, out string arrowName);
                arrows.Add(new Stack(id, template, arrowName, amount, max, isEquipped && (slot & AmmoSlot) != 0));
            }
            else if (!isEquipped && Host.TryGetObjectName(id, out string name) &&
                name.StartsWith("Wrapped Bundle of ", StringComparison.OrdinalIgnoreCase))
            {
                if (!inputs.TryGetValue(name, out uint previous) || id < previous)
                    inputs[name] = id;
            }
        }
        return new Inventory(bow, equippedAmmo, arrows.ToArray(), inputs);
    }

    private bool IsArrowType(uint id) => Host.TryGetObjectIntProperty(id, 50, out int ammoType) && ammoType == 1;

    private ArrowRecipe? SelectRecipe(Inventory pack, long now)
    {
        if (!Host.TryGetObjectSkill(character, Fletching, out int skill, out _))
            return null;
        return ArrowRecipe.Wrapped.Where(recipe => recipe.CanCraft(skill) &&
                (recipe != avoidRecipe || now >= avoidRecipeUntil) &&
                pack.Inputs.ContainsKey(recipe.Heads) && pack.Inputs.ContainsKey(recipe.Shafts))
            .OrderByDescending(recipe => recipe.Difficulty +
                (recipe.Output.Contains("Prismatic", StringComparison.OrdinalIgnoreCase) ? 1000 : 0))
            .FirstOrDefault();
    }

    private static (Stack Source, Stack Destination)? MergeTarget(Stack? equipped, Stack[] spare)
    {
        foreach (var source in spare.Reverse())
        {
            if (source.Template == 0)
                continue;
            if (equipped is not null && equipped.Template == source.Template && equipped.Count < equipped.Max)
                return (source, equipped);
            foreach (var destination in spare)
                if (destination.Id != source.Id && destination.Template == source.Template &&
                    destination.Count >= source.Count && destination.Count < destination.Max)
                    return (source, destination);
        }
        return null;
    }

    private static int CountRecipeArrows(Inventory pack, ArrowRecipe recipe)
        => pack.Arrows.Where(stack => stack.Name.Equals(recipe.Output, StringComparison.OrdinalIgnoreCase))
            .Sum(stack => stack.Count);

    private static bool Confirmed(Inventory pack, Pending action) => action.Kind switch
    {
        ActionKind.Craft => action.Recipe is { } recipe && CountRecipeArrows(pack, recipe) > action.Before,
        ActionKind.Equip => pack.Arrows.Any(stack => stack.Id == action.Target && stack.Equipped),
        ActionKind.Merge => pack.Arrows.Any(stack => stack.Id == action.Target && stack.Count > action.Before),
        _ => false,
    };
}

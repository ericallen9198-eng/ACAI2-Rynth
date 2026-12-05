local ai = require('rynth.ai')
local storage = require('storage').Character
local views = require('views')
local imgui = require('imgui')

local reserve, horizon, quietTime = 1000, 60, 3000
local shaftsName = 'Wrapped Bundle of Arrowshafts'
local defaultHeads = 'Wrapped Bundle of Arrowheads'
local setting = 'EnableMissileCrafting'
local weaponSlot, ammoSlot = 0x00400000, 0x00800000
local function hasSlot(mask, slot)
    return math.floor((mask or 0) / slot) % 2 == 1
end

local profileKey = 'quiver-v1'
local missileSkill = SkillId.MissileWeapons or SkillId.MissleWeapons

local session, request
local hud = views.Huds.CreateHud('Quiver Tender')
hud.Title, hud.ShowInBar = 'Quiver Tender', true
hud.RefreshRate = 4
hud.DefaultSize = {390, 300}

local meter
local arrowIcon = 0x060010E6 -- AC's standard Arrow icon.

local function ensureMeter()
    if meter then return meter end
    meter = views.Huds.CreateHud('Arrow HUD')
    meter.Title, meter.ShowInBar, meter.NoPopOut = 'Arrow HUD', true, true
    if ImGuiWindowFlags then meter.WindowSettings = ImGuiWindowFlags.NoBackground end
    meter.Chrome = 'none'
    meter.DefaultSize, meter.RefreshRate = {100, 28}, 4
    meter.OnRender.Add(function()
        if not session or not session.trained then return end
        if imgui.ImageButton('Open Quiver Tender', arrowIcon, {16, 16}) then hud.Visible = true end
        imgui.SameLine()
        local inv = session.inv
        imgui.Text(inv and inv.valid and tostring(inv.arrows) or '--')
    end)
    return meter
end

local function closeMeter()
    if meter then
        meter.Dispose()
        meter = nil
    end
end

local status = 'Waiting for character'

local function currentIdentity()
    if game.State ~= 'InGame' or not game.Character.Id or game.Character.Id <= 0
        or not game.ServerName or game.ServerName == '' then return end
    return game.ServerName .. '|' .. game.Character.Id .. '|' .. game.Character.Name
end

local function save(s)
    storage.Set(profileKey, s.profile)
    if storage.Save() ~= true then
        s.storageFailed = true
        status = 'Save failed. Restart after checking RynthLua storage.'
        return false
    end
    return true
end

-- The same stack can be visible in both inventory and equipment during a move.
local function inventory(profile, selectedId)
    local result = {arrows = 0, heads = 0, shafts = 0, valid = true, stacks = {}}
    local seen = {}
    local function add(items, equipped)
        for _, item in ipairs(items) do
            if not seen[item.Id] then
                seen[item.Id] = true
                if item.Id == selectedId then result.selected = item end
                local name = item.Name
                local key = name == profile.arrows and 'arrows'
                    or name == profile.heads and 'heads'
                    or name == shaftsName and 'shafts'
                if key then
                    local size = item.StackSize
                    if type(size) ~= 'number' or size < 1 then
                        result.valid = false
                    else
                        result[key] = result[key] + size
                        if key == 'arrows' and not equipped and hasSlot(item.ValidWieldedLocations, ammoSlot) then
                            local stack = {id = item.Id, count = size, kind = item.WeenieClassId,
                                pack = item.ContainerId, max = item:IntValue(11), ammo = item.AmmoType}
                            result.stacks[#result.stacks + 1] = stack
                            if stack.ammo == result.launcher and (not result.best or size > result.best.count) then
                                result.best = stack
                            end
                        elseif key ~= 'arrows' and not result[key .. 'Id'] then
                            result[key .. 'Id'] = item.Id
                        end
                    end
                end
            end
        end
    end
    local equipment = game.Character.Equipment
    for _, item in ipairs(equipment) do
        local slot = item.CurrentWieldedLocation
        if hasSlot(slot, ammoSlot) or item.CombatUse == 3 then result.ammoEquipped = true end
        if hasSlot(slot, weaponSlot) and item.AmmoType == 1 then result.launcher = item.AmmoType end
    end
    add(equipment, true)
    add(game.Character.Inventory, false)
    return result
end

local function takeRequest(s)
    local r = request
    request = nil
    if not r or r.session ~= s or s.storageFailed then return end
    local p = s.profile
    if r.kind == 'native' then
        s.nativeHud = not s.nativeHud
        if s.nativeHud then
            if meter then meter.Visible = false end
            s.hudSentAt = nil
        else
            ai.Command('/quiverhudcount clear')
        end
    elseif r.kind == 'settings' and ai.Available then
        ai.Command('/rc settings Combat')
    elseif r.kind == 'confirm' and not p.pending then
        p.nativeDisabledConfirmed = true
        save(s)
    elseif r.kind == 'pause' then
        p.enabled = false
        save(s)
    elseif r.kind == 'review' and not s.confirmUntil and p.pending then
        -- Explicit acknowledgment after the player checks inventory and any open prompt.
        p.pending, p.enabled = nil, false
        save(s)
    elseif not p.pending and r.kind == 'enable' then
        s.equipTried, s.lastMerge = nil, nil
        p.enabled = true
        save(s)
    elseif not p.pending and r.kind == 'heads' then
        local item = inventory(p, r.id).selected
        local name = item and item.Name or ''
        local prefix = name:match('^Wrapped Bundle of (.*)Arrowheads$')
        if not prefix then
            s.selectionError = 'Select a wrapped arrowhead bundle you carry.'
            return
        end
        p.heads, p.arrows = name, prefix .. 'Arrow'
        s.selectionError, s.sample, s.target, s.rate, s.lastShot = nil, nil, nil, 0, nil
        save(s)
    end
end

local function observe(s, inv, now)
    local inMissile = game.Character.CombatMode == CombatMode.Missile
    local previous = s.sample
    s.sample = {count = inv.arrows, time = now, missile = inMissile}
    if s.lastShot and now - s.lastShot >= horizon * 1000 then s.rate = 0 end
    if previous and previous.missile and inMissile then
        local seconds = (now - previous.time) / 1000
        local spent = previous.count - inv.arrows
        if seconds > 0 and seconds <= 4 and spent >= 0 and spent <= math.ceil(3 * seconds) then
            local weight = 1 - math.exp(-seconds / 12)
            s.rate = s.rate + weight * (spent / seconds - s.rate)
            if spent > 0 then s.lastShot = now end
        end
    end
    s.forecast = math.floor(inv.arrows - s.rate * horizon)
    if s.target and inv.arrows >= s.target then s.target = nil end
    if s.forecast < reserve then
        s.target = math.max(s.target or reserve, math.ceil(reserve + s.rate * horizon))
    end
end

local function peaceful()
    return ai.Available and game.Character.CombatMode == CombatMode.NonCombat
        and not game.Character.InPortalSpace and (game.Character.Health or 0) > 0
end

-- The move expression selects the matching stack by name within its pack.
-- Require an unambiguous destination and verify its template and capacity.
local function mergePlan(stacks)
    local perPack = {}
    for _, stack in ipairs(stacks) do
        if stack.pack then perPack[stack.pack] = (perPack[stack.pack] or 0) + 1 end
    end
    local from, into
    for _, source in ipairs(stacks) do
        if source.kind and source.kind > 0 and source.pack and source.pack > 0 then
            for _, dest in ipairs(stacks) do
                if dest ~= source and dest.kind == source.kind and dest.pack and dest.pack > 0
                    and perPack[dest.pack] == (dest.pack == source.pack and 2 or 1)
                    and dest.count >= source.count and dest.max > dest.count
                    and (source.count > 1 or dest.count > 1)
                    and (not from or source.count < from.count) then
                    from, into = source, dest
                end
            end
        end
    end
    return from, into
end

local nearbyMetres, emergencyReserve = 8 * 0.9144, 250

local function nearbyMonster()
    for _, mob in ipairs(game.World.GetLandscape(ObjectClass.Monster)) do
        local distance = mob:DistanceTo(game.Character.Weenie)
        if distance <= nearbyMetres then return true end
    end
    return false
end

local function resumeMacro(s)
    if not s.breakUntil then return end
    s.breakUntil = nil
    if currentIdentity() == s.identity and peaceful() and not ai.MacroRunning then
        ai.MacroRunning = true
        if ai.MacroRunning then status = 'Restocked. RynthAi resumed.' end
    end
end

local function update()
    local now, identity = clock(), currentIdentity()
    if not identity then
        session, request = nil, nil
        closeMeter()
        status = 'Waiting for character'
        return
    end
    if not session or session.identity ~= identity then
        closeMeter()
        session = {identity = identity, nextScan = 0, rate = 0}
        request = nil
    end
    local s = session
    -- Untrained characters do no inventory scans or crafting. Recheck for training changes.
    if now >= (s.nextSkill or 0) then
        s.nextSkill = now + 4000
        local ok, skill = pcall(game.Character.Skill, missileSkill)
        local training = ok and skill and skill.Training
        s.trained = training == 2 or training == 3
    end
    if not s.trained then
        closeMeter()
        s.quietSince, s.sample, s.target, s.inv = nil, nil, nil, nil
        s.rate, s.lastShot = 0, nil
        status = 'Idle. Missile Weapons is untrained or unavailable.'
        return
    end
    ensureMeter()
    if not s.profile then
        s.profile = storage.Get(profileKey) or {enabled = true, heads = defaultHeads, arrows = 'Arrow'}
    end
    takeRequest(s)
    if s.storageFailed then return end

    local p = s.profile
    if s.breakUntil and (now >= s.breakUntil or not p.enabled or not ai.Available
        or ai.MacroRunning or game.Character.InPortalSpace or game.Character.Health < s.breakHealth) then
        s.breakUntil, s.breakEquip = nil, nil
        p.enabled = false
        if save(s) then status = 'Restock break interrupted. Check RynthAi before continuing.' end
        return
    end
    if s.quietSince and (not peaceful() or game.Character.Busy or game.ActionQueue.Count ~= 0) then
        s.quietSince = nil
    end
    if now < (s.stackUntil or 0) then return end
    if now < s.nextScan then return end
    s.nextScan = now + 1000

    if game.Character.InPortalSpace or (game.Character.Health or 0) <= 0 then
        s.sample = nil
        status = 'Waiting for character to recover'
        return
    end
    local native = ai.Available and ai.GetSetting(setting)
    s.manualControl = ai.Available and native == nil
    local inv = inventory(p)
    s.inv = inv
    if s.nativeHud then
        local text = inv.valid and ('%.0f'):format(inv.arrows) or 'clear'
        if s.hudText ~= text or not s.hudSentAt or now - s.hudSentAt >= 4000 then
            ai.Command('/quiverhudcount ' .. text)
            s.hudText, s.hudSentAt = text, now
        end
    end
    if inv.valid then observe(s, inv, now) else s.sample = nil end

    if s.breakEquip then
        if peaceful() and not game.Character.Busy and game.ActionQueue.Count == 0 then
            if inv.ammoEquipped or not inv.best then
                s.breakEquip = nil
                resumeMacro(s)
            elseif not s.breakEquipSent then
                s.breakEquipSent = true
                ai.Evaluate(('actiontryuseitem[%.0f]'):format(inv.best.id))
            end
        end
        return
    end

    if s.confirmUntil then
        local before = p.pending
        if inv.valid and inv.arrows > before.arrows
            and inv.heads == before.heads - 1 and inv.shafts == before.shafts - 1 then
            s.confirmUntil, p.pending, s.quietSince = nil, nil, nil
            if not save(s) then return end
            status = 'Crafted ' .. (inv.arrows - before.arrows) .. ' arrows'
            if s.breakUntil and peaceful() and not game.Character.Busy and game.ActionQueue.Count == 0 then
                if inv.best and not inv.ammoEquipped then
                    s.breakEquip, s.breakEquipSent = true, true
                    ai.Evaluate(('actiontryuseitem[%.0f]'):format(inv.best.id))
                    status = 'Equipping arrows before resuming RynthAi.'
                else
                    resumeMacro(s)
                end
            elseif s.breakUntil then
                s.breakEquip = true
            end
        elseif now >= s.confirmUntil then
            s.confirmUntil, p.enabled = nil, false
            if save(s) then status = 'Check the last craft in game, then acknowledge below.' end
        else
            status = 'Waiting for inventory to confirm craft'
        end
        return
    end

    if p.pending then status = 'Check the last craft in game, then acknowledge below.'; return end
    if not p.enabled then status = 'Paused'; s.quietSince = nil; return end
    if not inv.valid then status = 'Waiting for complete stack counts'; s.quietSince = nil; return end
    if inv.ammoEquipped then s.equipTried = nil end
    local equip = inv.launcher and not inv.ammoEquipped and inv.best and not s.equipTried
    local source, dest = mergePlan(inv.stacks)
    local mergeKey = source and table.concat({source.id, source.count, dest.id, dest.count}, '/')
    local stack = mergeKey and mergeKey ~= s.lastMerge
    if not s.target and not equip and not stack then
        status = s.equipTried and not inv.ammoEquipped and 'Arrow equip unconfirmed. Check ammo slot.' or 'Reserve on track'
        s.quietSince = nil
        return
    end
    local ready = native == false or native == 0 or (s.manualControl and p.nativeDisabledConfirmed)
    if s.target and not s.breakUntil and s.killedAt and now - s.killedAt <= 2500
        and ready and inv.headsId and inv.shaftsId and ai.Available and ai.MacroRunning
        and not peaceful() and not game.Character.Busy and game.ActionQueue.Count == 0
        and (inv.arrows < emergencyReserve or not nearbyMonster()) then
        s.killedAt = nil
        ai.MacroRunning = false
        if not ai.MacroRunning then
            s.breakUntil, s.breakHealth, s.breakEquipSent = now + 18000, game.Character.Health, nil
            game.Actions.SetCombatMode(CombatMode.NonCombat,
                {TimeoutMilliseconds = 3000, MaxRetryCount = 0, Name = 'Quiver Tender peace mode'})
            status = 'RynthAi paused for one arrow batch.'
            return
        end
    end
    if not peaceful() or game.Character.Busy or game.ActionQueue.Count ~= 0 then
        s.quietSince = nil
        status = 'Restock queued. Waiting for an out-of-combat window.'
        return
    end
    s.quietSince = s.quietSince or now
    if now - s.quietSince < quietTime then
        status = 'Restock queued. Confirming the quiet window.'
        return
    end

    if native == true or native == 1 then
        s.quietSince = nil
        if not ai.SetSetting(setting, 0) then
            status = 'RynthAi missile crafting could not be disabled.'
        else
            status = 'Waiting for RynthAi missile crafting to turn off.'
        end
        return
    end
    if s.manualControl and not p.nativeDisabledConfirmed then
        status = 'Turn off RynthAi missile crafting once, then confirm below.'
        return
    end
    if not s.manualControl and native ~= false and native ~= 0 then
        status = 'Cannot verify the RynthAi missile crafting setting.'
        return
    end

    if stack and not s.breakUntil then
        s.lastMerge, s.quietSince = mergeKey, nil
        ai.Evaluate(('actiontrymove[%.0f,%.0f,0,1]'):format(source.id, dest.pack))
        s.stackUntil = now + 2000
        status = 'Stacking matching arrows'
        return
    end
    if equip and not s.breakUntil then
        -- Use the chosen arrow stack immediately while the ammo slot is empty.
        -- This meta returns no equip acknowledgment; equipment is checked on the next scan.
        s.equipTried, s.quietSince = true, nil
        ai.Evaluate(('actiontryuseitem[%.0f]'):format(inv.best.id))
        status = 'Waiting for arrows to equip'
        return
    end
    if not inv.headsId or not inv.shaftsId then
        s.quietSince = nil
        status = 'Restock queued. Missing a saved wrapped bundle.'
        return
    end
    if inv.arrows >= emergencyReserve and nearbyMonster() then
        status = 'Restock queued. Waiting for mobs to clear within 8 yards.'
        if s.breakUntil then resumeMacro(s) end
        return
    end
    p.pending = {arrows = inv.arrows, heads = inv.heads, shafts = inv.shafts}
    if not save(s) then return end
    -- Recheck live state after the durable checkpoint and before applying a bundle.
    if currentIdentity() ~= s.identity then return end
    if not peaceful() or game.Character.Busy or game.ActionQueue.Count ~= 0 then
        p.pending, s.quietSince = nil, nil
        save(s)
        return
    end
    -- The RynthAi expression dispatches synchronously from this pump callback.
    local accepted = tonumber(ai.Evaluate(('actiontryapplyitem[%.0f,%.0f]'):format(inv.headsId, inv.shaftsId)))
    if accepted == 1 then
        s.confirmUntil = now + 10000
        status = 'Crafting a batch'
    else
        p.enabled = false
        if save(s) then status = 'Craft request refused. Check the game, then acknowledge below.' end
    end
end

game.OnTick.Add(function()
    local ok, err = pcall(update)
    if not ok then
        if session then session.storageFailed = true end
        status = 'Quiver Tender stopped. See the RynthLua console.'
        print(err)
        stop()
    end
end)
game.OnStateChanged.Add(function(e)
    if e.NewState ~= 'InGame' then
        session, request = nil, nil
        closeMeter()
    end
end)
game.Character.OnCombatModeChanged.Add(function()
    if session then
        session.quietSince = nil
        if game.Character.CombatMode ~= CombatMode.Missile then session.sample = nil end
    end
end)
on('kill', function()
    if session then session.killedAt = clock() end
end)
game.World.OnChatInput.Add(function(e)
    if session and session.breakUntil and e.Text:lower():match('^/ra%s+stop%s*$') then
        request = {kind = 'pause', session = session}
    end
end)
game.RegisterCommand('/quiver', function() hud.Visible = true end)
game.RegisterCommand('/quiverhudnative', function()
    if session and session.trained then request = {kind = 'native', session = session} end
end)

hud.OnRender.Add(function()
    imgui.TextWrapped(status)
    local s = session
    if not s or not s.trained or not s.profile then return end
    local p, inv = s.profile, s.inv
    if meter and imgui.Button(meter.Visible and 'Hide arrow HUD' or 'Show arrow HUD') then
        meter.Visible = not meter.Visible
    end
    if inv and inv.valid then
        imgui.Text(('%d %s | %.1f used/min'):format(inv.arrows, p.arrows, s.rate * 60))
        imgui.Text(('In 60 seconds: %d | Minimum: %d'):format(math.max(0, s.forecast or 0), reserve))
        imgui.Text(('Bundles: %d heads / %d shafts'):format(inv.heads, inv.shafts))
    end
    imgui.TextWrapped('Heads: ' .. p.heads)
    if s.selectionError then imgui.TextWrapped(s.selectionError) end
    if p.pending then
        if s.confirmUntil then
            if p.enabled and imgui.Button('Pause') then request = {kind = 'pause', session = s} end
        elseif imgui.Button('Acknowledge last craft') then
            request = {kind = 'review', session = s}
        end
        return
    end
    if s.manualControl and not p.nativeDisabledConfirmed then
        if imgui.Button('Open RynthAi Combat settings') then request = {kind = 'settings', session = s} end
        if imgui.Button('I turned off RynthAi crafting') then request = {kind = 'confirm', session = s} end
    end
    if imgui.Button('Use selected heads') then
        local item = game.World.Selected
        request = {kind = 'heads', session = s, id = item and item.Id}
    end
    local kind = p.enabled and 'pause' or 'enable'
    if imgui.Button(p.enabled and 'Pause' or 'Enable') then request = {kind = kind, session = s} end
end)

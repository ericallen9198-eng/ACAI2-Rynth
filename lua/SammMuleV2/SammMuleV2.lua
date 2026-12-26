-- SammMuleV2: standalone support for Samm's active effigy.
-- Run alone on Samm with a caster and normal combat off. /sammmule help
local ai = require("rynth.ai")
local W,A,C = game.World, game.Actions, game.Character
local healRange,buffRange=30*0.9144,30*0.9144
local yards,debuffRange=30,30*0.9144
local name, wcid = "Samm's Mule", 1003160
local HEAL, IMP = 2072, 2074 -- Adja's Gift and Gossamer Flesh (VII)
local opts = {TimeoutMilliseconds=3500, MaxRetryCount=0}
local enabled, offense = true,true
local allTargets=false
local function modeName()
  return not offense and "Heal only" or (allTargets and "All" or "Focus")
end
local mid,hp,seen,lastPoll = 0,nil,-10000,-10000
local due, death, nextMode, oldId = nil,nil,0,nil
local attempts,detected=0,"No match"
local summonCommand="/mule" -- default active mule; optionally specify its name here
local function seconds() return math.max(0,math.ceil(((due or 0)-clock())/1000)) end
local nextHeal, nextCast, marks = 0,0,{}
local state = "starting"
local function say(t) chat("[SammMuleV2] "..t) end
local function normalCombat()
  if not ai.Available or not ai.MacroRunning then return false end
  local v=ai.GetSetting("EnableCombat")
  return v~=0 and v~=false and v~="0"
end
local function ready()
  return enabled and not normalCombat() and ai.Available and game.State=="InGame" and not C.InPortalSpace
    and C.Weenie and game.CharacterId==1342177480 and C.Weenie.Name=="Samm" and C.MaxHealth>0 and C.Health/C.MaxHealth>=0.60
end
-- Keep chat and object names out of the Lua pattern engine.
local function norm(s)
  s=(s or ""):lower()
  local out,space,i={},false,1
  while i<=#s do
    local ch=s:sub(i,i)
    if ch==" " or ch=="\t" or ch=="\n" or ch=="\r" then
      space=#out>0
    else
      if space then out[#out+1]=" " space=false end
      if s:sub(i,i+#"’"-1)=="’" then ch="'" i=i+#"’"-1 end
      out[#out+1]=ch
    end
    i=i+1
  end
  return table.concat(out)
end
local function muleName(o)
  if not o or not o.Name or norm(o.Name)~=name:lower() then return false end
  local owner=o:Value(InstanceId.PetOwner,0)
  return not owner or owner==0 or owner==game.CharacterId
end
local function healLine(line)
  local prefix="with adja's gift you restore "
  if line:sub(1,#prefix)~=prefix then return false end
  local last=line:find(" ",#prefix+1,true)
  if not last or last==#prefix+1 then return false end
  for i=#prefix+1,last-1 do
    local digit=line:sub(i,i)
    if digit<"0" or digit>"9" then return false end
  end
  local tail=line:sub(last+1)
  if tail:sub(-1)=="." then tail=tail:sub(1,-2) end
  return tail=="points of health to samm's mule" or tail=="point of health to samm's mule"
end
local function distance(o)
  local d=ai.DistanceTo(o.Id)
  if d and d>=0 then return d end
  if C.Weenie and C.Weenie.DistanceTo then
    local x=C.Weenie:DistanceTo(o)
    if x and x>=0 then return x end
  end
end
local function near(o,r)
  if not o then return false end
  local d=distance(o)
  return d and d>=0 and d<=r
end
local function support(o,limit)
  return muleName(o) and o.Id==mid and mid~=death and near(o,limit) and ai.IsPathClear(o.Id)
end
-- Session counters live in memory only. Status samples bracket active intervals.
local healAt=0.85
local stats,partial,requestUntil,nextStatus,backoff,wasActive
local function resetStats()
  local now=clock()
  stats={start=now,last=now,active=0,kills=0,levels=0,xp=0,xpKills=0,covered=0,
    sampled=0,gaps=0,heals=0,low=1,hpN=0,hpSum=0,deaths=0,summons=0,returns=0,
    fights=0,fightMs=0,switches=0,abandoned=0,retries=0,invalid=0,resists=0,
    casts={},lands={},observed=0,failed=0,uncertain=0,streak=0}
  partial,requestUntil,nextStatus,backoff=nil,nil,now,30000
end
resetStats()
local function rebase()
  stats.prev=nil
  partial,requestUntil,nextStatus=nil,nil,clock()
end
local function timeTick()
  local t=clock()
  local active=enabled and game.State=="InGame" and game.CharacterId==1342177480
    and not C.InPortalSpace and not normalCombat() and mid~=0 and mid~=death
  local dt=t-stats.last
  if active and wasActive and dt>=0 and dt<30000 then stats.active=stats.active+dt end
  if active~=wasActive or dt>=30000 or dt<0 then rebase() end
  wasActive,stats.last=active,t
  if partial and t-partial.t>8000 then partial=nil end
  if requestUntil and t>=requestUntil then
    requestUntil=nil
    nextStatus=t+backoff
    backoff=math.min(300000,backoff*2)
  end
end
local function sample(p)
  local t=clock()
  local s=stats
  local last=s.lastReport
  if last and (last.kind~=p.kind or p.level<last.level or p.kills<last.kills
    or (p.level==last.level and p.left>last.left)) then
    resetStats()
    s=stats
  end
  local prev=s.prev
  p.at=s.active
  s.first=s.first or p
  s.lastReport=p
  if prev and wasActive and enabled and mid==p.id then
    local dt=p.at-prev.at
    local k=p.kills-prev.kills
    if dt>0 and p.t-prev.t>=1000 then
      s.sampled=s.sampled+dt
      s.kills=s.kills+k
      s.levels=s.levels+p.level-prev.level
      if p.level==prev.level then
        s.xp=s.xp+prev.left-p.left
        s.xpKills=s.xpKills+k
        s.covered=s.covered+dt
      else
        -- Remaining XP alone cannot reveal the full cost of intervening levels.
        s.gaps=s.gaps+1
      end
      local dh=p.high-prev.high
      if dh>0 then
        if p.vault-prev.vault==5*dh and p.market-prev.market==dh then s.streak=s.streak+1
        else s.streak=0 end
      end
    end
  end
  s.prev=wasActive and enabled and mid==p.id and p or nil
  requestUntil,nextStatus,backoff=nil,t+300000,30000
end
local function reportLine(line)
  local now=clock()
  if game.CharacterId~=1342177480 then return end
  local x=line:gsub(",(%d)","%1")
  local kind,level,left,goal=x:match("^Your (.-) mule is level (%d+) %((%d+) XP to level (%d+)%)%.?$")
  if kind and tonumber(goal)==tonumber(level)+1 then
    partial={kind=kind,level=tonumber(level),left=tonumber(left),t=now,id=mid}
    return
  end
  if not partial or now-partial.t>8000 or mid~=partial.id then return end
  local v,m,h=x:match("^Mule bonus for your account: %+(%d+) vault entries, %+(%d+) market listings %(highest mule level (%d+)%)%.?$")
  if v then partial.vault,partial.market,partial.high=tonumber(v),tonumber(m),tonumber(h);return end
  local k,w=x:match("^Monster kills: (%d+)%. Mule duel wins: (%d+)%.?$")
  if k and partial.high then
    partial.kills,partial.duels=tonumber(k),tonumber(w)
    local p=partial
    partial=nil
    sample(p)
  end
end
local function pollStatus(now)
  if now<nextStatus or requestUntil or partial or not wasActive or not ready() or C.Busy
    or now<nextCast or not hp or hp<healAt or now-seen>=5000 then return end
  requestUntil=now+10000
  -- Direct command dispatch never inserts keystrokes into the chat box.
  pcall(command,"/mule status")
end
local function duration(ms)
  local n=math.max(0,math.floor(ms/1000))
  return string.format("%d:%02d:%02d",math.floor(n/3600),math.floor(n/60)%60,n%60)
end
local function rate(n,dt,unit)
  return dt>0 and string.format("%.1f",n*unit/dt) or "--"
end
local function progress(out)
  local s=stats
  local p=s.lastReport
  out("Active "..duration(s.active).."  Elapsed "..duration(clock()-s.start))
  if not p then out("Awaiting /mule status");return end
  out(p.kind.."  Lv "..s.first.level.." -> "..p.level.."  ("..math.floor((clock()-p.t)/1000).."s ago)")
  out("Next "..p.left.." XP | ETA "..(s.xp>0 and duration(p.left*s.covered/s.xp) or "--"))
  out("Measured XP "..s.xp.." | XP/h "..rate(s.xp,s.covered,3600000))
  out("Kills +"..s.kills.." | matched /min "..rate(s.xpKills,s.covered,60000).." | /h "..rate(s.xpKills,s.covered,3600000))
  out("XP/kill "..rate(s.xp,s.xpKills,1).." | XP coverage "..duration(s.covered))
  if s.gaps>0 then out("Excluded "..s.gaps.." level-crossing intervals from rates") end
  out("Kills total "..p.kills.." | Duels won "..p.duels.." | Record "..p.high)
  local function delta(v) return (v>=0 and "+" or "")..v end
  out("Vault +"..p.vault.." ("..delta(p.vault-s.first.vault)..")  Market +"..p.market.." ("..delta(p.market-s.first.market)..")")
  local milestone=25*(math.floor(p.high/25)+1)
  out("Next account milestone "..milestone..(s.streak>=2 and (" | est. +"..((milestone-p.high)*5).." vault / +"..(milestone-p.high).." listings") or " | forecast pending"))
end
-- Keep the existing opener and secondary debuff in both modes.
local YIELD=2282
local rotation={IMP,2318}
local function labelFor(spell)
  return spell==IMP and "Imperil" or spell==YIELD and "Magic Yield VII" or "Vulnerability"
end
local function settings(n,y,save)
  yards=math.max(1,math.min(70,math.floor(tonumber(n) or 30)))
  debuffRange=yards*0.9144
  rotation[3]=y and YIELD or nil
  if save and game.CharacterId==1342177480 then
    local ok=pcall(function()
      local store=require("storage").Character
      store.Set("supportRangeYd",tostring(yards))
      store.Set("yieldVII",y and "1" or "0")
      assert(tonumber(store.Get("supportRangeYd",""))==yards and tostring(store.Get("yieldVII",""))==(y and "1" or "0"))
    end)
    if not ok then say("Settings apply now but could not be saved.") end
  end
end
local loaded=false
local function loadSettings()
  if loaded or game.CharacterId~=1342177480 or game.State~="InGame" then return end
  loaded=pcall(function()
    local store=require("storage").Character
    settings(store.Get("supportRangeYd","30"),tostring(store.Get("yieldVII","0"))=="1",false)
  end)
end
loadSettings()
local focus,focusAt,blockedAt,hitName,hitAt
local dead,warned={},{}
local POLL=3000
local function hpAge()
  return hp and ("HP update "..math.floor((clock()-seen)/1000).."s ago") or "No HP update yet"
end
-- parallel lists, sometimes with quoted numeric fields.
local function numbers(raw)
  if type(raw)=="table" then return raw end
  if type(raw)~="string" or raw:sub(1,1)~="[" or raw:sub(-1)~="]" then return {} end
  local out,i={},2
  while i<#raw do
    local j=raw:find(",",i,true) or #raw
    local v=norm(raw:sub(i,j-1))
    if v:sub(1,1)=='"' then v=v:sub(2,-2) end
    out[#out+1]=tonumber(v) or -1
    i=j+1
  end
  return out
end
local function effects(id)
  local key="[wobjectfindbyid["..string.format("%.0f",id).."]]"
  local ok,ids=pcall(ai.Evaluate,"wobjectgetactivespellids"..key)
  if not ok then return {} end
  local good,times=pcall(ai.Evaluate,"wobjectgetactivespelldurations"..key)
  ids=numbers(ids)
  times=good and numbers(times) or {}
  local map={}
  if #ids~=#times then return map end
  for i,raw in ipairs(ids) do
    local n,left=tonumber(raw),tonumber(times[i])
    if n and left and left>0 and left<86400 then map[n]=left end
  end
  return map,true
end
local function clearFocus(reason)
  if focus and focusAt and reason=="dead" then
    stats.fights=stats.fights+1
    stats.fightMs=stats.fightMs+math.max(0,stats.active-focusAt)
  elseif focus and reason=="blocked" then stats.abandoned=stats.abandoned+1 end
  focus,focusAt,blockedAt=nil,nil,nil
end
-- client_portal.dat: 5 m + 0.25 per skill rank for all three debuffs.
-- Use the installed BloodMage skill estimate. The server remains authoritative.
local limits,refreshLimits={},0
local function reaches(o,spell)
  if clock()>=refreshLimits then
    refreshLimits=clock()+10000
    for _,school in ipairs({"LifeMagic","CreatureEnchantment"}) do
      local ok,cap=pcall(function()
        local f,s=C.Attribute("Focus").Base,C.Attribute("Self").Base
        local skill=C.Skill(school).Base
        if f<=0 or s<=0 or skill<=0 then return end
        return 5+0.25*math.max(0,skill-math.ceil((f+s)/4))
      end)
      limits[school]=ok and cap or nil
    end
  end
  local cap=limits[spell==IMP and "LifeMagic" or "CreatureEnchantment"]
  return near(o,math.min(debuffRange,cap or 30*0.9144))
end
local function enemy(o)
  if not o or dead[o.Id] or o.ObjectClassName~="Monster" or not o.Name or o.Name==""
    or o.Id==game.CharacterId or o.Id==mid or o.WeenieClassId==wcid or o.Name:lower():find("mule",1,true)
    or o.Name:find("'s Revenant ",1,true)
    or (o:Value(InstanceId.PetOwner,0) or 0)~=0
    or (o:Value(InstanceId.Owner,0) or 0)~=0 then return false end
  local bits=tonumber(o.ObjectDescriptionFlag) or 0
  if math.floor(bits/8)%2==1 or math.floor(bits/8192)%2==1 then return false end
  if math.floor(bits/16)%2~=1 and not o:BoolValue(19,false) then return false end
  local m=marks[o.Id]
  if m and m.limit then
    local d=distance(o)
    if not d or d>=m.limit then return false end
    m.limit=nil
  end
  return reaches(o,IMP) and ai.IsPathClear(o.Id)
end
local function sync(id,m,now)
  if now<(m.check or 0) then return end
  m.check=now+5000
  local map=effects(id)
  for _,spell in ipairs(rotation) do
    local left=map[spell]
    local a=m[spell]
    if left and left<=3600 and left>1 then
      if not a or not a.expires then
        m[spell]={expires=now+left*1000,observed=true}
        stats.observed=stats.observed+1
      elseif a.observed or spell~=IMP then
        -- Repeated static duration reads cannot extend a timer indefinitely.
        a.expires=math.min(a.expires,now+left*1000)
      end
    end
  end
end
local function focusRow()
  local o=focus and W.Get(focus)
  if not o then return "No focus" end
  local m=marks[focus] or {}
  local function left(id)
    local a=m[id]
    if not a or not a.expires then return "--" end
    return math.max(0,math.ceil((a.expires-clock())/1000)).."s"
  end
  return o.Name.." | Imp "..left(IMP).." | Vuln "..left(2318)..(rotation[3] and (" | Yield "..left(YIELD)) or "")
end
on("objectcreated",function(id) dead[id]=nil end)
on("objectdeleted",function(id)
  dead[id]=nil
  if marks[id] then marks[id].gone=clock() end
  if focus==id then clearFocus() end
end)
on("health",function(id,ratio,current,max)
  if id~=mid or mid==0 then
    if (id==focus or marks[id]) and (ratio==0 or (max and max>0 and current==0)) then
      marks[id]=nil
      dead[id]=clock()
      if id==focus then clearFocus("dead") end
    elseif ratio and ratio>0 then
      dead[id]=nil
    end
    return
  end
  local v=ratio
  if max and max>0 and current and current>=0 and (current>0 or ratio==0 or ratio==nil) then v=current/max end
  if v and v>=0 and v<=1 then
    hp,seen=v,clock()
    stats.low=math.min(stats.low,v)
    stats.hpSum,stats.hpN=stats.hpSum+v,stats.hpN+1
    if v==0 and not death then stats.deaths=stats.deaths+1;death=id due=seen+60000 attempts=0
    elseif v>0 and death==id then death=nil due=nil end
  end
end)
local buffs={
 {2052,"Armor"},{2184,"Regeneration"},{2244,"Invulnerability"},
 {2280,"Magic Resistance"},{2242,"Impregnability"},
 {2148,"Acid Protection"},{2150,"Blade Protection"},{2152,"Bludgeoning Protection"},
 {2154,"Cold Protection"},{2156,"Fire Protection"},{2158,"Lightning Protection"},
 {2160,"Piercing Protection"},
 {2058,"Coordination"},{2080,"Quickness"},{2060,"Endurance"},
 {2086,"Strength"},{2066,"Focus"},{2090,"Willpower"},
 {2308,"Heavy Weapons"},{2202,"Light Weapons"},{2222,"Finesse Weapons"},
 {2206,"Missile Weapons"},{2266,"Life Magic"},{2182,"Mana Renewal"},
 {2186,"Rejuvenation"},{2322,"War Magic"},{2214,"Creature Enchantment"},
 {5409,"Void Magic"},{6030,"Swift Killer"},{6013,"Heart Seeker"},{5996,"Blood Drinker"}
}
-- Server chat can confirm a spell before the client's action queue sees UseDone.
local names={
 [2052]="Executor's Boon",[2184]="Hydra's Head",[2244]="Web of Defense",
 [2280]="Web of Resistance",[2242]="Web of Deflection",[2148]="Caustic Boon",
 [2150]="Boon of the Blade Turner",[2152]="Boon of the Mace Turner",
 [2154]="Icy Boon",[2156]="Fiery Boon",[2158]="Storm's Boon",
 [2160]="Boon of the Arrow Turner",[2058]="Boon of Refinement",[2080]="Ogfoot",
 [2060]="Temeritous Touch",[2086]="Might of the 5 Mules",[2066]="Calming Gaze",
 [2090]="Bolstered Will",[2206]="Missile Weapon Mastery Other VII",
 [2308]="Heavy Weapon Mastery Other VII",[2202]="Light Weapon Mastery Other VII",
 [2315]="Light Weapon Mastery Other VII",[2222]="Finesse Weapon Mastery Other VII",
 [2266]="Harlune's Boon",[2182]="Battlemage's Boon",[2186]="Tenaciousness",
 [2322]="Hieromancer's Boon",[2214]="Adja's Boon",[5409]="Void Magic Mastery Other VII",
 [6030]="Aura of Swift Killer Other VII",[6013]="Aura of Heart Seeker Other VII",
 [5996]="Aura of Blood Drinker Other VII",[2074]="Gossamer Flesh",
 [2282]="Futility",[2318]="Gravity Well",[2228]="Broadside of a Barn",[2056]="Ataxia",[2084]="Belly of Lead"
}
-- Optional item buffs. Discover exact learned names once, after login.
local extraReady=false
local function addItemBuffs()
  if extraReady then return end
  local sb=C.SpellBook
  if not sb then return end
  local ok,ids=pcall(function() return sb.KnownSpellIds() end)
  if not ok or not ids then ok,ids=pcall(function() return sb:KnownSpellIds() end) end
  if not ok or not ids then return end
  local known={}
  for k,v in pairs(ids) do
    local id=type(v)=="number" and v or (v==true and k)
    if type(id)=="number" and id>0 then
      local good,n=pcall(function() return sb.Name(id) end)
      if good and n and n~="" then known[string.lower(n)]=id end
    end
  end
  if not next(known) then return end
  extraReady=true
  local function add(label,...)
    local choices,seenIds={},{}
    for _,n in ipairs({...}) do
      local id=known[string.lower(n)]
      if id and not seenIds[id] and C.KnowsSpell(id) then
        names[id]=n
        choices[#choices+1]=id
        seenIds[id]=true
      end
    end
    if choices[1] then
      buffs[#buffs+1]={choices[1],label,choices=choices,rank=1}
    else say("Not learned: "..label) end
  end
  add("Impenetrability","Incantation of Impenetrability","Brogard's Defiance","Impenetrability VII")
  add("Acid Bane","Incantation of Acid Bane","Olthoi's Bane","Acid Bane VII")
  add("Blade Bane","Incantation of Blade Bane","Swordsman's Bane","Blade Bane VII")
  add("Bludgeon Bane","Incantation of Bludgeon Bane","Incantation of Bludgeoning Bane","Tusker's Bane","Bludgeoning Bane VII","Bludgeon Bane VII")
  add("Flame Bane","Incantation of Flame Bane","Inferno's Bane","Flame Bane VII")
  add("Frost Bane","Incantation of Frost Bane","Gelidite's Bane","Frost Bane VII")
  add("Lightning Bane","Incantation of Lightning Bane","Astyrrian's Bane","Lightning Bane VII")
  add("Piercing Bane","Incantation of Piercing Bane","Archer's Bane","Piercing Bane VII")
  add("Defender","Aura of Defender Other VII","Defender VII")
end
local function itemFailure(b,r)
  local err=tostring(r.Error)
  local rejected=err:lower():gsub("%W","")
  local invalid=rejected:find("invalidtarget",1,true) or rejected:find("unknownspell",1,true)
  b.failures=(b.failures or 0)+1
  if not invalid and b.failures<2 then
    b.retry=clock()+15000
  elseif b.choices[b.rank+1] then
    b.rank=b.rank+1
    b[1]=b.choices[b.rank]
    b.failures,b.retry=0,clock()+1500
    say(b[2].." failed ("..err.."), trying "..names[b[1]])
  else
    b.retry=invalid and math.huge or clock()+300000
    say(b[2].." skipped: "..err)
  end
end

local fallback=60
local checkBuffs,holdBuffs=0,0
-- Only persist verified expiration times. clock() itself is local to this run.
local function buffCache(b,restore)
  if game.CharacterId~=1342177480 then return end
  local ok=pcall(function()
    local store=require("storage").Character
    local key="verifiedUntil_"..b[1]
    if not restore and not b.confirmed then store.Set(key,"0");return end
    local wall=os.time()
    if restore then
      local left=(tonumber(store.Get(key,"0")) or 0)-wall
      if left>0 and left<=7200 and not b.force and not b.refresh then
        b.confirmed,b.refresh=true,clock()+left*1000
      end
    else
      store.Set(key,tostring(wall+math.floor((b.refresh-clock())/1000)))
    end
  end)
  if not ok and not warned.cache then warned.cache=true;say("Buff cache unavailable. Timers remain in memory.") end
end
local function landed(b,confirmed)
  if not b.castAt or b.castAt~=b.sent then
    b.castAt=b.sent or clock()
    b.confirmed,b.measured,b.read,b.left,b.duration=nil,nil,nil,nil,nil
    b.refresh=b.castAt+fallback*60000
  end
  if confirmed then b.confirmed=true;buffCache(b,false) end
  b.retry,b.failures,b.unknown,b.invalid,b.unverified=nil,0,nil,nil,nil
end
local function resetBuffs(force)
  for _,b in ipairs(buffs) do
    b.refresh,b.retry,b.failures,b.sent,b.castAt,b.unverified=nil,nil,0,nil,nil,nil
    b.read,b.left,b.confirmed,b.measured,b.force,b.invalid,b.duration=nil,nil,nil,nil,force,nil,nil
    if force then buffCache(b,false) end
  end
  checkBuffs,holdBuffs=0,0
end
local function scanBuffs(now)
  if now<checkBuffs then return end
  checkBuffs=now+12000
  local map=effects(mid)
  for _,b in ipairs(buffs) do
    local remaining=map[b[1]]
    if remaining and remaining<=14400 and not b.force then
      local elapsed=b.read and (now-b.read)/1000
      if elapsed and elapsed>=8 and math.abs((b.left-remaining)-elapsed)<=3 then
        local endAt=now+remaining*1000
        local save=not b.confirmed or not b.measured or math.abs(b.measured-endAt)>5000
        b.measured,b.confirmed=endAt,true
        b.refresh=endAt
        if save then buffCache(b,false) end
        b.retry,b.failures,b.unverified=nil,0,nil
        if b.castAt and now-b.castAt<90000 then
          local minutes=math.floor((endAt-b.castAt)/60000+0.5)
          if not b.duration or b.duration~=minutes then
            b.duration=minutes
            if b[1]==2052 then say("Armor countdown suggests "..minutes.." min from cast") end
          end
        end
      elseif not b.refresh and remaining>0 and not b.read then
        -- On startup wait for the second reading before replacing a live enchantment.
        holdBuffs=math.max(holdBuffs,now+12500)
      end
      b.read,b.left=now,remaining
    else b.read,b.left=nil,nil end
  end
end
local function durationReport()
  local count=0
  local shortest,longest
  for _,b in ipairs(buffs) do
    if b.measured and b.measured>clock() then
      count=count+1
      local left=(b.measured-clock())/60000
      shortest=math.min(shortest or left,left)
      longest=math.max(longest or left,left)
    end
  end
  return (count>0 and string.format("%d verified timers, %.1f-%.1f m left",count,shortest,longest) or "No verified mule countdowns")
    .." | Armor "..(buffs[1].duration and (buffs[1].duration.."m observed") or "duration unknown")
    .." | fallback refresh "..fallback.."m"
end
local pending
local recent={}
local function matches(p,line)
  if p.spell==HEAL and healLine(line) then return true end
  local what,who=line:match("^you cast (.-) on (.+)$")
  if not what then return false end
  who=who:gsub(", refreshing .*$",""):gsub("[.!]$","")
  return who==p.target and (what==p.live or what==norm(names[p.spell])
    or (p.spell==HEAL and what=="adja's gift"))
end
local function observed(p)
  if p.spell==HEAL or not p.readable then return false end
  local left=effects(p.id)[p.spell]
  return left and (not p.before or left>p.before+1)
end
local function reconcile(line)
  local now=clock()
  for i=#recent,1,-1 do
    local p=recent[i]
    local b=p.buff
    local m=marks[p.id]
    if now>=p.untilAt or not W.Exists(p.id) or (b and (mid~=p.id or b.sent~=p.sent))
      or (p.spell==HEAL and mid~=p.id) or (not b and p.spell~=HEAL and (not m or dead[p.id])) then
      table.remove(recent,i)
    elseif (line and matches(p,line)) or (not line and observed(p)) then
      table.remove(recent,i)
      local s=p.session
      s.uncertain=math.max(0,s.uncertain-1)
      if b then landed(b,true)
      elseif p.spell==HEAL then
        s.heals=s.heals+1
        nextHeal=p.finished+2500
      else
        s.lands[p.spell]=(s.lands[p.spell] or 0)+1
        m[p.spell]={confirmed=true,expires=p.finished+(p.spell==IMP and 300000 or 240000)}
        m.avoid=nil
      end
      if line then return end
    end
  end
end
on("chat",function(text)
  if type(text)~="string" then return end
  if #text>2048 then return end
  reportLine(text)
  -- Finish confirming an in-flight spell even while paused.
  local p=pending
  local line=norm(text)
  local hit=line:match("^samm's mule hits (.-) for %d+ ")
  if enabled and hit then hitName,hitAt=hit,clock() end
  if p and p.spell~=HEAL and not p.buff and line:find("resist",1,true)
    and line:find(p.target,1,true) and (line:find("your",1,true) or line:find("you cast",1,true)) then
    p.resist=true
  end
  if p and matches(p,line) then
    p.ok=true
    if p.buff then landed(p.buff,true) end
    return
  end
  if #recent>0 then reconcile(line) end
end)
local spellOpts={TimeoutMilliseconds=15000,MaxRetryCount=0}
local function sendSpell(spell,id,b)
  local obj=W.Get(id)
  if not obj then return {skip=true} end
  local live=C.SpellBook and C.SpellBook.Name(spell)
  local p={spell=spell,id=id,target=norm(obj.Name),live=norm(live),buff=b}
  for i=#recent,1,-1 do
    if recent[i].spell==spell and recent[i].id==id then table.remove(recent,i) end
  end
  if spell~=HEAL then
    local before,valid=effects(id)
    p.before,p.readable=before[spell],valid
  end
  local current=W.Get(id)
  if not ready() or C.Busy or C.CombatModeName~="Magic" or not current or not W.Exists(id)
    or norm(current.Name)~=p.target then return {skip=true} end
  if b or spell==HEAL then
    if not support(current,b and buffRange or healRange) then return {skip=true} end
  elseif not offense or focus~=id or not enemy(current) or not reaches(current,spell) or (spell==YIELD and not rotation[3]) then
    return {skip=true}
  end
  if b then b.live,b.sent,b.force=p.live,clock(),nil end
  pending=p
  local action=A.CastSpell(spell,id,spellOpts)
  if action.IsFinished==false then
    waitfor(function() return p.ok or action.IsFinished end,15500)
    -- Release only the outstanding local wait AFTER the server confirms the spell.
    if p.ok and action.IsRunning and not action.IsFinished then action.Cancel() end
  end
  local r=await(action)
  local err=norm(tostring(r.Error)):gsub("[^a-z]","")
  if not p.ok and not r.Success and not p.resist then
    local busy=err:find("toobusy",1,true)
    local invalid=err:find("invalidtarget",1,true)
    local range=err:find("outofrange",1,true)
    if busy or invalid or range then
      pending=nil
      return {skip=true,busy=busy,invalid=invalid,range=range}
    end
  end
  local timeout=tostring(r.Error):lower():find("timedout",1,true)
  local ambiguous=timeout or tostring(r.Error)=="ServerError"
  if ambiguous and not p.ok and not p.resist then
    waitfor(function() return p.ok or p.resist end,400)
    if not p.ok and not p.resist and observed(p) then p.ok=true end
  end
  pending=nil
  local uncertain=ambiguous and not p.ok and not r.Success and not p.resist
  if uncertain then
    p.finished,p.session,p.sent=clock(),stats,b and b.sent
    p.untilAt=p.finished+(b and 15000 or 2500)
    stats.uncertain=stats.uncertain+1
    recent[#recent+1]=p
  end
  return {Success=p.ok or (r.Success and not p.resist),confirmed=p.ok,resist=p.resist,uncertain=uncertain,
    Error=p.resist and "Resisted" or r.Error,timeout=timeout}
end
local cursor=1
local function summary()
  local count,first,confirmed,skip=0,nil,0,0
  for _,b in ipairs(buffs) do
    if b.unknown or b.retry==math.huge then skip=skip+1 end
    if b.refresh and b.refresh>clock() then
      count=count+1
      if b.confirmed then confirmed=confirmed+1 end
      first=math.min(first or b.refresh,b.refresh)
    end
  end
  return "Buffs "..confirmed.." verified, "..(count-confirmed).." assumed, "..skip.." skipped / "..#buffs..(first and (" | "..math.ceil((first-clock())/60000).."m to refresh") or "")
end
local function buffTick(now)
  if not extraReady then
    local ok=pcall(addItemBuffs)
    if not ok or not extraReady then extraReady=true say('Item buffs unavailable. Check spellbook and reload.') end
  end
  for _,b in ipairs(buffs) do
    if not b.loaded then b.loaded=true;buffCache(b,true) end
  end
  scanBuffs(now)
  if now<holdBuffs then state="Checking existing buffs" return true end
  for offset=0,#buffs-1 do
    local index=(cursor-1+offset)%#buffs+1
    local b=buffs[index]
    if now>=(b.refresh or 0) and now>=(b.retry or 0) then
      if b[2]=="Light Weapons" then
        b[1]=(not C.KnowsSpell(2202) and C.KnowsSpell(2315)) and 2315 or 2202
      end
      local spell,label=b[1],b[2]
      if not C.KnowsSpell(spell) then
        if not b.unknown then say("Unlearned: "..label.." VII ("..spell..")") end
        b.unknown=true
        b.retry=now+300000
      else
        local id=mid
        if not support(W.Get(id),buffRange) then return false end
        state=label
        if not W.Selected or W.Selected.Id~=id then
          await(A.ObjectSelect(id,opts))
          waitfor(function() return not enabled or (W.Selected and W.Selected.Id==id) end,600)
        end
        if not ready() or C.Busy or C.CombatModeName~="Magic" or not support(W.Get(id),buffRange)
          or not hp or hp<healAt or clock()-seen>=6000 then return true end
        if not W.Selected or W.Selected.Id~=id then
          state="Selection failed"
          b.retry=clock()+10000
          return true
        end
        cursor=index%#buffs+1
        local r=sendSpell(spell,id,b)
        nextCast=clock()+(r.busy and 1500 or 600)
        if r.skip then b.retry=clock()+(r.busy and 1500 or 3000);return true end
        if not r.Success and not r.uncertain then
          stats.failed=stats.failed+1
          if tostring(r.Error):lower():find("invalidtarget",1,true) then stats.invalid=stats.invalid+1 end
          stats.issue=label.." ("..spell..") on mule #"..id.." "..tostring(r.Error)
        end
        if r.Success then
          landed(b,r.confirmed)
        elseif r.uncertain then
          b.unverified=(b.unverified or 0)+1
          b.retry=clock()+(b.unverified<3 and 15000 or 300000)
        elseif b.choices then
          itemFailure(b,r)
        else
          b.failures=(b.failures or 0)+1
          b.retry=clock()+(b.failures<3 and 15000 or 300000)
          if b.failures<=3 then
            say(label.." VII "..(r.timeout and "unconfirmed, retry after pass" or ("failed: "..tostring(r.Error))))
          end
        end
        return true
      end
    end
  end
  return false
end
local function details(out)
  progress(out)
  local s=stats
  out("Heals "..s.heals.." | deaths "..s.deaths.." | returns "..s.returns.." / "..s.summons.." summon requests")
  if s.hpN>0 then out(string.format("HP samples avg %.1f%%, min %.1f%%",s.hpSum*100/s.hpN,s.low*100)) end
  out("Switches "..s.switches.." | abandoned "..s.abandoned.." | avg confirmed fight "..(s.fights>0 and duration(s.fightMs/s.fights) or "--"))
  out("Confirmed / attempts   Imp "..(s.lands[IMP] or 0).."/"..(s.casts[IMP] or 0).."   Vuln "..(s.lands[2318] or 0).."/"..(s.casts[2318] or 0))
  out("Observed effects "..s.observed.." | resists "..s.resists.." | retries "..s.retries)
  if rotation[3] or s.casts[YIELD] then out("Magic Yield VII "..(s.lands[YIELD] or 0).."/"..(s.casts[YIELD] or 0)) end
  out("Cast failures "..s.failed.." | unconfirmed "..s.uncertain.." | invalid targets "..s.invalid)
  if s.issue then out(s.issue) end
end
local function control(arg)
  arg=norm(arg)
  if arg=="help" then
    say("pause | resume | heal | both | focus | all | rebuff | threshold 85 | status")
    say("duration [60 or 120] | stats | resetstats | export | last")
    say("report (preview) | report /a | report /s")
    return
  elseif arg:sub(1,6)=="report" then
    if game.CharacterId~=1342177480 then return end
    local channel=arg:match("^report (/[as])$")
    if not channel and arg~="report" then say("Use report, report /a or report /s");return end
    local p=stats.lastReport
    if not p or clock()-p.t>600000 then say("Run /mule status for a fresh reading first.");return end
    local speed=stats.covered>0 and string.format("%.0f XP/h",stats.xp*3600000/stats.covered) or "XP/h pending"
    local line="Samm's mule | Lv "..p.level.." | "..speed.." | "..p.left.." XP to Lv "..(p.level+1).." | "..stats.kills.." session kills"
    if not channel then say(line);return end
    local ok,result=pcall(command,channel.." "..line)
    if not ok or result==false then say("Could not send mule report.") end
    return
  elseif arg=="export" or arg=="last" then
    if game.CharacterId~=1342177480 then return end
    local ok,result=pcall(function()
      local store=require("storage").Character
      if arg=="last" then return store.Get("lastSummary","No saved summary") end
      local rows={summary(),durationReport()}
      details(function(row) rows[#rows+1]=row end)
      local snapshot=table.concat(rows,"\n")
      store.Set("lastSummary",snapshot)
      if store.Get("lastSummary","")~=snapshot then error("save failed") end
      return "Saved latest summary in character storage"
    end)
    if not ok then say("Storage unavailable. Use /sammmule stats.") return end
    for line in result:gmatch("[^\n]+") do say(line) end
    return
  elseif arg=="pause" or arg=="off" then
    timeTick()
    enabled=false;state="Paused";timeTick();rebase()
  elseif arg=="resume" or arg=="on" then
    if not enabled then
      timeTick()
      enabled=true;lastPoll=-10000;seen=-10000;checkBuffs=0
      timeTick()
    end
  elseif arg=="rebuff" then cursor=1;resetBuffs(true)
  elseif arg=="heal" then offense=false
  elseif arg=="all" or arg=="focus" then
    offense=true
    allTargets=arg=="all"
    blockedAt=nil
  elseif arg=="both" then offense=true
  elseif arg=="resetstats" then resetStats();focusAt=nil
  elseif arg=="stats" then details(say);return
  elseif arg=="duration" then checkBuffs=0;say(durationReport());return
  elseif arg=="duration 120" or arg=="duration 60" then
    fallback=tonumber(arg:match("(%d+)$"))
    for _,b in ipairs(buffs) do if b.castAt and not b.measured then b.refresh=b.castAt+fallback*60000 end end
    say(durationReport());return
  elseif arg:match("^threshold %d+$") then
    local n=tonumber(arg:match("(%d+)$"))
    if n<1 or n>100 then say("Use threshold 1-100");return end
    healAt=n/100
  end
  say((enabled and "On" or "Paused").." | "..modeName().." | "..hpAge().." | "..summary())
end
game.RegisterCommand("/sammmule",control)
local function poll()
  local old=W.Selected
  local previous=old and old.Id
  lastPoll=clock()
  local before=seen
  await(A.ObjectSelect(mid,opts))
  waitfor(function() return seen~=before or not enabled end,900)
  if previous and previous~=mid and W.Selected and W.Selected.Id==mid and W.Exists(previous) and ready() then
    await(A.ObjectSelect(previous,opts))
  end
end
local healedReading=-1
local function cast(id,spell)
  if not ready() or C.Busy or C.CombatModeName~="Magic" then return end
  local o=W.Get(id)
  if spell==HEAL then
    if not support(o,healRange) or not hp or hp<=0 or hp>=healAt or clock()-seen>6000 then return end
    healedReading=seen
  elseif not offense or not enemy(o) or not reaches(o,spell) or focus~=id then return
  else
    local prev=marks[id] and marks[id][spell]
    if prev and prev.retry and (not W.Selected or W.Selected.Id~=id) then
      await(A.ObjectSelect(id,opts))
      if not ready() or not offense or C.Busy or C.CombatModeName~="Magic"
        or not hp or hp<healAt or clock()-seen>=6000 or focus~=id or not enemy(W.Get(id)) then return end
    end
  end
  local target=o.Name
  local s=stats
  s.casts[spell]=(s.casts[spell] or 0)+1
  local result=sendSpell(spell,id)
  local now=clock()
  nextCast=now+(result.busy and 1500 or 600)
  if result.skip then
    if result.invalid then s.invalid=s.invalid+1 end
    if spell==HEAL then lastPoll=now-POLL;nextHeal=nextCast
    elseif result.invalid or result.range then
      local m=marks[id] or {}
      marks[id]=m
      if result.invalid then dead[id]=now else m.limit=distance(o);m.avoid=now+3000 end
      if focus==id then clearFocus() end
    elseif not enemy(W.Get(id)) and focus==id then clearFocus() end
    return
  end
  if not result.Success and not result.uncertain then
    s.failed=s.failed+1
    if result.resist or tostring(result.Error):lower():find("resist",1,true) then s.resists=s.resists+1 end
    local invalid=tostring(result.Error):lower():find("invalidtarget",1,true)
    if invalid then s.invalid=s.invalid+1 end
    s.issue=(spell==HEAL and "Heal" or labelFor(spell)).." -> "..target.." #"..id.." "..tostring(result.Error)
      .." (spell "..spell..", selected "..tostring(W.Selected and W.Selected.Id or "none")..", "..(W.Exists(id) and "present" or "gone")..")"
    if not s.lastError or now-s.lastError>=30000 then say(s.issue);s.lastError=now end
  end
  if spell==HEAL then
    if result.Success then s.heals=s.heals+1 end
    nextHeal=now+((result.Success or result.uncertain) and 2500 or 1000)
    lastPoll=result.Success and now or now-POLL
  elseif focus==id and marks[id] then
    local m=marks[id]
    if result.Success then
      if result.confirmed then s.lands[spell]=(s.lands[spell] or 0)+1 end
      m[spell]={expires=now+(spell==IMP and 300000 or 240000),confirmed=result.confirmed}
      m.check=now+2000
    else
      local failures=((m[spell] or {}).failures or 0)+1
      m[spell]={failures=failures,retry=now+(failures<2 and 2000 or 15000)}
      m.check=0
      if failures>=2 then
        local other=m[spell==IMP and 2318 or IMP]
        if other and (other.failures or 0)>=2 then
          m.avoid=now+15000;clearFocus("blocked")
        end
      end
    end
  end
end
local function chooseTarget(id)
  if stats.lastTarget and stats.lastTarget~=id then stats.switches=stats.switches+1 end
  stats.lastTarget=id
  if focus~=id then focus,focusAt=id,stats.active end
  marks[id]=marks[id] or {}
  marks[id].gone=nil
end
local function engageAll(now)
  local targets={}
  for _,o in ipairs(W.GetLandscape("Monster")) do
    local id=o.Id
    local m=marks[id]
    if (not m or now>=(m.avoid or 0)) and enemy(o) then
      m=m or {}
      marks[id]=m
      m.gone=nil
      targets[#targets+1]={id=id,d=distance(o) or math.huge,m=m}
    end
  end
  table.sort(targets,function(a,b) return a.d<b.d end)
  for _,spell in ipairs(rotation) do
    if C.KnowsSpell(spell) then
      local retry=nil
      for _,t in ipairs(targets) do
        local a=t.m[spell]
        if now>=(a and (a.expires or a.retry) or 0) and reaches(W.Get(t.id),spell) then
          sync(t.id,t.m,now)
          a=t.m[spell]
          if not a or not a.expires or now>=a.expires then
            if a and a.retry then retry=retry or t.id
            else
              chooseTarget(t.id)
              state=labelFor(spell)
              return cast(t.id,spell)
            end
          end
        end
      end
      if retry then
        chooseTarget(retry)
        stats.retries=stats.retries+1
        state=labelFor(spell).." retry"
        return cast(retry,spell)
      end
    elseif not warned[spell] then say("Skipping unlearned "..names[spell]);warned[spell]=true end
  end
  if focus and not enemy(W.Get(focus)) then clearFocus() end
  state="Supporting"
end
local function engage(now)
  if allTargets then return engageAll(now) end
  if focus and (not W.Exists(focus) or dead[focus] or not near(W.Get(focus),debuffRange)) then clearFocus() end
  if focus and not enemy(W.Get(focus)) then
    blockedAt=blockedAt or now
    if now-blockedAt<5000 then state="Checking path";return end
    clearFocus("blocked")
  end
  blockedAt=nil
  if not focus then
    local best,score=nil,math.huge
    for _,o in ipairs(W.GetLandscape("Monster")) do
      local m=marks[o.Id]
      if enemy(o) and (not m or now>=(m.avoid or 0)) then
        local d=distance(o) or math.huge
        if hitAt and now-hitAt<=3500 and norm(o.Name)==hitName then d=d-100 end
        if d<score then score,best=d,o.Id end
      end
    end
    if not best then return end
    chooseTarget(best)
  end
  local m=marks[focus]
  sync(focus,m,now)
  for _,spell in ipairs(rotation) do
    local a=m[spell]
    local deferred=a and a.retry and now<a.retry and (a.failures or 0)>=2
    if not deferred and (not a or not a.expires or now>=a.expires) and reaches(W.Get(focus),spell) then
      if C.KnowsSpell(spell) then
        if a and a.retry and now<a.retry then state="Waiting to retry";return end
        if a and a.retry then stats.retries=stats.retries+1 end
        state=labelFor(spell)
        cast(focus,spell)
        return
      elseif not warned[spell] then say("Skipping unlearned "..names[spell]);warned[spell]=true end
    end
  end
  state="Supporting"
end
local nextCleanup=0
local function tick()
  loadSettings()
  timeTick()
  if #recent>0 then reconcile() end
  if clock()>=nextCleanup then
    nextCleanup=clock()+30000
    for id,m in pairs(marks) do
      if id~=focus and ((m.gone and clock()-m.gone>=300000) or (not m.gone and not W.Exists(id))) then marks[id]=nil end
    end
    for id,t in pairs(dead) do if clock()-t>300000 then dead[id]=nil end end
  end

  if not ready() then state=normalCombat() and "Pause normal combat" or "Paused" return end
  local now=clock()
  -- A companion may be an NPC. The hostile-only scan is separate.
  local match,dist
  local function consider(o)
    if muleName(o) then
      local d=distance(o)
      if not match or (match.Id==death and o.Id~=death) or (o.Id~=death and d and (not dist or d<dist)) then match,dist=o,d end
    end
  end
  for _,o in ipairs(W.GetAll("Mule")) do consider(o) end
  if not match or match.Id==death then
    for _,o in ipairs(W.GetLandscape()) do consider(o) end
  end
  detected=match and (match.Name.." #"..tostring(match.Id).."  "..(dist and
    string.format("%.1f yd",dist/0.9144) or "? yd")) or "No match"
  local found=match and match.Id or 0
  if found~=mid then
    if found~=0 and found~=oldId then
      if oldId then stats.returns=stats.returns+1 end
      -- DreamWeave keeps the same mule's buffs across object IDs.
      -- Only discard the old object's countdown comparison samples.
      for _,b in ipairs(buffs) do b.read,b.left=nil,nil end
      checkBuffs,holdBuffs=0,0
      clearFocus(); hitAt=nil
    end
    rebase()
    mid,hp,seen,lastPoll=found,nil,-10000,-10000
    healedReading=-1
  end
  if mid~=0 and mid~=death then
    oldId,death,due,attempts=mid,nil,nil,0
  else
    -- Do not toggle a visible companion off, even when it runs ahead.
    -- Only a confirmed death gets the full minute wait.
    if not due then due=now+5000 end
    state=death and "Death cooldown" or "Waiting for mule"
    if (not match or (death and match.Id==death and hp==0)) and now>=due and not C.Busy then
      stats.summons=stats.summons+1
      attempts=attempts+1
      due=now+math.min(60000,8000*2^math.min(attempts-1,3))
      state="Request "..attempts
      local ok=pcall(command,summonCommand)
      if not ok then state="Command failed" end
    end
    if mid~=0 and now-lastPoll>=POLL and not C.Busy then poll() end
    return
  end
  if C.Busy or now<nextCast then state="Busy" return end
  if not C.KnowsSpell(HEAL) then state="Missing Heal Other VII";return end
  if C.CombatModeName~="Magic" then
    state="Switching to Magic"
    if now>=nextMode then
      nextMode=now+5000
      local r=await(A.SetCombatMode("Magic",opts))
      if not r.Success then state="Check caster" end
    end
    return
  end
  if now-lastPoll>=POLL and now-seen>=POLL then poll() return end
  if not hp or now-seen>=6000 then state=not dist and "Mule visible, distance unknown" or "Waiting for HP" return end
  if hp<=0 then return end
  if hp<healAt then
    state="healing"
    if not support(match,healRange) then state="Heal out of reach"
    elseif now>=nextHeal and seen~=healedReading then cast(mid,HEAL) end
    return
  end
  local previousRequest=requestUntil
  pollStatus(now)
  if not previousRequest and requestUntil then nextCast=now+600;return end
  if not offense then state="Heal only";return end
  if buffTick(now) then return end
  state="Watching"
  engage(now)
end
local expanded=false
local function showHud()
  local views=require("views")
  local ui=require("imgui")
  if not views.Available then return false end
  local hud=views.Huds.CreateHud("Samm's Mule v2")
  hud.Visible=true
  hud.OnPreRender.Add(function()
    ui.SetNextWindowSize(Vector2.new(450,expanded and 580 or 297),ImGuiCond.FirstUseEver)
  end)
  hud.OnRender.Add(function()
    local v=hp and clock()-seen<6000 and hp or nil
    ui.ProgressBar(v or 0,Vector2.new(-1,0),v and ("Mule HP "..math.floor(v*100).."%") or "Mule HP unknown")
    ui.Text((enabled and state or "Paused").." | heal <"..math.floor(healAt*100+0.5).."% | "..hpAge())
    ui.Text(detected..(due and (" | "..seconds().."s") or ""))
    ui.Text(summary())
    ui.Text(modeName().." | "..focusRow())
    local p=stats.lastReport
    ui.Text(p and ("Level "..p.level.." | "..p.left.." XP left | "..rate(stats.xp,stats.covered,3600000).." XP/h") or "Waiting for mule status")
    if ui.Button("-##range") then settings(yards-1,rotation[3],true) end
    ui.SameLine();ui.Text("Debuff "..yards.." yd");ui.SameLine()
    if ui.Button("+##range") then settings(yards+1,rotation[3],true) end
    ui.SameLine()
    if ui.Button(rotation[3] and "Magic Yield VII: on" or "Magic Yield VII: off") then
      settings(yards,not rotation[3],true)
    end
    if ui.Button(enabled and "Pause" or "Resume") then control(enabled and "pause" or "resume") end
    ui.SameLine()
    if ui.Button(offense and "Heal only" or "Both") then control(offense and "heal" or "both") end
    ui.SameLine()
    if ui.Button(allTargets and "Focus" or "All") then control(allTargets and "focus" or "all") end
    ui.SameLine()
    if ui.Button("Rebuff") then control("rebuff") end
    ui.SameLine()
    if ui.Button(expanded and "Hide stats" or "Stats") then expanded=not expanded end
    if expanded then
      if ui.Button("Reset stats") then control("resetstats") end
      ui.SameLine()
      if ui.Button("Save summary") then control("export") end
      details(function(row) ui.Text(row) end)
      ui.Text(durationReport())
    end
  end)
  return true
end
local ok,visible=pcall(showHud)
if not ok or not visible then say("HUD unavailable. Use /sammmule status") end
say("v2 ready. /sammmule pause | resume | stats | duration | rebuff | heal | both | focus | all")
while true do
  tick()
  sleep(500)
end

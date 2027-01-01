local ai=require("rynth.ai")
local id=game.CharacterId
if id~=1342178333 then return end
local state=ai.Evaluate("getmetastate[]")
local items={RecallGear="Mirrorglass Orb",BowGear="Blunt Bow",TravelGear="Blunt Bow",DriftUseAttempt="Blunt Bow"}
local name=items[state]
if not name then return end
local function valid() return game.CharacterId==id and ai.Evaluate("getmetastate[]")==state end
local function equipped()
 for _,o in ipairs(game.Character.Equipment()) do if o.Name==name then return true end end
 return false
end
local function protectRecall()
 if state~="RecallGear" or not valid() then return end
 local meta=ai.Evaluate("vtgetmeta[]")
 if meta~="Lugian Assault Drift" and meta~="Lugian Assault Solo" then return end
 local function scoped()
  if game.CharacterId~=id or ai.Evaluate("vtgetmeta[]")~=meta then return false end
  local s=ai.Evaluate("getmetastate[]")
  return s=="RecallGear" or s=="Cast"
 end
 if tonumber(ai.Evaluate("vtgetsetting[PeaceModeWhenIdle]"))~=1 then return end
 if not scoped() then return end
 ai.Evaluate("vtsetsetting[PeaceModeWhenIdle,false]")
 for i=1,120 do
  sleep(100)
  if not scoped() or ai.Evaluate("isportaling[]")=="1" then break end
 end
 if game.CharacterId==id and ai.Evaluate("vtgetmeta[]")==meta and tonumber(ai.Evaluate("vtgetsetting[PeaceModeWhenIdle]"))==0 then
  ai.Evaluate("vtsetsetting[PeaceModeWhenIdle,true]")
 end
end
local sent=false
for i=1,90 do
 if not valid() then return end
 if equipped() then
  local mode=name=="Blunt Bow" and "Missile" or "Magic"
  if game.Character.CombatModeName~=mode then await(game.Actions.SetCombatMode(mode,{TimeoutMilliseconds=2200})) end
  if valid() and equipped() and game.Character.CombatModeName==mode then ai.Evaluate("setpvar[DailyGear,1]");protectRecall() end
  return
 end
 if not game.Character.Busy and not sent then ai.Command("/mt equip "..name); sent=true end
 sleep(100)
end



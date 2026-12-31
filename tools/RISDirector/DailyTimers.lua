local ai=require("rynth.ai")
local id=game.CharacterId
if id~=1342178333 and id~=1342177480 then return end
local function val(x) return ai.Evaluate(x) end
local function now() return tonumber(val("getunixtime[]")) end
local state=val("getmetastate[]")
local active=state=="NXC_Timer" or state=="VRS_Timer"
local groups={
 NXC={"nexuscrawlcompleted0509","apostatebrokenmaskpickuptimer","driftnexusmaskpickup","driftnexusreward"},
 VRS={"virindirescuecompleted0612","dravannessencepickup","driftdravannessencepickup","driftdravannreward"}
}
local times={}
local receipts={}
local wanted={}
for _,keys in pairs(groups) do for _,key in ipairs(keys) do wanted[key]=true end end
for _,key in ipairs({"bloodstonefactorycompleted_0211","lugianassaultcompleted_0913","taskdideliverywait","taskdiruschkbosskilltaskwait","taskgrave1bosskillwait","taskgrave1wightmagewait","taskgrave2wallcarvingwait","gearknightinvasionhighsiphonwait_1009","gearknightinvasionphalanxkillwait_0513","gearknightpartscollectionwait_0513"}) do wanted[key]=true end
wanted.driftkeesonreward=true
wanted.driftbloodstonereward=true
wanted.driftkeesonlinkpickup=true
wanted.driftbloodstoneshardpickup=true
wanted.radiantbloodmember=true
local requested=now()
local function capture(ev)
 local s=ev.Message:lower()
 local key=s:match("^([%w_]+) %- ")
 if not key or not wanted[key] or #s>512 then return end
 local stamp=s:match("solves? %((%d+)%)")
 if key=="radiantbloodmember" and stamp and s:match("^radiantbloodmember %- [1-9]%d* solves? %(") and s:match("1%s+0%s*$") then times[key]=1;return end
 local delay=tonumber(s:match("%-1%s+(%d+)%s*$"))
 if stamp and #stamp==10 and delay and delay<=31536000 then
  if key:match("^drift.*reward$") then receipts[key]=math.max(receipts[key] or 0,tonumber(stamp)) end
  if delay==0 and (key=="driftnexusreward" or key=="driftdravannreward") then times[key]=times[key] or 0
  elseif delay>0 then times[key]=math.max(times[key] or 0,tonumber(stamp)+delay) end
 end
end
game.World.OnChatText.Add(capture)
ai.Command("/myquests")
sleep(4500)
if active and game.CharacterId==id and val("getmetastate[]")==state then
 for _,k in ipairs(groups[state:sub(1,3)]) do
  if not times[k] then ai.Command("/myquests"); sleep(4500); break end
 end
end
for prefix,keys in pairs(groups) do
 local latest,known=0,0
 for _,key in ipairs(keys) do
  if times[key] then latest=math.max(latest,times[key]); known=known+1 end
 end
 local seconds=latest-now()
 local ok=known==4 and seconds<=-5
 print(prefix.." flags="..known.." latest="..latest.." seconds="..seconds.." eligible="..tostring(ok))
 if active and state==prefix.."_Timer" and game.CharacterId==id and val("getmetastate[]")==state then
  val("setpvar["..prefix.."_ReadyAt,"..latest.."]")
  val("setpvar["..prefix.."_Gate,"..(ok and "1" or (seconds>-5 and "2" or "3")).."]")
 end
end
if game.CharacterId==id and requested then
 local rows={string.format("%.0f %.0f",id,requested)}
 local level=tonumber(val("getcharintprop[25]") or "")
 if level and level>0 then rows[#rows+1]="level "..tostring(math.floor(level)) end
 for key,at in pairs(times) do rows[#rows+1]=string.format("%s %.0f",key,at) end
 for key,stamp in pairs(receipts) do rows[#rows+1]=string.format("receipt_%s %.0f",key,stamp) end
 local ok=pcall(function()
  assert(require("filesystem").GetData().WriteText(string.format("%.0f.txt",id),table.concat(rows,"\n")))
 end)
 if not ok then print("Rook timer export unavailable") end
end
stop()

$ErrorActionPreference='Stop';Add-Type -Path 'C:\Games\RynthCore\Runtime\PluginShared\MoonSharp.Interpreter.dll';$vm=[MoonSharp.Interpreter.Script]::new();$s=[io.file]::ReadAllText((Join-Path $PSScriptRoot "SammMuleV2.lua"));$vm.LoadString($s).Type;
$t=@'
local now,calls,logs,events,actions,commands=1000,0,{}, {},{},{}
local function clock()return now end
local function chat(s)logs[#logs+1]=s end
local function command(x)commands[#commands+1]=x end
local function sleep(n)now=now+n end
local function waitfor(fn,n)if not fn()then sleep(n) end end
local function on(k,f)events[k]=f end
local function await(x)return x end
local InstanceId={PetOwner=1,Owner=2}
local function obj(i,n)
 return {Id=i,Name=n,ObjectClassName="Monster",ObjectDescriptionFlag=16,Value=function()return 0 end}
end
local mule=obj(1,"Samm's Mule")
local objs={[1]=mule,[2]=obj(2,"Golem"),[3]=obj(3,"Knight")}
local world={Get=function(id)return objs[id] end,Exists=function(id)return objs[id]~=nil end,
GetAll=function()return {mule}end,GetLandscape=function()return {objs[2],objs[3]}end}
local ch={Weenie={Name="Samm"},MaxHealth=500,Health=500,CombatModeName="Magic",KnowsSpell=function()return true end,
SpellBook={Name=function(id)return "spell"..id end,KnownSpellIds=function()return {1}end}}
local fail
local acts={ObjectSelect=function(id)world.Selected=objs[id];events.health(id,1);return {Success=true} end,
CastSpell=function(spell,id)
 actions[#actions+1]={spell,id}
 if fail then return {Error=fail,Success=false} end
 events.chat("You cast spell"..spell.." on "..objs[id].Name..".")
 return {Success=true}
end}
local game={State="InGame",CharacterId=1342177480,Character=ch,World=world,Actions=acts,RegisterCommand=function()end}
local map,ts={},{}
local mock={Available=true,DistanceTo=function(id)return id end,IsPathClear=function()return true end,
Evaluate=function(k)
 if k:find("spellids")then return map else return ts end
end}
local saved,db=nil,{}
local os={time=function()return math.floor(now/1000) end}
local function require(n)if n=="storage" then return {Character={Set=function(k,v)db[k]=v;if k=="lastSummary" then saved=v end end,Get=function(k,d)return db[k] or d end}} end;if n=="rynth.ai" then return mock else return {Available=false}end end
__SOURCE__
local function status(l,x,k,h,v,m)
 events.chat("Your Ancient Tenebrous Knight mule is level "..l.." ("..x.." XP to level "..(l+1)..").")
 events.chat("Mule bonus for your account: +"..v.." vault entries, +"..m.." market listings (highest mule level "..h..").")
 events.chat("Monster kills: "..k..". Mule duel wins: 2.")
end
tick();timeTick();events.health(1,1)
status(108,52949136,6472,108,535,107)
assert(stats.first and stats.first.left==52949136 and stats.first.duels==2 and stats.first.kind=="Ancient Tenebrous Knight","initial")
local function advance(n) for i=1,n do now=now+1000;timeTick() end end
advance(300)
status(108,"51,949,136",6482,108,535,107)
assert(stats.xp==1000000 and stats.kills==10 and stats.covered==300000,"XP")
control("report");control("report /g");control("report /a extra");assert(#commands==0)
control("report /a");control("report /s")
assert(#commands==2 and commands[1]:find("/a Samm's mule | Lv 108 | 12000000 XP/h | 51949136 XP to Lv 109 | 10 session kills",1,true)==1)
assert(commands[2]=="/s"..commands[1]:sub(3))
commands={}
assert(rate(stats.xp,stats.covered,3600000)=="12000000.0" and rate(stats.kills,stats.sampled,3600000)=="120.0","rate")
advance(300);status(109,70000000,6492,109,540,108)
assert(stats.gaps==1 and stats.xp==1000000 and stats.kills==20,"crossing")
advance(300);status(110,72000000,6510,110,545,109)
details(chat)
assert(stats.streak==2,"bonus")
control("pause");local t=stats.active
advance(120);tick();assert(stats.active==t and #actions==0 and #commands==0,"paused")
control("resume");status(110,71000000,6515,110,545,109)
assert(stats.xp==1000000,"pause gap")
events.chat("Your Ancient Tenebrous Knight mule is level 110 (4 XP to level 111).")
advance(10);events.chat("Monster kills: 9. Mule duel wins: 2.")
assert(stats.lastReport.kills==6515,"incomplete")
local b=buffs[1]
b.sent=now;landed(b,true)
assert(b.refresh==now+3600000,"default")
map={2052};ts={7200};scanBuffs(now);advance(12);ts={7188};scanBuffs(now)
assert(b.duration==120 and b.refresh==b.sent+7200000,"two-hour")
local before=b.refresh;control("pause");advance(61);control("resume")
assert(b.refresh==before,"preserve")
control("duration");control("resetstats");assert(b.refresh==before,"reset")
b.sent=now;landed(b,true);advance(12);ts={7200};scanBuffs(now);advance(12);scanBuffs(now)
assert(not b.measured and b.refresh==b.sent+3600000,"static")
map={};ts={}
for _,entry in ipairs(buffs)do entry.refresh=now+10000000 end
events.health(1,1);events.chat("Samm's Mule hits Knight for 79 damage!")
tick();assert(#actions==0 and commands[#commands]=="/mule status","separate poll from cast")
advance(1)
tick();assert(actions[1][1]==2074 and actions[1][2]==3,"priority")
advance(1);tick();assert(actions[2][1]==2318 and actions[2][2]==3,"vuln")
advance(1);tick();assert(#actions==2 and focus==3,"stick")
events.health(1,0.7);tick();assert(actions[3][1]==2072 and focus==3,"heal")
advance(1);events.health(1,1);events.health(3,0);fail="InvalidTargetObject";tick()
assert(stats.invalid==1 and not focus and dead[2],"failure diagnostic")
advance(2);events.health(1,1);fail=nil;tick()
assert(#actions==4,"invalid target retried")
events.objectcreated(2);advance(1);events.health(1,1);tick();assert(marks[2][2074].expires==now+300000,"new target")
control("heal");advance(1);tick();assert(#actions==5,"heal mode")
local function testAll()
 local expiry=b.refresh
 control("all");assert(offense and allTargets and modeName()=="All")
 marks[2]=nil;marks[3]=nil;dead[3]=nil;clearFocus()
 local function step(h)
  advance(1);events.health(1,h or 1);tick()
 end
 local start=#actions
 step();step();step(0.6);step();step();step()
 local expected={{2074,2},{2074,3},{2072,1},{2318,2},{2318,3}}
 assert(#actions==start+5,"one pass each")
 for i,row in ipairs(expected) do
  local a=actions[start+i];assert(a[1]==row[1] and a[2]==row[2],"all order "..i)
 end
 control("heal");control("both");assert(allTargets and offense)
 control("focus");step();assert(not allTargets and #actions==start+5 and b.refresh==expiry,"preserve timers")
 control("all");marks[2]=nil;marks[3]=nil;fail="InvalidTargetObject";step();fail=nil;step()
 assert(actions[#actions][2]==3 and actions[#actions][1]==IMP,"retry cannot block second enemy")
 events.health(2,0);step();assert(actions[#actions][2]==3 and actions[#actions][1]==2318,"skip dead")
 control("focus")
end
testAll()
control("both");control("rebuff");assert(not b.refresh,"force")
for i=1,12*3600 do now=now+1000;timeTick() end
assert(stats.active>43000000 and stats.active<44000000,"overnight")
details(chat)
control("export");assert(saved:find("Heals"),"export");control("last")
-- A late response, pause and changed identity must not count the gap.
control("resetstats");advance(1)
status(108,52000000,100,110,545,109)
advance(300);status(108,52000000,100,110,545,109)
assert(stats.kills==0 and stats.xp==0 and stats.covered==300000)
details(chat)
control("duration 120");b.sent=now;landed(b,true)
assert(b.refresh==now+7200000)
control("duration 60");assert(b.refresh==now+3600000)
control("pause");advance(400);local nc=#commands;tick();assert(#commands==nc)
control("resume")
events.health(1,0.70);tick();assert(#commands==nc,"poll competed with heal")
advance(3);events.health(1,1)
pollStatus(now);pollStatus(now);assert(#commands==nc+1 and commands[#commands]=="/mule status")
advance(12);pollStatus(now);assert(#commands==nc+1)
local m={}
map={2074,2318};ts={200,180}
sync(3,m,now);assert(m[2074].observed and m[2318].observed)
map,ts={},{}
control("threshold 92");assert(healAt==0.92)
control("threshold 150");assert(healAt==0.92)
control("heal");events.health(1,0);acts.ObjectSelect=function(id)world.Selected=objs[id];return {Success=true} end;local ncmd=#commands
advance(55);tick();assert(#commands==ncmd,"death delay")
advance(6);tick();assert(commands[#commands]=="/mule","summon")
mule=obj(9,"Samm's Mule");objs[9]=mule;tick()
assert(mid==9 and b.refresh and b.confirmed and stats.returns==1)
assert(not stats.prev)
acts.ObjectSelect=function(id)world.Selected=objs[id];return {Success=true} end
control("both");clearFocus();marks={};dead={}
fail="ServerError"
local function stepCast(seconds,ratio)
 advance(seconds);events.health(9,ratio or 1);engage(now)
end
stepCast(1);stepCast(2)
assert(marks[2][IMP].failures==2 and world.Selected.Id==2,"Imperil retry")
stepCast(1);assert(actions[#actions][1]==2318,"Vulnerability after Imperil rejection")
stepCast(2);assert(not focus and marks[2].avoid>now,"both rejected")
stepCast(1);assert(focus==3,"next enemy")
fail=nil;map={IMP};ts={295};stepCast(2)
assert(actions[#actions][1]==2318 and marks[3][IMP].observed,"avoid duplicate")
map={};ts={};fail="ServerError"
advance(2);events.health(9,0.5);tick()
assert(actions[#actions][1]==HEAL and nextHeal>now,"heal pending")
local healed=stats.heals
events.chat("With Adja's Gift you restore 100 points of health to Samm's Mule.")
assert(stats.heals==healed+1,"delayed heal")
fail=nil;advance(3);events.health(9,0.5);tick()
assert(actions[#actions][1]==HEAL and healedReading==seen,"heal retry")
local void
for _,entry in ipairs(buffs)do entry.refresh=now+10000000;if entry[1]==5409 then void=entry end end
void.refresh=nil;fail="ServerError";advance(3);events.health(9,1);tick()
if requestUntil and not void.retry then advance(1);tick() end
assert(void.retry and void.retry>now and not void.refresh,"Void retry")
fail=nil;advance(16);events.health(9,1);tick()
assert(void.refresh and void.refresh>now,"Void recovered")
advance(5);reconcile();resetStats();marks={[2]={}};focus=2
objs[2].Name="Altered Olthoi";fail="ServerError"
cast(2,IMP);assert(stats.uncertain==1 and stats.failed==0)
advance(1);events.chat("You cast Gossamer Flesh on Knight")
assert(stats.uncertain==1,"wrong target")
events.chat("You cast Gossamer Flesh on Altered Olthoi")
assert(stats.uncertain==0 and stats.lands[IMP]==1 and marks[2][IMP].confirmed)
cast(2,2318);map={2318};ts={239};advance(1);reconcile()
assert(stats.lands[2318]==1 and stats.failed==0 and stats.uncertain==0)
local count=#actions;engage(now);assert(#actions==count,"duplicate debuff")
map={5409};ts={30};void.refresh=nil
local r=sendSpell(5409,9,void);reconcile()
assert(r.uncertain and not void.refresh,"stale effect")
ts={7200};advance(1);reconcile()
assert(void.confirmed and void.refresh>now and stats.uncertain==0,"refreshed Void")
map={};ts={}
for _,entry in ipairs(buffs) do
 advance(1);local result=sendSpell(entry[1],9,entry)
 assert(result.uncertain)
 events.chat("You cast spell"..entry[1].." on Samm's Mule, refreshing the spell.")
 assert(entry.confirmed and stats.uncertain==0,"buff confirmation")
end
local item={9999,"Test bane",choices={9999,9998},rank=1}
sendSpell(9999,9,item);advance(2);events.chat("You cast spell9999 on Samm's Mule.")
assert(item.confirmed and item.rank==1 and stats.uncertain==0)
acts.CastSpell=function() events.chat("Altered Olthoi resists your spell!") return {Success=false,Error="ServerError"} end
cast(2,IMP);assert(stats.resists==1 and stats.failed==1 and stats.uncertain==0,"real resist")
local nact=#actions
local function regression()
 fail=nil
 local ncmd=#commands
 local expires=b.refresh
 ch.Attribute=function()return {Base=100}end
 ch.Skill=function(school)return {Base=school=="LifeMagic" and 250 or 150}end
 settings(70,true,false);refreshLimits=0
 mock.DistanceTo=function()return 40 end
 assert(reaches(objs[2],IMP) and not reaches(objs[2],YIELD) and not reaches(objs[2],2318),"school reach")
 mock.DistanceTo=function()return 56 end
 assert(not reaches(objs[2],IMP),"life range")
 mock.DistanceTo=function(id)return id end;settings(30,false,false)
 local oldDist=mock.DistanceTo
 mock.DistanceTo=function(id)if id==9 then return 50 end return id end
 control("heal");advance(7);events.health(9,.70);tick()
 assert(mid==9 and #commands==ncmd and #actions==nact and b.refresh==expires,"far mule")
 mock.DistanceTo=function(id)if id~=9 then return id end end
 advance(7);events.health(9,.70);tick();assert(mid==9 and #commands==ncmd,"unknown distance")
 mock.DistanceTo=oldDist
 local list=world.GetAll
 world.GetAll=function()return {}end
 tick();advance(4);tick();assert(mid==0 and #commands==ncmd,"grace")
 world.GetAll=list;tick();assert(mid==9 and b.refresh==expires,"return")
 settings(99,true,true);assert(yards==70 and rotation[3]==2282)
 settings(1,false,false);loaded=false;loadSettings()
 assert(yards==70 and rotation[3]==2282 and saved==db.lastSummary,"storage")
 settings(-1,false,true);assert(yards==1 and not rotation[3] and not enemy(objs[2]))
 settings(30,true,true)
 local copy={b[1]};buffCache(copy,true);assert(copy.refresh and copy.confirmed,"restore")
 local prior=stats.active
 local timed=buffs[2]
 for _,v in ipairs(buffs) do v.refresh=now+600000;v.retry=nil end
 timed.refresh=now+12000
 local nextAction=#actions
 local priorCast=acts.CastSpell
 acts.CastSpell=function(spell,id)
   assert(spell==timed[1],"duplicate rebuff")
   events.chat("You cast spell"..spell.." on Samm's Mule.")
   return {Success=false,Error="TimedOut"}
 end
 control("pause");now=now+15000;control("resume");assert(stats.active==prior and b.refresh==now+585000,"short pause")
 events.health(9,1);assert(buffTick(now) and timed.confirmed and timed.refresh>now,"expired only")
 assert(not buffTick(now) and #actions==nextAction,"no other buff")
 acts.CastSpell=priorCast
 local far=mock.IsPathClear
 mock.IsPathClear=function()return false end
 assert(not enemy(objs[2]) and not support(mule,healRange),"blocked path")
 mock.IsPathClear=far
 control("focus");dead={};marks={};clearFocus();events.health(9,1)
 local seq={}
 acts.CastSpell=function(spell,id)seq[#seq+1]=spell;return {Success=true} end
 for i=1,4 do engage(now);advance(1) end
 assert(#seq==3 and seq[1]==IMP and seq[2]==2318 and seq[3]==2282,"yield order")
 acts.CastSpell=function()return {Success=false,Error="TooBusy"}end
 marks[focus]={};cast(focus,IMP);assert(nextCast==now+1500 and not marks[focus][IMP],"busy")
 control("rebuff");assert(not b.refresh and db["verifiedUntil_"..b[1]]=="0","manual rebuff")
end
regression()
game.CharacterId=1342178333
advance(20);tick()
assert(#actions==nact and not ready(),"Toe must remain unaffected")
return true
'@
$code=$t.Replace('__SOURCE__',$s.Substring(0,$s.LastIndexOf('while true do')))
try {if(!$vm.DoString($code).Boolean){throw 'failed'}} catch { $_.Exception.InnerException.DecoratedMessage;throw }
'Offline tests passed'

-- DreamWeave hunter reference from ACAI2 MaraeLassel. No macro control.
local ui,storage,ai=require('imgui'),require('storage'),require('rynth.ai')
local hud=require('views').Huds.CreateHud('MaraeGuide')
hud.Title,hud.ShowInBar,hud.Visible,hud.RefreshRate='Marae | Hunter guide',true,true,4
if Vector2 then hud.DefaultSize=Vector2(420,440) end
local zones = {
 {level=180,name='Lowlands',keys={'0','1','2','3','4','5','6','7','8'}},
 {level=225,name='High Country',keys={'0','1','2','3','4','5','6','7','8','9'}},
 {level=275,name='Plateau',keys={'carenzi','golem','gromnie','olthoi','siraluun','ursuin','virindi','zefir'}}
}
-- BEGIN HUNTERS
local hunters = {
 [180] = {["0"]="Hea Tarekeh the Carenzi Hunter",["1"]="Hea Raukawe the Siraluun Hunter",["2"]="Hea Teruana the Gromnie Hunter",["3"]="Hea Talurea the Ursuin Hunter",["4"]="Hea Korenuad the Golem Hunter",["5"]="Hea Mereana the Olthoi Hunter",["6"]="Hea Tuhiraki the Siberite Hunter",["7"]="Hea Aroheka the Zefir Hunter",["8"]="Hea Wairena the Aun Hunter"},
 [225] = {["0"]="Hea Narekua the Ursuin Hunter",["1"]="Hea Hineroa the Golem Hunter",["2"]="Hea Orewhiti the Zefir Hunter",["3"]="Hea Pukerua the Gromnie Hunter",["4"]="Hea Kahureka the Siraluun Hunter",["5"]="Hea Marenua the Carenzi Hunter",["6"]="Hea Zanuah the Siberite Hunter",["7"]="Hea Tamaneru the Aun Hunter",["8"]="Hea Ngarekau the Mattekar Hunter",["9"]="Hea Hakerea the Olthoi Hunter"},
 [275] = {["zefir"]="Hea Rukenua the Zefir Hunter",["ursuin"]="Hea Tamarau the Ursuin Hunter",["golem"]="Hea Koruani the Golem Hunter",["gromnie"]="Hea Weneria the Gromnie Hunter",["siraluun"]="Hea Taraneki the Siraluun Hunter",["carenzi"]="Hea Kurelan the Carenzi Hunter",["virindi"]="Hea Ruatane the Virindi Hunter",["olthoi"]="Hea Varenkeh the Olthoi Hunter"},
}
local tasks={}
for _,zone in ipairs(zones) do
 for _,key in ipairs(zone.keys) do
  local npc,target=hunters[zone.level][key]:match('^(.-) the (.+) Hunter$')
  tasks[#tasks+1]={area=zone.name..' / '..zone.level,npc=npc,target=target}
 end
end
local owner,data,action,results,notice,slot
local function identity()
 if game.State=='InGame' and game.Character and game.Character.Name and game.ServerName then
  return game.ServerName..'/'..game.Character.Name
 end
end
local function queue(kind,arg)
 if data and owner==identity() then action={kind,arg} end
end
local function scan()
 results={}
 if not ai.Available then notice='Enable RynthAi to check flags.' return end
 local count=0
 for i=1,#tasks do
  local flag=data.flags[tostring(i)]
  if flag then
   local ok,v=pcall(expr,'testquestflag[`'..flag..'`]')
   if ok and (v==true or tonumber(v)==1 or tostring(v):lower()=='true') then
    results[i]='Seen'
   elseif ok and (v==false or tonumber(v)==0 or tostring(v):lower()=='false') then
    results[i]='No match'
   else results[i]='Unknown' end
   count=count+1
  end
 end
 notice=count..' linked. Refresh Oracle first, then recheck here.'
end
game.OnTick.Add(function()
 local id=identity()
 if not id or id~=owner then
  owner,data,action,results,notice=id,nil,nil,{},''
  if not id then return end
  slot='hunter_v1_'..game.ServerName:gsub('[^%w_]','_')
  data=storage.Character.Get(slot,{page=1,steps={},flags={}})
  scan()
 end
 if not ai.Available then results={} end
 if not action then return end
 local kind,arg=action[1],action[2]
 action=nil
 local k=tostring(data.page)
 if kind=='link' then
  if arg=='-' then data.flags[k]=nil
  elseif #arg<=100 and arg:match('^[%w_%.%-]+$') then
   for other,name in pairs(data.flags) do
    if other~=k and name:lower()==arg:lower() then notice='Already linked to task '..other return end
   end
   data.flags[k]=arg
  else notice='Use a single flag ID with letters, digits, dot, dash or underscore.' return end
  scan()
 elseif kind=='scan' then scan() return
 elseif kind=='step' then data.steps[k]=arg
 elseif kind=='page' then data.page=(data.page-1+arg)%#tasks+1
 elseif kind=='next' then
  for offset=1,#tasks do
   local i=(data.page-1+offset)%#tasks+1
   if results[i]~='Seen' and data.steps[tostring(i)]~=3 then data.page=i break end
  end
 end
 storage.Character.Set(slot,data)
end)
game.RegisterCommand('/mguide',function(args)
 local flag=tostring(args or ''):match('^%s*link%s+(%S+)%s*$')
 if flag then hud.Visible=true queue('link',flag)
 else hud.Visible=not hud.Visible end
end)
hud.OnRender.Add(function()
 if not data or owner~=identity() then ui.TextWrapped('Waiting for character...') return end
 local i=data.page
 local t,k=tasks[i],tostring(i)
 local seen,manual=0,0
 for j=1,#tasks do
  if results[j]=='Seen' then seen=seen+1 end
  if data.steps[tostring(j)]==3 then manual=manual+1 end
 end
 ui.TextWrapped('DreamWeave  /  '..t.area..'     '..i..' of '..#tasks)
 ui.TextDisabled(seen..' stamps seen   |   '..manual..' manual turn-ins')
 if ui.Button('< Back') then queue('page',-1) end
 ui.SameLine()
 if ui.Button('Next >') then queue('page',1) end
 ui.SameLine()
 if ui.Button('Next unfinished') then queue('next') end
 ui.Separator()
 ui.TextWrapped(t.npc..'  /  '..t.target)
 local stage=data.steps[k] or 0
 for n,line in ipairs({'Accept the task from '..t.npc..'.','Hunt '..t.target..' until the task goal is met.','Return to '..t.npc..' for credit.'}) do
  local changed=ui.Checkbox('##stage'..n,stage>=n)
  if changed then queue('step',stage>=n and n-1 or n) end
  ui.SameLine()
  ui.TextWrapped(n..'. '..line)
 end
 ui.Separator()
 ui.TextWrapped('Completion flag  /  '..(data.flags[k] or 'Unlinked'))
 ui.TextWrapped('Rynth cache  /  '..(results[i] or 'Unchecked'))
 if ui.Button('Recheck linked flags') then queue('scan') end
 ui.TextWrapped(notice)
 ui.TextWrapped('Use /ro quests to refresh. Link the exact turn-in flag with /mguide link FLAG or remove with /mguide link -')
 ui.TextWrapped('Seen can include a prior run. A missing flag is inconclusive. Checkboxes save your own progress.')
end)

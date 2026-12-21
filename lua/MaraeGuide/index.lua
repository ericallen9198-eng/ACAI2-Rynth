-- DreamWeave hunter reference from ACAI2 MaraeLassel. No macro control.
local ui,storage,ai=require('imgui'),require('storage'),require('rynth.ai')
local hud=require('views').Huds.CreateHud('MaraeGuide')
hud.Title,hud.ShowInBar,hud.Visible,hud.RefreshRate='Marae | Drift quest guide',true,true,4
if Vector2 then hud.DefaultSize=Vector2(460,560) end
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
local tasks={
 {title="Q1  There Were Nine",area="150+ - PDF 3, 5-6",lines={"Stand still for /dn. Take Drift Marae Lassel. Bind at 39.2N 75.3W.","Accept from Toneawa 39.4N 75.3W before kills. Save War-Cord and Arrowhead Billets for Q9.","Stand at Crossing 39.5N 75.3W.","West Road 39.2N 75.6W.","Northwest Road 39.7N 75.6W.","North Road 39.8N 75.1W.","Kill 12 Aun Runners or Hunters along the roads.","Return to Toneawa. Q7 advances the story."}},
 {title="Q2  The Roster of the Dead",area="Optional - PDF 6",lines={"Talk to Camauri behind the tavern bar 39.1N 75.0W. Collect as you go.","Give him Wharenga from Q5.","Give him Turaenga from Q7.","Give him Nukurenga from Q10.","Talk again for payment. Trust his dialogue over shelf decorations."}},
 {title="Q3  Emptied Twice",area="After Q1 - repeat - PDF 6",lines={"Hunt Aun for Cord (Runners or Hunters), Weapon-Fittings (warriors) or Drum-Hide (casters).","Gather 10 identical items. Free five main pack slots.","Talk to Riketura in Storehouse east hall 39.4N 75.5W for Tourmaline."}},
 {title="Q4  What the Island Will Still Give",area="After Q1 - repeat - PDF 7",lines={"Hunt Drumtaken Siraluun or Carenzi for Sinew, Carenzi or Sable Gromnie for Hide, or Sable Gromnie for Horns.","Gather 10 identical items.","Trade to Timitea in South Works tent 39.0N 75.4W for Tourmaline."}},
 {title="Q5  Nothing Comes Back Up",area="After Q1 - PDF 7-8",lines={"Accept from Nyrenauri in North House cellar 39.4N 75.2W.","Speak to Kanokeh at tower base 39.3N 75.3W before kills. Enter Sealed Stair.","Pull NW lever 50 m away. Keeper drops optional strongbox key.","Pull NE lever 50 m from stair.","Go north one level down through Sluice Gate. Drop is one-way.","Kill Siberite Accretion. Loot seam sample and Wharenga for Q2.","Take Surface portal and return to Nyrenauri."}},
 {title="Q6  It Sits Lower Than It Did",area="After Q1 - PDF 8",lines={"Speak to Mutuona on tower roof 39.3N 75.3W. Combine last disc with Q7.","Use road disc 39.6N 75.4W.","West Ridge 39.5N 75.7W.","SW Headland 38.7N 75.9W.","East Treeline 39.7N 74.7W.","North Bluff 40.0N 75.0W.","Skirt inlet west then north to Menhir Ring 46.3N 76.0W.","Return to Mutuona for credit."}},
 {title="Q7  The Near Ground",area="After Q1 - PDF 9-10",lines={"Accept Temenua's charge in plaza 39.3N 75.4W.","Enter Papileona's Shrine 38.9N 76.3W. Kill Ritual-Keeper 55 yd south for key.","Unlock west ramp door. Kill Priest of Raeta and loot key.","Open pedestal Reliquary for Turaenga (Q2). Exit east via bar-lift.","Report to Temenua before visiting the ruin.","Use Ahurenga Ruin 40.0N 76.1W.","Accept Kanokeh's charge at tower base 39.3N 75.3W before killing Drummer.","Go west around inlet then north. Kill Menhir Drummer 46.4N 75.9W.","Report to Kanokeh.","Return to Temenua to unlock Q8."}},
 {title="Q8  The Back Door",area="After Q7 - PDF 10",lines={"Ask Toneawa 39.4N 75.3W about east road. Walk east about 2 km, avoiding camps.","Use Runner's Mark at spire foot 43.1N 66.8W.","Between hills 43.0N 67.2W.","Ground-level building 43.1N 67.1W.","West rise 43.2N 67.6W.","Return to Toneawa. Greenspire portal opens at 39.2N 75.4W."}},
 {title="Q9  Ten Days of Rope",area="After Q8 - PDF 10-11",lines={"Ask Riketura for the war order. Deliver full batches in any order.","15 War-Cord Bundles from Aun or Siraluun to Riketura 39.4N 75.5W.","15 Arrowhead Billets from Aun to Timitea 39.0N 75.4W.","10 Cured Shield Hides from Carenzi or Gromnie to Nyrinua 39.1N 75.5W.","Return to Riketura."}},
 {title="Q10  He Used Her Name",area="After Q9 - PDF 11",lines={"Accept from Karenua at south gate 38.9N 75.3W.","Portal to Greenspire. Walk WNW to Nukurenga 43.7N 68.4W.","Go SE 130 yd. Kill Ruatapu for ramp key and descend.","Double-click friendly Aun Manaua amid hostile guards.","Pick up Nukurenga stone from floor for Q2.","Exit 13 m SW and report to Karenua."}},
 {title="Q11  It Does Not Stop",area="After Q10 - PDF 12",lines={"Accept from Rangaua in Great Hall 39.1N 75.2W before kills.","Portal to Greenspire. Kill 31 Aun on headland 43.0N 66.8W to 43.1N 67.1W.","Report to Rangaua."}},
 {title="Q12  The First Drum",area="After Q11 - PDF 12",lines={"Accept from Temenua 39.3N 75.4W.","Portal to Greenspire. Climb exterior ramps from 42.9N 66.9W. Clear platforms for safety.","Enter crown. Defeat both Drumspeaker forms.","Loot East Drum from wounded form.","Give drum to Kanokeh at tower base 39.3N 75.3W to open Ladder."}},
 {title="D1  First Rung",area="After Q12 - PDF 13",lines={"Ask watcher at Trial Stone 42.0N 79.1W and enter.","Hunt upper halls for 12 Granite Hea Trial Marks.","Talk to Marutea downstairs with all 12. Exit by stone."}},
 {title="D2  Sunken Assembly",area="After D1 - PDF 14",lines={"Enter gate 42.0N 82.7W. Descend to prison ring.","West side - Southbay at south end and Hollow near bunks.","East side - Farbay south, Northbay north, Warband beside Northbay.","Talk to Waiora on upper gallery with all five together."}},
 {title="D3  Anaunu",area="After D2 - PDF 14-15",lines={"Enter private descent 40.6N 86.6W. Throw hasp 14 yd SE of Rautira.","Take Hollowed Stair 20 yd east. Throw hasps 27 yd south and 40 yd east of stair top.","Lower Stair to Landing. Pass east Threestone Seal.","Take East Hold Hinge Stair. Kill Stonewarden 30 m ahead."}},
 {title="D4  The Reaching Door",area="After D3 - PDF 15",lines={"Enter 48.8N 72.5W. Both wardens in one visit.","Kill Tohu 25 yd NE. Shield lasts 20 seconds.","Grounds Stair 55 yd NE. Go 80 m south to Warren Stair.","Kill Rakau 20 yd west. Descend Warren Stair.","Go 100 m SSE down one level. Kill Hollow Queen."}},
 {title="D5  The Counting Floor",area="After D4 - PDF 15-16",lines={"Enter Redspire 43.2N 82.5W. Fight inward through four rings.","Kill Standing Count 80 yd west. Shield cycles every 40 seconds.","Kill The Unkept for credit. Exit 40 yd south."}},
 {title="D6  The Sounding Deep",area="After D5 - PDF 16-17",lines={"Bring fellowship to 48.4N 76.4W.","Ready everyone before using drum 23 yd NE.","Survive waves 1-9. Prioritize Drumhands.","Kill Raketimu the Deepspeaker in wave 10. Exit via Way Up 50 yd NE."}},
 {title="Treasure maps",area="Repeat - PDF 17-18",lines={"Use map for direction. Follow it within your level band.","Optional /rrtm outdoors within 1000 m once per map and hour. Use map three times on site.","Fight dig spawns (white dots). Save kept Siraluun plumes."}},
 {title="Tepano's crest",area="Once - PDF 18",lines={"Talk to Tepano Featherbound 43.4N 85.4W.","Collect kept Siraluun plumes from map digs - Badlands, Kithless, Littoral, Marsh, Strand, Tidal, Timber and Untamed.","Choose with /tell Tepano Featherbound, Strength or replace Strength with Coordination or Focus.","Hand over one plume with all eight in pack. He takes all eight."}},
}
local camps={[180]='Southern Hamlet 43.5N 85.4W',[225]='Northern Camp 53.5N 79.8W',[275]='Plateau 45.1N 75.1W'}
for _,zone in ipairs(zones) do
 for _,key in ipairs(zone.keys) do
  local npc,target=hunters[zone.level][key]:match('^(.-) the (.+) Hunter$')
  tasks[#tasks+1]={area=camps[zone.level]..' / '..zone.level,title=npc..' / '..target,
   lines={'Take camp portal at 39.7N 75.4W. Accept from '..npc..' before kills.',
   'Hunt the assigned '..target..' species anywhere on the island. Ask hunter for count.',
   'Return to '..npc..' for reward. Individual 20 hour timer.'}}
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
local ticks=0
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
  slot='drift_v2_'..game.ServerName:gsub('[^%w_]','_')
  data=storage.Character.Get(slot,{page=1,steps={},flags={}})
  scan()
 end
 if not ai.Available then results={} end
 ticks=ticks+1
 if ticks>=300 then
  ticks=0
  if hud.Visible and ai.Available then scan() end
 end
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
 elseif kind=='jump' then data.page=arg
 elseif kind=='story' then
  for _,i in ipairs({1,7,8,9,10,11,12,13,14,15,16,17,18}) do
   data.page=i
   if results[i]~='Seen' and data.steps[tostring(i)]~=#tasks[i].lines then break end
  end
 elseif kind=='next' then
  for offset=1,#tasks do
   local i=(data.page-1+offset)%#tasks+1
   if results[i]~='Seen' and data.steps[tostring(i)]~=#tasks[i].lines then data.page=i break end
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
  if data.steps[tostring(j)]==#tasks[j].lines then manual=manual+1 end
 end
 ui.TextWrapped('DreamWeave  /  '..t.area..'     '..i..' of '..#tasks)
 ui.TextDisabled(seen..' stamps seen   |   '..manual..' manual turn-ins')
 if ui.Button('< Back') then queue('page',-1) end
 ui.SameLine()
 if ui.Button('Next >') then queue('page',1) end
 ui.SameLine()
 if ui.Button('Next unfinished') then queue('next') end
 if ui.Button('Story') then queue('story') end
 for j,name in ipairs({'Quests','Ladder','Maps','Hunts'}) do
  ui.SameLine()
  if ui.Button(name) then queue('jump',({1,13,19,21})[j]) end
 end
 ui.Separator()
 ui.TextWrapped(t.title)
 local stage=data.steps[k] or 0
 for n,line in ipairs(t.lines) do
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

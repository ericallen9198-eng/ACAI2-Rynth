"""Execute genuine-parser output against fake game observations, never live actions."""
import sys,re
from functools import cmp_to_key
from pathlib import Path
lib=Path(__file__).resolve().parents[1]/'ACAI2.MaraeMission/test_mission.py'
ns={'__file__':str(lib),'sys':sys};exec(compile(lib.read_text().split('for zone,cell in ')[0],str(lib),'exec'),ns)
LegacyWorld,LegacySim,check,item=ns['World'],ns['Sim'],ns['check'],ns['item']
app=any(r['State']=='HUNT_START_WAIT' for r in ns['rules'])
afk_pickup=any(r['State']=='CACHE_PICKUP_EXPIRED' for r in ns['rules'])
native_recovery=any(r['State']=='CACHE_NATIVE_WAIT' for r in ns['rules'])
settled_open=any(r['State']=='CACHE_OPEN_SETTLE' for r in ns['rules'])
class Sim(LegacySim):
 def act(self,r):
  if r["Action"]==3:self.w.route=r["ActionData"];return
  return super().act(r)
 def cond(self,r):
  if r['Condition']==25:return getattr(self.w,'navValid',True)
  return super().cond(r)
 def tick(self,seconds=1):
  if getattr(self.w,'helper',True):self.w.v['mh_heartbeat']=self.w.now+seconds
  self.w.v['mh_recovery_busy']=int(self.w.busy)
  result=super().tick(seconds)
  if self.state=='CACHE_PICKUP_EXPIRED':
   self.w.v.update(mh_pickup_expired=1,tm_cache_sent=0)
   self.state='CACHE_CONFIRM';self.entered=self.w.now;self.fired.clear()
  if self.state=='CACHE_CONFIRM' and self.w.v.get('tm_cache_sent')==-1 and not getattr(self.w,'moving',False):
   obj=self.w.v['tm_cache_pending']
   assert self.w.p['mh_mm_pickup_unresolved']==1 and self.w.open==self.w.v['tm_cache_id']
   self.w.moves.append((obj,999,0,self.w.v['tm_cache_stackmode']))
   self.w.moving=True
   self.w.v['tm_cache_sent']=0 if obj in getattr(self.w,'refused_items',[]) else -1 if obj in getattr(self.w,'unconfirmed_items',[]) else self.w.dispatch
  if self.state!='CACHE_CONFIRM':self.w.moving=False
  return result
class World(LegacyWorld):
 def __init__(self,items=(),opened=1):
  super().__init__(items=items);self.open=opened;self.v.update(tm_walk_generation=0,mh_walk_token=0,tm_resume_needed=0,tm_map_gate_until=0,tm_map_id=0,tm_cache_pending=0,tm_cache_pickup_retry_at=0,mh_reward_at=-1)
  self.p={'mh_tm_dig_active':1,'maphunt_close':30,'maphunt_far':130,'meshnav':0}
 def ev(self,t,scope):
  if t[0]=='call':
   if t[1]=='maraemissionapi':return 6
   if t[1] in ('maraenavsave','maraenavrestore'):return 1
   if t[1]=='wobjectfindallbyobjectclass':return getattr(self,'monsters',[])
   if t[1]=='wobjectfindallinventorybytemplatetype':return getattr(self,'maps',[])
   if t[1]=='wobjectfindallbycontainer' and self.ev(t[2][0],scope)==999:return getattr(self,'maps',[])
   if t[1]=='wobjectgetplayer':return 999
   if t[1]=='wobjectfindallinventorybyobjectclass':return []
   if t[1]=='testvar':return self.ev(t[2][0],scope) in self.v
   if t[1] in ('stopwatchcreate','stopwatchstart'):return 'clock'
   if t[1]=='stopwatchelapsedseconds':return self.now
   if t[1]=='isfalse':return not ns['ns']['yes'](self.ev(t[2][0],scope))
   if t[1] in ('listsort','listmap'):
    values,test=t[2];sequence=self.ev(values,scope);template=self.ev(test,scope)
    if t[1]=='listmap':return [self.eval(template,{'$1':value}) for value in sequence]
    return sorted(sequence,key=cmp_to_key(lambda a,b:self.eval(template,{'$1':a,'$2':b})))
   if t[1]=='listfilter':
    values,test=t[2]
    if test[0]!='lit':
     return [v for v in self.ev(values,scope) if ns['ns']['yes'](self.ev(test,{'$1':v}))]
   if t[1]=='testpvar':return self.ev(t[2][0],scope) in self.p
   if t[1]=='maraecachepickup':
    assert self.p.get('mh_mm_pickup_unresolved')==1,'durable checkpoint must precede currency move'
    obj=self.ev(t[2][0],scope);assert self.open==self.v['tm_cache_id'] and obj in self.container(self.open)
    self.moves.append((obj,999,0,self.v.get('tm_cache_stackmode',0)));return self.dispatch
  return super().ev(t,scope)

if app:
 w=World();s=Sim(w,'Default');s.until('HUNT_START_WAIT')
 check(w.messages.count('/ra hunt start')==1 and w.p['maphunt_threshold']==3,'native hunt starts once with a default threshold of three')
 w.chat='[RynthAi] Outdoor hunt on: test';s.until('HUNT');w.chat=''
 s.until('HUNT_COUNT');w.maps=[11,12];s.tick();check(s.state=='HUNT_COUNT','below threshold stays in native Hunt')
 w.maps.append(13);s.until('HUNT_STOP_WAIT');s.tick()
 check(w.messages.count('/ra hunt stop')==1 and not w.used,'waits for stop acknowledgment before using maps')
 w.chat='[RynthAi] Outdoor hunt off (stopped).';s.until('MAP_BATCH');w.chat=''
 w.v['mh_last_heading']=91
 for clue in ('lies far off to the east.', 'is to the west. You are getting close.', 'is to the east. You are getting close.'):
  s.until('MAP_CLUE');w.chat=clue;s.until('MAP_SCAN_DELAY');w.chat=''
 s.until('MAP_CLUE');check(w.used==[11,12,13,13],'serial scan chooses close before far, with same heading winning the close tie')
 w=World();w.maps=[11,12,13];w.v['pt_skipped']=[];s=Sim(w,'MAP_RETURN')
 for clue in ('is to the west. You are getting close.', 'is to the east. You are getting close.', 'lies far off to the east.'):
  s.until('MAP_CLUE');w.chat=clue;s.until('MAP_SCAN_DELAY');w.chat=''
 s.until('MAP_CLUE');check(w.used==[11,12,13,12],'without a prior heading, the largest direction group wins a close tie')
 w=World();w.maps=[11,12];w.v['pt_skipped']=[];s=Sim(w,'MAP_BATCH')
 s.until('MAP_CLUE');w.chat='You dig at the site. (1/3)';s.until('DIG_1_WAIT')
 check(w.used==[11] and w.v['mh_scan']==0,'a dig response interrupts the batch without reading another map')
 w=World();s=Sim(w,'HUNT_START_WAIT');s.until('HOLD');check(w.options['EnableNav']==0,'unconfirmed Hunt handoff holds with navigation off')
else:
 w=World();s=Sim(w,'Default');s.until('HUNT_VERIFY')
 check(w.p['maphunt_close']==30 and w.p['maphunt_far']==130 and w.p['meshnav']==0,'new-character defaults: measured close 30 / far 130 and mesh off')
 check(w.messages.count('/ra nav load maphunt.nav')==1,'loads only the user-supplied maphunt.nav')
 w.v['mh_heartbeat']=w.now+1;s.until('HUNT');check(w.options['EnableLooting']==1 and w.options['EnableCombat']==1,'normal hunting uses native looting and combat')
 w=World();w.navValid=False;s=Sim(w,'HUNT_VERIFY');s.until('HOLD');check(w.options['EnableNav']==0,'missing/empty route never starts wandering')
 w=World();w.helper=False;s=Sim(w,'HUNT_VERIFY');s.until('HOLD');check(w.options['EnableNav']==0,'missing Lua heartbeat prevents starting a route without its movement helper')
for close in (True,False):
 for direction,heading in [('NORTH',0),('NORTHEAST',45),('EAST',90),('SOUTHEAST',135),('SOUTH',180),('SOUTHWEST',225),('WEST',270),('NORTHWEST',315)]:
  for mesh in (0,1):
   w=World();w.p['meshnav']=mesh;s=Sim(w,('CLOSE_' if close else 'FAR_')+direction);s.until('MAP_MESH_WAIT' if mesh else 'DIRECT_WAIT')
   check(w.v['tm_mesh_heading']==heading and w.v['tm_mesh_step']==(30 if close else 130),'same configured distance and bearing in both modes')
w=World();s=Sim(w,'DIRECT_WAIT');w.v.update(tm_step_origin='origin',tm_mesh_step=30);w.digDistance=29;s.tick(1);check(s.state=='DIRECT_WAIT','direct travel does not finish before measured displacement')
w.digDistance=30;s.tick();s.until('MAP_RESUME');check('/ub clearmotion' in w.messages,'direct travel clears motion at the measured distance')
if app:
 w=World();w.v.update(tm_map_id=13,pt_skipped=[],mh_last_heading=91);s=Sim(w,'MAP_SNAG')
 for heading in (150,30):
  s.until('DIRECT_WAIT');check(w.v['tm_mesh_heading']==heading,'tries opposite obstacle detours')
  w.v['tm_walk_ack']=-1;s.tick()
 s.until('MAP_FAILURE_LOG');check(w.v['pt_skipped']==[13] and w.p['mh_traverse_failures']==1,'both failed detours count and exclude only this map')
 w.v['mh_failure_pending']=0;s.until('MAP_BATCH')
 w=World();w.monsters=[20,21,22];w.v.update(tm_map_id=13);s=Sim(w,'CLUE_STEP');s.until('MAP_CLEAR')
 s.tick();check(w.options['EnableCombat']==1 and w.options['EnableNav']==0,'dense pack clears without native hunting or nav')
 w.monsters=[];s.until('MAP_USE');check(w.v['tm_map_id']==13,'local clear resumes the same map')
else:
 w=World();s=Sim(w,'MAP_MESH_RETRY');w.v.update(tm_mesh_failures=3,tm_mesh_step=130);s.until('HUNT');check(w.v['tm_map_gate_until']>w.now,'failed mesh retries resume hunting with a map backoff')
for contents in ([item(10)], [item(11,30001,2,15)], [item(10),item(11,30001,2,15)]):
 w=World(contents);s=Sim(w,'CACHE_PREP')
 for obj in [x['id'] for x in contents]:
  s.until('CACHE_CONFIRM');check(w.moves[-1][0]==obj and w.p['mh_mm_pickup_unresolved']==1,'currency pickup is serial with persistent pre-action checkpoint');w.ack(obj);s.tick()
 s.until('CACHE_FINISH');check(w.inv and w.p['mh_mm_pickup_unresolved']==0,'confirmed doubloons/optional notes finish without demanding absent currency')
if app and any('mh_rejected_currency' in str(r) for r in ns['rules']):
 w=World([item(11,20630,2,15),item(10),item(12,20630,2,15)])
 w.refused_items=[11];s=Sim(w,'CACHE_PREP');s.until('CACHE_CONFIRM',60)
 check(w.moves[0][0]==10,'doubloons take priority over the first trade note')
 w.ack(10);s.tick();s.until('CACHE_CONFIRM',60);s.tick(2);s.until('CACHE_CONFIRM',60)
 check([m[0] for m in w.moves]==[10,11,12],'definitively refused currency does not block a later item')
 w.ack(12);s.until('CACHE_FINISH',60)
if afk_pickup:
 w=World([item(10)]);s=Sim(w,'CACHE_PREP');s.until('CACHE_CONFIRM');s.tick(21);s.until('MAP_RETURN',80 if native_recovery else 60)
 check(len(w.moves)==1 and w.p['mh_mm_pickup_unresolved']==0,'unconfirmed doubloons leave cache collection without a replay or a hold')
 w=World([item(11,20630,5,15),item(12,20630,1,15)]);w.unconfirmed_items=[11]
 s=Sim(w,'CACHE_PREP');s.until('CACHE_CONFIRM');s.tick(5);s.until('CACHE_SEARCH');s.until('CACHE_CONFIRM')
 check([m[0] for m in w.moves]==[11,12],'unconfirmed trade notes expire after five seconds and the next reward can be collected')
else:
 w=World([item(10)]);s=Sim(w,'CACHE_PREP');s.until('CACHE_CONFIRM');s.tick(21);s.until('HOLD');check(len(w.moves)==1 and w.p['mh_mm_pickup_unresolved']==1,'unconfirmed item move requires review without blind resend')
 w=World([item(10)]);w.p['mh_mm_pickup_unresolved']=1;s=Sim(w,'Default');s.until('HOLD');check(not w.moves,'reconnect does not replay an unresolved move')
if native_recovery:
 w=World([item(10)],opened=0);w.caches={1:{'openable':False}}
 w.options['LootNearbyChests']=0;w.v['pt_skipped']=[99]
 s=Sim(w,'CACHE_PREP');s.tick()
 deadline=w.v['mh_cache_watch_at']
 while w.now<deadline-1:s.tick()
 check(w.options['LootNearbyChests']==0,'normal cache collection owns the first minute')
 s.until('CACHE_NATIVE_WAIT')
 check(w.now>=deadline and w.options['EnableLooting']==1 and w.options['EnableCombat']==1
       and w.options['EnableNav']==0 and w.options['LootNearbyChests']==1,'native recovery enables loot and combat with navigation parked')
 w.inv[1004101]=2;s.tick();paid=w.v['mh_reward_at']
 s.tick(4);check(w.options['LootNearbyChests']==1,'native looting can finish other currency during the five-second settle')
 s.until('MAP_BATCH')
 check(w.now>=paid+5 and w.options['LootNearbyChests']==0 and w.v['pt_skipped']==[99]
       and '/ra hunt start' not in w.messages,'successful recovery restores setting and preserves skipped maps for the rescan')
 w=World(opened=0);w.caches={};w.options['LootNearbyChests']=1
 s=Sim(w,'CACHE_PREP');s.until('CACHE_NATIVE_WAIT',70)
 began=w.now;s.tick(29)
 check(s.state=='CACHE_NATIVE_WAIT','vanished cache still gives native recovery its bounded window')
 s.until('MAP_BATCH')
 check(w.now>=began+30 and w.options['LootNearbyChests']==1 and not w.moves,'timeout restores an already-enabled preference and resumes without sending pickups')
 w=World(opened=0);w.caches={};w.options['LootNearbyChests']=0
 s=Sim(w,'CACHE_PREP');s.until('CACHE_NATIVE_WAIT',70)
 s.state='MAP_DEATH';s.tick()
 check(w.options['LootNearbyChests']==0,'death cleanup restores the nearby chest preference')
owned_cache=3 if native_recovery else 4
w=World([item(10,container=owned_cache)],opened=0)
w.caches={candidate:{'openable':candidate==owned_cache} for candidate in range(1,owned_cache+1)}
s=Sim(w,'CACHE_PREP');s.until('CACHE_CONFIRM',200)
expected=[candidate for candidate in range(1,owned_cache) for _ in range(2 if settled_open else 1)]+[owned_cache]
check(w.used==expected and w.v['tm_cache_id']==owned_cache,'tries cache candidates with a bounded open retry until the owned cache opens')
if settled_open:
 w=World([item(10)],opened=0);w.caches={1:{'distance':1,'openable':False}}
 s=Sim(w,'CACHE_PREP');s.until('CACHE_OPEN_SETTLE');w.actionBusy=1;s.tick(2)
 check(not w.used and w.options['EnableNav']==0,'cache waits at a standstill while the client is busy')
 w.actionBusy=0;s.until('CACHE_SEARCH');check(w.used==[1],'opening starts only after the settle gate')
 w.open=2;s.until('CACHE_OPEN_SETTLE');check(w.v['tm_cache_id']==0,'another container opening is not confirmation')
 w.open=0;w.caches[1]['openable']=True;s.until('CACHE_CONFIRM',24)
 check(w.used==[1,1] and w.v['tm_cache_id']==1 and 'attempt 2' in w.v['mh_cache_trace_open'] and
       'Open confirmed for cache 1' in w.v['mh_cache_trace_bound'],'one retry opens the exact selected cache and emits diagnostics')
 w=World(opened=0);w.caches={1:{'distance':1,'openable':True}}
 s=Sim(w,'CACHE_PREP');s.until('CACHE_RELEASE_EMPTY',30);s.tick()
 check('no eligible readable currency' in w.v['mh_cache_trace_failure'] and 'visible items 0' in w.v['mh_cache_trace_failure'],
       'an open cache with no readable currency is diagnosed separately')

w=World([item(10)],opened=0);w.caches={1:{'openable':True,'distance':24}};s=Sim(w,'CACHE_PREP');s.until('CACHE_APPROACH_WAIT');check(w.v['tm_walk_target']=='cache:1','a cache 24 yards away receives an approach instead of being hidden')
w.caches[1]['distance']=2.9;s.until('CACHE_CONFIRM');check(w.used==[1],'stops short and uses selected cache once inside native interaction range')
w=World();w.open=0;w.chat="You've earned 850,000,000 experience.";s=Sim(w,'ENCOUNTER');s.tick();check(s.state=='ENCOUNTER','ordinary XP and mob kills cannot trigger cache search')
w.chat='Something buried at the dig gives way, and a cache settles into the loose earth. It answers only to you.';s.tick();check(s.state=='CACHE_PREP','actual reward completion triggers cache collection')
if app and any(r['State']=='CACHE_SPAWN_WAIT' for r in ns['rules']):
 cue='Something buried at the dig gives way, and a cache settles into the loose earth. It answers only to you.'
 w=World([item(10)],opened=0);w.caches={};w.targets=1
 w.options.update(EnableCombat=1,EnableLooting=1,EnableNav=1)
 w.v.update(mh_aun_seen=1,tm_cache_anchor='anchor',tm_event_deadline=1800)
 w.inv[1004101]=2;w.chat=cue;s=Sim(w,'DIGSITE_RETURN_WAIT');s.tick()
 check(s.state=='CACHE_PREP' and w.options['EnableCombat']==0 and w.options['EnableNav']==0,'completion beats a simultaneous corpse payout and stops the nearby-mob chase')
 s.tick();w.chat='';s.tick(0.5)
 check(s.state=='CACHE_SPAWN_WAIT' and not w.used and w.options['EnableLooting']==0,'holds through the observed half-second cache spawn delay')
 w.caches[1]={'openable':True};s.until('CACHE_CONFIRM',60)
 check(w.used==[1] and '/ra hunt start' not in w.messages,'late cache gets opened by ID before native Hunt can restart')
 w=World(opened=0);w.caches={};w.v.update(mh_aun_seen=1,tm_cache_anchor='anchor',tm_event_deadline=1800)
 w.inv[1004101]=2;s=Sim(w,'ENCOUNTER');s.tick();paid=w.v['mh_reward_at']
 while w.now<paid+4:s.tick()
 check(s.state!='MAP_RETURN' and '/ra hunt start' not in w.messages,'corpse payout cannot hand off before five seconds')
 s.until('CACHE_FINISH',30)
 check(w.now>=paid+5,'corpse payout uses a five-second reward hold')
 check(w.p['mh_tm_stat_success_encounter']==1,'confirmed corpse-only reward still finishes after a bounded cache check')
if app and any('mh_reward_clock' in str(r) for r in ns['rules']):
 w=World([item(10)]);s=Sim(w,'CACHE_PREP');s.until('CACHE_CONFIRM')
 w.ack(10);s.tick();paid=w.v['mh_reward_at']
 while w.now<paid+4:s.tick()
 check(s.state!='MAP_RETURN','cache doubloons cannot hand off before five seconds')
 s.until('MAP_RETURN',20);check(w.now>=paid+5,'cache handoff settles five seconds after doubloons')
w=World();w.v.update(tm_cache_anchor='anchor',tm_event_deadline=1800,tm_aun_loot_active=0);w.digDistance=55;w.targets=3;s=Sim(w,'ENCOUNTER');s.until('DIGSITE_RETURN_WAIT');check(w.options['EnableCombat']==0 and w.v['tm_walk_target']=='anchor','55-yard boundary yields combat and returns to the actual digsite')
if app and any(r['State']=='SIDE_CACHE_START' for r in ns['rules']):
 cue='Something buried at the dig gives way, and a cache settles into the loose earth. It answers only to you.'
 w=World([item(10,container=2)],opened=0);w.maps=[50];w.v['tm_map_id']=50;w.p['mh_tm_dig_active']=0
 w.caches={1:{'distance':0.5,'openable':True}}
 s=Sim(w,'MAP_USE');s.tick()
 check(w.p['mh_cache_before_dig']==[1],'the use that can start a dig snapshots older cache IDs')
 w.caches[2]={'distance':1,'openable':True};w.p['mh_tm_dig_active']=1
 w.v.update(tm_cache_anchor='anchor',tm_event_deadline=1800);w.digDistance=20
 w.chat=cue;s=Sim(w,'ENCOUNTER');s.tick();w.chat='';s.until('CACHE_CONFIRM',60)
 check(w.used==[50,2] and w.v['mh_walk_token']==0,'the actual dig cache at the player wins over an earlier cache and an anchor return')
 w.ack(10);s.until('MAP_RETURN',30)
 check(w.used==[50,2],'only the current event cache counts toward completing the map')
 w=World([item(10,container=3)],opened=0);w.caches={1:{'distance':2,'openable':True},2:{'distance':24,'openable':True},3:{'distance':1,'openable':True}}
 w.v['tm_map_id']=50;w.p.update(mh_tm_dig_active=0,mh_cache_before_dig=[1]);w.chat=cue
 s=Sim(w,'DIRECT_WAIT');s.tick();w.chat='';s.until('CACHE_CONFIRM',60)
 check(w.used==[3] and w.v['mh_walk_token']==0,'side reward uses only a fresh cache already in reach')
 w.ack(10);s.until('MAP_RESUME',30)
 check(w.v['tm_map_id']==50 and w.v['mh_side_cache']==0,'side pickup resumes the same map without completing it')
 for despawn in (False,True):
  w=World(opened=0);w.caches={1:{'distance':1,'openable':False}}
  w.v['tm_map_id']=50;w.p['mh_tm_dig_active']=0;w.chat=cue
  s=Sim(w,'DIRECT_WAIT');s.tick();w.chat=''
  while not w.used:s.tick()
  if despawn:w.caches.clear()
  s.until('MAP_RESUME',20)
  check(w.used and len(w.used)<=2 and set(w.used)=={1} and w.v['tm_map_id']==50 and not w.moves,'a locked or vanished side cache returns to the same map')
 w=World([item(10)],opened=0);w.caches={1:{'distance':1,'openable':True}}
 w.v['tm_map_id']=50;w.p['mh_tm_dig_active']=0;w.chat=cue
 s=Sim(w,'DIRECT_WAIT');s.tick();w.chat='';s.until('CACHE_CONFIRM',60)
 w.caches.clear();w.open=0;s.tick(21)
 if afk_pickup:
  s.until('MAP_RESUME',10)
  check(len(w.moves)==1 and w.p['mh_mm_pickup_unresolved']==0,'despawn after currency dispatch logs and returns to the same map')
 else:
  s.until('HOLD',10)
  check(len(w.moves)==1 and w.p['mh_mm_pickup_unresolved']==1,'despawn after currency dispatch retains inventory review')
if app and any('maphunt_combat_loot' in str(r) for r in ns['rules']):
 for enabled in (0,1):
  w=World();w.p['maphunt_combat_loot']=enabled;w.options['LootNearbyChests']=1
  w.monsters=[21];w.v['mh_clear_deadline']=15;s=Sim(w,'MAP_CLEAR');s.tick()
  check(w.options['EnableLooting']==enabled and w.options['LootNearbyChests']==(1-enabled),
        'local combat looting is opt-in and reserves nearby chests while active')
  w.monsters=[];s.until('MAP_USE')
  check(w.options['EnableLooting']==0,'clue travel resumes with looting off')
  w=World();w.p['maphunt_combat_loot']=enabled;w.digDistance=55
  s=Sim(w,'ENCOUNTER_INIT');s.until('ENCOUNTER')
  check(w.options['EnableLooting']==enabled,'dig combat enables ordinary loot only with the toggle')
  s.until('DIGSITE_RETURN_WAIT')
  check(w.options['EnableLooting']==0,'return to the digsite yields looting as well as combat')
 w=World();w.options['LootNearbyChests']=0
 w.p.update(mh_nearby_chests_held=1,mh_old_nearby_chests=1)
 s=Sim(w,'HUNT_START');s.until('HUNT_START_WAIT')
 check(w.options['LootNearbyChests']==1 and w.p['mh_nearby_chests_held']==0,'Hunt restores the previous native nearby-chest setting')
w=World();w.busy=True;s=Sim(w,'MAP_DEATH');s.tick();s.tick(60);check(s.state=='DEATH_WAIT' and '/ls' not in w.messages,'native corpse recovery keeps movement ownership and never issues a hardcoded recall')
w.busy=False
if app:
 s.until('HUNT_START_WAIT');check('/ra hunt start' in w.messages,'respawn/recovery restarts native Hunt from here')
else:
 s.until('HUNT_VERIFY');check('/ra nav load maphunt.nav' in w.messages,'respawn/recovery returns to the supplied hunt route')
print('MapHunt fake-world scenarios passed.')

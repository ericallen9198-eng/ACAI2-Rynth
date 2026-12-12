"""Build the standalone Treasure Hunter workflow from the verified MapHunt AF."""
from pathlib import Path
import re

root = Path(__file__).resolve().parents[2]
source = (root / 'metas/maphunt/MetaFiles/MapHunt.af').read_text()
states = dict(re.findall(r'^STATE: \{(\w+)\} ~~ \{\n(.*?)^~~ \}', source, re.M | re.S))

def rule(condition, action):
    return f'\tIF: {condition}\n\t\tDO: {action}\n'

def actions(*lines, condition='Always'):
    return rule(condition, 'DoAll\n' + '\n'.join('\t\t\t\t' + line for line in lines))

def expr(code):
    return 'DoExpr {' + code + '}'

def setvar(name, value):
    return expr(f'setvar[{name},{value}]')

def goto(name):
    return 'SetState {' + name + '}'

def when(code, name):
    return rule('Expr {' + code + '}', goto(name))

death = rule('Death', goto('MAP_DEATH'))
always = lambda name: rule('Always', goto(name))
clear = 'Chat {/ub clearmotion}'
nav_off = 'SetOpt {EnableNav} {False}'
ready = 'getcharvital_current[1]>0 && getvar[mh_recovery_busy]==0'
healthy = 'getcharvital_current[1]*100>=getcharvital_buffedmax[1]*85'
low = 'getcharvital_current[1]*100<=getcharvital_buffedmax[1]*75'
maps = 'listfilter[wobjectfindallinventorybytemplatetype[1004100],isfalse[listcontains[getvar[pt_skipped],wobjectgetid[$1]]]]'
hunt_started = r'ChatMatch {^\[RynthAi\] Outdoor hunt on: }'
hunt_stopped = r'ChatMatch {^\[RynthAi\] Outdoor hunt (off \(stopped\)|is off)\.}'
hunt_lost = r'ChatMatch {^\[RynthAi\] Outdoor hunt off \(.*\)\.}'
range_restore = (
    expr('if[getpvar[mh_clear_held]==1,rasetsetting[MonsterRange,getpvar[mh_clear_old_range]]]'),
    expr('setpvar[mh_clear_held,0]'),
)

states['Default'] = states['Default'].replace(
    '\tIF: Expr {getpvar[mh_mm_pickup_unresolved]',
    actions(*range_restore, condition='Expr {getpvar[mh_clear_held]==1}') +
    '\tIF: Expr {getpvar[mh_mm_pickup_unresolved]',
    1,
).replace(goto('HUNT_LOAD'), '\n\t\t\t\t'.join((
    setvar('mh_last_heading',0),
    expr('if[testpvar[maphunt_threshold]==0,setpvar[maphunt_threshold,3]]'),
    goto('HUNT_START'),
)))
states['HUNT_START'] = death + when('isfalse[' + ready + ']', 'HUNT_WAIT_RECOVERY') + actions(
    clear, nav_off, 'EmbedNav None {once}', 'SetOpt {EnableCombat} {True}',
    'SetOpt {EnableBuffing} {True}', 'SetOpt {EnableLooting} {True}',
    setvar('mh_scan', 0), setvar('mh_status', '`Starting Rynth Outdoor Hunt here`'), goto('HUNT_START_WAIT'),
    'Chat {/ra hunt start}', condition='Expr {getvar[mh_heartbeat]>0 && getunixtime[]-getvar[mh_heartbeat]<=3}',
) + rule('SecsInStateGE 10', goto('HUNT_UNCONFIRMED'))
states['HUNT_WAIT_RECOVERY'] = when(ready, 'HUNT_START')
states['HUNT_START_WAIT'] = death + actions(setvar('mh_status', '`Rynth Outdoor Hunt is collecting maps`'), goto('HUNT'), condition=hunt_started) + rule('SecsInStateGE 10', goto('HUNT_UNCONFIRMED'))
states['HUNT_UNCONFIRMED'] = actions(
    'Chat {/ra hunt stop}', clear, nav_off, setvar('mh_status', '`Rynth Outdoor Hunt handoff was not confirmed. Check RynthAi and RynthNav, then press Start / Resume.`'),
    goto('HOLD'),
)
states['HUNT'] = death + rule(hunt_lost, goto('HUNT_UNCONFIRMED')) + rule(
    'SecsInStateGE 2', goto('HUNT_COUNT'))
states['HUNT_COUNT'] = death + rule(hunt_lost, goto('HUNT_UNCONFIRMED')) + actions(
    goto('HUNT_STOP'),
    condition='Expr {' + ready + ' && ' + healthy + ' && getunixtime[]>=getvar[tm_map_gate_until] && listcount[' + maps + ']>=getpvar[maphunt_threshold]}',
)
states['HUNT_STOP'] = death + actions(
    setvar('mh_status', '`Switching to treasure maps`'), goto('HUNT_STOP_WAIT'), 'Chat {/ra hunt stop}',
)
states['HUNT_STOP_WAIT'] = death + rule(hunt_stopped, goto('MAP_BATCH')) + rule('SecsInStateGE 10', goto('HUNT_UNCONFIRMED'))
states['MAP_RETURN'] = death + actions(
    clear, nav_off, expr('maraenavrestore[]'), setvar('mh_scan', 0), goto('MAP_BATCH'),
)
directions = dict(zip(('NORTH','NORTHEAST','EAST','SOUTHEAST','SOUTH','SOUTHWEST','WEST','NORTHWEST'), range(0, 360, 45)))
buckets = [f'mh_{distance}_{heading}' for heading in directions.values() for distance in ('far', 'close')]
states['MAP_BATCH'] = death + actions(
    clear, nav_off, setvar('tm_map_id', 0), setvar('tm_cache_anchor', 0),
    setvar('tm_mesh_failures', 0), setvar('mh_detour', 0), setvar('mh_clear_tried', 0),
    setvar('mh_candidates', maps), setvar('mh_best_id', 0), setvar('mh_best_score', 0), setvar('mh_best_group', 0),
    *(setvar(bucket, 'listcreate[]') for bucket in buckets),
    setvar('mh_scan_index', 0), setvar('mh_status', '`Reading map clues for this location`'), goto('MAP_SCAN_NEXT'),
)
states['MAP_SCAN_NEXT'] = death + actions(
    setvar('mh_scan', 1), setvar('tm_map_id', 'wobjectgetid[listgetitem[getvar[mh_candidates],getvar[mh_scan_index]]]'),
    setvar('mh_scan_index', 'getvar[mh_scan_index]+1'), goto('MAP_RESUME'),
    condition='Expr {getvar[mh_scan_index]<listcount[getvar[mh_candidates]]}',
) + always('MAP_SCAN_RANK')

choose_map = actions(
    setvar('mh_scan', 0), setvar('tm_map_id', 'getvar[mh_best_id]'), goto('MAP_RESUME'),
    condition='Expr {getvar[mh_best_id]!=0}',
) + actions(setvar('tm_map_gate_until', 'getunixtime[]+30'), goto('HUNT_START'))

# Read one map at a time. A use can start a dig, so retain the original
# dig/event rules and stop scanning immediately when one fires.
ranking = []
for direction, heading in directions.items():
    for distance, rank in (('FAR', 1), ('CLOSE', 3)):
        name = f'{distance}_{direction}'
        bucket = f'getvar[mh_{distance.lower()}_{heading}]'
        score = f'({rank}+iif[getvar[mh_last_heading]=={heading + 1},1,0])'
        group_size = f'(listcount[getvar[mh_far_{heading}]]+listcount[getvar[mh_close_{heading}]])'
        ranking.append(actions(
            setvar('mh_best_id', f'listgetitem[{bucket},0]'),
            setvar('mh_best_score', score), setvar('mh_best_group', group_size),
            condition=f'Expr {{listcount[{bucket}]>0 && ({score}>getvar[mh_best_score] || ({score}==getvar[mh_best_score] && {group_size}>getvar[mh_best_group]))}}',
        ))
        start, original = states[name].split('\tIF: Always', 1)
        states[name] = start + actions(
            expr(f'listadd[{bucket},getvar[tm_map_id]]'),
            goto('MAP_SCAN_DELAY'), condition='Expr {getvar[mh_scan]==1}',
        ) + '\tIF: Always' + original.replace(
            '\t\t\t\t' + goto('CLUE_STEP'),
            '\t\t\t\t' + setvar('mh_last_heading', heading + 1) + '\n\t\t\t\t' + goto('CLUE_STEP'),
        )
states['MAP_SCAN_RANK'] = death + ''.join(ranking) + choose_map
states['MAP_SCAN_DELAY'] = death + rule('SecsInStateGE 1', goto('MAP_SCAN_NEXT'))
for name in ('DIG_FIRST', 'DIG_SECOND', 'ENCOUNTER_INIT'):
    states[name] = states[name].replace('\t\tDO:\tDoAll\n', '\t\tDO:\tDoAll\n\t\t\t\t' + setvar('mh_scan', 0) + '\n', 1)
states['MAP_RESUME'] = states['MAP_RESUME'].replace('SetOpt {EnableCombat} {True}', 'SetOpt {EnableCombat} {False}')
states['MAP_CLUE_RETRY'] = death + when('getvar[mh_scan]==1','MAP_SCAN_DELAY') + actions(
    setvar('tm_map_gate_until','getunixtime[]+30'), goto('HUNT_START'),
)
states['MAP_MISSING'] = states['MAP_MISSING'].replace('\tIF:\tSecsInStateGE 12',
    rule('All\n\t\t\tSecsInStateGE 2\n\t\t\tExpr {getvar[mh_scan]==1}', goto('MAP_SCAN_DELAY')) + '\tIF:\tSecsInStateGE 12')
states['TEMP_HUNT'] = death + actions(
    clear, nav_off, setvar('tm_map_gate_until', 'getunixtime[]+60'), goto('HUNT_START'),
)
states['RECOVERY_WAIT'] = states['RECOVERY_WAIT'].replace(goto('MAP_RETURN'), goto('HUNT_START'))
states['DEATH_READY'] = states['DEATH_READY'].replace(goto('HUNT_LOAD'), goto('HUNT_START'))
states['MAP_DEATH'] = states['MAP_DEATH'].replace(clear, '\n\t\t\t\t'.join(
    ('Chat {/ra hunt stop}', *range_restore, clear)), 1)

# Active clue legs yield only for a dense local pack or low health. The same
# anchor and a time limit prevent the clear from becoming another hunt.
local_mobs = 'listcount[listfilter[wobjectfindallbyobjectclass[5],coordinatedistanceflat[getplayercoordinates[],wobjectgetphysicscoordinates[$1]]<=30]]'
radius = 'coordinatedistanceflat[getplayercoordinates[],getvar[mh_clear_anchor]]'
states['MAP_COMBAT_RESUME'] = death + actions(
    clear, nav_off, expr('maraenavrestore[]'), setvar('mh_clear_anchor', 'getplayercoordinates[]'),
    expr('setpvar[mh_clear_old_range,ragetsetting[MonsterRange]]'),
    expr('setpvar[mh_clear_held,1]'), expr('rasetsetting[MonsterRange,27]'),
    setvar('mh_clear_deadline', 'getunixtime[]+15'), setvar('mh_clear_tried', 1), setvar('mh_status', '`Clearing nearby monsters before resuming the same map`'),
    goto('MAP_CLEAR'),
)
states['MAP_CLEAR'] = death + when(radius + '>=27', 'MAP_CLEAR_DONE') + when('getunixtime[]>=getvar[mh_clear_deadline]', 'MAP_CLEAR_DONE') + rule(
    'All\n\t\t\tSecsInStateGE 2\n\t\t\tExpr {' + local_mobs + '==0 && ' + healthy + '}', goto('MAP_CLEAR_DONE'),
) + actions('SetOpt {EnableCombat} {True}', 'SetOpt {EnableBuffing} {True}', 'SetOpt {EnableLooting} {False}')
states['MAP_CLEAR_DONE'] = death + actions(clear, 'SetOpt {EnableCombat} {False}', *range_restore, goto('MAP_USE'))
for name, body in states.items():
    if goto('MAP_COMBAT_RESUME') not in body:
        continue
    states[name] = body.replace('Expr {' + low + '}', 'Expr {' + low + ' && getvar[mh_clear_tried]==0}')
for name in ('CLUE_STEP','MAP_MESH_WAIT','DIRECT_WAIT'):
    states[name] = states[name].replace(death, death + when('getvar[mh_clear_tried]==0 && ' + local_mobs + '>=3', 'MAP_COMBAT_RESUME'), 1)
# Measured progress watchdog and two short detours, trying either side of the
# clue. Mesh mode keeps requiring a mesh path for every detour.
start_watch = setvar('mh_progress_at', 'getunixtime[]') + '\n\t\t\t\t' + setvar('tm_watch_pos', 'getplayercoordinates[]')
for name in ('DIRECT_PREP','MAP_MESH_PREP'):
    states[name] = states[name].replace(setvar('tm_walk_ack',0), setvar('tm_walk_ack',0) + '\n\t\t\t\t' + start_watch)
for name in ('DIRECT_WAIT','MAP_MESH_WAIT'):
    states[name] = states[name].replace(goto('MISSION_ERROR'), goto('MAP_SNAG')).replace(goto('MAP_MESH_FAILED'), goto('MAP_SNAG'))
    states[name] = states[name].replace('\tIF: SecsInStateGE 45',
        when('getvar[tm_walk_ack]==1 && getunixtime[]-getvar[mh_progress_at]>=8','MAP_SNAG') + '\tIF: SecsInStateGE 45')
states['MAP_SNAG'] = death + actions(
    clear, nav_off, expr('maraenavrestore[]'),
    expr('if[getvar[mh_detour]==0,setvar[mh_snag_pos,getplayercoordinates[]]]'), goto('MAP_DETOUR'),
)
states['MAP_DETOUR'] = death + when('getvar[mh_clear_tried]==0 && ' + local_mobs + '>=3', 'MAP_COMBAT_RESUME') + when(
    'getvar[mh_detour]>=2','MAP_TRAVERSE_FAILED',
) + actions(
    setvar('mh_detour', 'getvar[mh_detour]+1'),
    setvar('mh_side_heading', 'getvar[mh_last_heading]-1+iif[getvar[mh_detour]==1,60,300]'),
    setvar('tm_mesh_heading', 'iif[getvar[mh_side_heading]>=360,getvar[mh_side_heading]-360,getvar[mh_side_heading]]'),
    setvar('tm_mesh_step', 12), setvar('tm_step_origin', 'getplayercoordinates[]'),
    goto('CLUE_STEP'),
)
states['MAP_TRAVERSE_FAILED'] = death + actions(
    expr('listadd[getvar[pt_skipped],getvar[tm_map_id]]'),
    expr('setpvar[mh_traverse_failures,getpvar[mh_traverse_failures]+1]'),
    setvar('mh_failure_id', 'getvar[tm_map_id]'), setvar('mh_failure_pending', 1),
    setvar('mh_status', '`Map traversal blocked after both detours`'), goto('MAP_FAILURE_LOG'),
)
states['MAP_FAILURE_LOG'] = death + when('getvar[mh_failure_pending]==0','MAP_RETURN')
states['STEP_DONE'] = states['STEP_DONE'].replace(goto('MAP_RESUME'), goto('MAP_STEP_RESUME'))
states['MAP_MESH_WAIT'] = states['MAP_MESH_WAIT'].replace(goto('MAP_RESUME'), goto('MAP_STEP_RESUME'))
states['MAP_STEP_RESUME'] = death + actions(setvar('mh_clear_tried', 0), goto('MAP_RESUME'))

# The standalone app services movement and durable currency requests on its pump.
states['INVENTORY_REVIEW'] = states['INVENTORY_REVIEW'].replace('setvar[mh_schema,1]','setvar[mh_schema,2]')
states['Default'] = re.sub(r'^\tIF: Expr \{maraemissionapi\[\]<6\}\n\t\tDO: SetState \{SUPPORT_REQUIRED\}\n', '', states['Default'], flags=re.M).replace('setvar[mh_schema,1]','setvar[mh_schema,2]')
for name, body in states.items():
    states[name] = re.sub(r'^\s*DoExpr \{maraenavrestore\[\]\}\n', '\n', body, flags=re.M).replace(
        'maraerecoverybusy[]', 'getvar[mh_recovery_busy]',
    ).replace('setvar[tm_cache_sent,maraecachepickup[wobjectfindbyid[getvar[tm_cache_pending]]]]',
              'setvar[tm_cache_sent,-1]')
# Bind the cache only after the selected ID is the one actually open. A definitive
# native refusal skips that item; a dispatched but uncertain move still holds.
states['CACHE_SEARCH'] = states['CACHE_SEARCH'].replace(
    'getvar[tm_cache_id]==0 && listcontains[getvar[tm_cache_rejected]',
    'getvar[tm_cache_id]==0 && getvar[tm_cache_probe_id]!=0 && wobjectgetid[wobjectgetopencontainer[]]==getvar[tm_cache_probe_id] && listcontains[getvar[tm_cache_rejected]',
)
states['CACHE_PREP'] = states['CACHE_PREP'].replace(setvar('tm_cache_pickups',0),
    setvar('tm_cache_pickups',0) + '\n\t\t\t\t' + setvar('mh_rejected_currency','listcreate[]'))
currency = '(wobjectgetintprop[$1,218103808]==1004101 || wobjectgetintprop[$1,218103808]==20630 || wobjectgetobjectclass[$1]==15)'
untried = 'isfalse[listcontains[getvar[mh_rejected_currency],wobjectgetid[$1]]]'
for name in ('CACHE_SEARCH','CACHE_SETTLE'):
    states[name] = states[name].replace('wobjectgetintprop[$1,218103808]==1004101 || wobjectgetobjectclass[$1]==15', currency+' && '+untried)
candidate = 'listfilter[wobjectfindallbycontainer[wobjectgetopencontainer[]], `'+currency+' && '+untried+'`]'
doubloons = 'listfilter[getvar[mh_eligible_currency], `wobjectgetintprop[$1,218103808]==1004101`]'
states['CACHE_SEARCH'] = states['CACHE_SEARCH'].replace(
    setvar('tm_cache_pending', f'wobjectgetid[listgetitem[{candidate},0]]'),
    '\n\t\t\t\t'.join((
        setvar('mh_eligible_currency',candidate),
        setvar('mh_doubloon_currency',doubloons),
        setvar('tm_cache_pending',
               'wobjectgetid[listgetitem[iif[listcount[getvar[mh_doubloon_currency]]>0,getvar[mh_doubloon_currency],getvar[mh_eligible_currency]],0]]'),
    )),
)
reject = 'Expr {getvar[tm_cache_sent]==0}\n\t\tDO: DoAll\n'
states['CACHE_CONFIRM'] = states['CACHE_CONFIRM'].replace(reject, reject +
    '\t\t\t\t'+expr('listadd[getvar[mh_rejected_currency],getvar[tm_cache_pending]]')+'\n')

# Do not let generic AF observations confirm a move until the pump has checked
# the original item and the inventory delta against its durable checkpoint.
clock = 'stopwatchelapsedseconds[getvar[mh_reward_clock]]'
start_clock = (
    expr('if[testvar[mh_reward_clock]==0,setvar[mh_reward_clock,stopwatchcreate[]]]'),
    expr('stopwatchstart[getvar[mh_reward_clock]]'),
)
stamp_reward = setvar('mh_reward_at',clock)
reward_settled = clock+'>=getvar[mh_reward_at]+5'
states['Default'] = states['Default'].replace(goto('HUNT_START'),
    '\n\t\t\t\t'.join((*start_clock, setvar('mh_reward_at',-1), goto('HUNT_START'))))
# Completion can arrive on the same tick as a corpse payout or while a
# digsite return is already under way. Always handle the cache cue first.
for name, body in states.items():
    if name != 'ENCOUNTER' and not name.startswith('DIGSITE_'):
        continue
    rules = re.split(r'(?=^\tIF:)',body,flags=re.M)
    reward = next((rule for rule in rules if 'Marae Lassel Doubloons (corpse)' in rule),None)
    completion = next((rule for rule in rules if 'Something buried at the dig gives way' in rule),None)
    if reward is None or completion is None:
        continue
    completion_rule = completion.replace(goto('CACHE_PREP'),
        '\n\t\t\t\t'.join((
            expr('if[getvar[mh_aun_seen]==1 && getinventorycountbytemplatetype[1004101]>getvar[tm_doubloon_before],setvar[mh_reward_at,'+clock+']]'),
            setvar('mh_corpse_paid',0), goto('CACHE_PREP'),
        )))
    corpse_rule = actions(
        clear, nav_off, 'SetOpt {EnableCombat} {False}', 'SetOpt {EnableLooting} {False}',
        setvar('mh_corpse_paid',1), stamp_reward, setvar('tm_cache_deadline','getunixtime[]+300'), goto('CACHE_PREP'),
        condition='Expr {getpvar[mh_tm_dig_active]==1 && getvar[mh_aun_seen]==1 && getinventorycountbytemplatetype[1004101]>getvar[tm_doubloon_before]}',
    )
    rules[rules.index(reward)] = completion_rule + corpse_rule
    rules.remove(completion)
    states[name] = ''.join(rules)

states['CACHE_PREP'] = states['CACHE_PREP'].replace(
    '\t\t\t\tSetOpt {EnableLooting} {False}',
    '\t\t\t\t'+clear+'\n\t\t\t\tSetOpt {EnableLooting} {False}\n\t\t\t\tSetOpt {EnableBuffing} {False}',
).replace(goto('CACHE_RETURN_CHECK'), '\n\t\t\t\t'.join((
    setvar('mh_status','`Holding position for the Unearthed Cache to spawn`'),
    goto('CACHE_SPAWN_WAIT'),
)))
states['CACHE_SPAWN_WAIT'] = death + when(
    'getunixtime[]>=getvar[tm_cache_deadline]', 'MISSION_ERROR',
) + rule('SecsInStateGE 2', goto('CACHE_RETURN_CHECK'))

# Inventory growth by itself cannot skip a delayed cache. A confirmed reward
# corpse may finish after its grace period if a local scan found no cache.
states['CACHE_SEARCH'] = re.sub(
    r'^\tIF: Expr \{getpvar\[mh_tm_dig_active\]==1 && getvar\[tm_cache_id\]==0[^\n]+\n\t\tDO: SetState \{CACHE_FINISH\}\n',
    '', states['CACHE_SEARCH'],flags=re.M,
)
states['CACHE_CHOOSE'] = states['CACHE_CHOOSE'].replace(
    '\tIF: Always', actions(
        expr('setpvar[mh_tm_stat_success_encounter,getpvar[mh_tm_stat_success_encounter]+1]'),
        goto('CACHE_FINISH'), condition='Expr {getvar[mh_corpse_paid]==1 && '+reward_settled+'}',
    )+actions(setvar('tm_cache_retry_at','getunixtime[]+1'), goto('CACHE_SEARCH'),
        condition='Expr {getvar[mh_corpse_paid]==1}',
    )+'\tIF: Always', 1,
)
states['ENCOUNTER'] = states['ENCOUNTER'].replace(setvar('tm_aun_loot_active',1),
    setvar('tm_aun_loot_active',1)+'\n\t\t\t\t'+setvar('mh_aun_seen',1))
states['ENCOUNTER_INIT'] = states['ENCOUNTER_INIT'].replace(setvar('mh_scan',0),
    '\n\t\t\t\t'.join((setvar('mh_scan',0),setvar('mh_corpse_paid',0),setvar('mh_aun_seen',0),setvar('mh_reward_at',-1))))
states['CACHE_FINISH'] = states['CACHE_FINISH'].replace(setvar('tm_map_id',0),
    '\n\t\t\t\t'.join((setvar('tm_map_id',0),setvar('mh_corpse_paid',0),setvar('mh_reward_at',-1))),
).replace('\tIF:\tAlways', '\tIF: Expr {getvar[mh_reward_at]<0 || '+reward_settled+'}')
confirmed = setvar('tm_cache_pickups','getvar[tm_cache_pickups]+1')
states['CACHE_CONFIRM'] = states['CACHE_CONFIRM'].replace(
    confirmed, expr('if[getvar[tm_cache_pending_template]==1004101,setvar[mh_reward_at,'+clock+']]')+'\n\t\t\t\t'+confirmed,
)

# Cache identity is scoped to the map use that kicked off the dig. A side
# reward can borrow the pickup workflow without advancing the selected map.
live_caches = 'wobjectfindalllandscapebynamerx[`^Unearthed Cache$`]'
live_ids = f'listmap[{live_caches},`wobjectgetid[$1]`]'
map_use = expr('actiontryuseitem[wobjectfindbyid[getvar[tm_map_id]]]')
states['MAP_USE'] = states['MAP_USE'].replace(map_use, '\n\t\t\t\t'.join((
    expr('if[getpvar[mh_tm_dig_active]==0,setpvar[mh_cache_before_dig,'+live_ids+']]'),
    map_use,
)))
states['Default'] = states['Default'].replace(setvar('mh_reward_at',-1),
    setvar('mh_reward_at',-1)+'\n\t\t\t\t'+setvar('mh_side_cache',0))
states['MAP_BATCH'] = states['MAP_BATCH'].replace(setvar('tm_cache_anchor',0),
    '\n\t\t\t\t'.join((
        setvar('tm_cache_anchor',0), setvar('mh_side_cache',0),
        expr('setpvar[mh_cache_before_dig,listcreate[]]'),
    )))
side_cue = r'ChatMatch {(?i)^Something buried at the dig gives way, and a cache settles into the loose earth\. It answers only to you\.}'
for name in ('DIRECT_WAIT','MAP_MESH_WAIT','MAP_CLEAR','CLUE_STEP','MAP_RESUME'):
    states[name] = states[name].replace(death, death+rule(
        'All\n\t\t\t'+side_cue+'\n\t\t\tExpr {getpvar[mh_tm_dig_active]==0 && getvar[tm_map_id]!=0 && getvar[mh_scan]==0 && getunixtime[]>=getvar[mh_side_retry_at]}',
        goto('SIDE_CACHE_START'),
    ),1)
states['SIDE_CACHE_START'] = death + actions(
    clear, nav_off, 'SetOpt {EnableCombat} {False}', 'SetOpt {EnableLooting} {False}',
    *range_restore, setvar('mh_side_cache',1), setvar('mh_corpse_paid',0), setvar('mh_reward_at',-1),
    setvar('tm_cache_deadline','getunixtime[]+20'), goto('CACHE_PREP'),
)
pickup_restore = (
    expr('if[getpvar[mh_pt_cache_pickup_held]==1,rasetsetting[`LootChestsMacroOff`,getpvar[mh_pt_cache_old_pickup]]]'),
    expr('setpvar[mh_pt_cache_pickup_held,0]'),
)
states['SIDE_CACHE_DONE'] = death + when('getpvar[mh_mm_pickup_unresolved]==1','INVENTORY_REVIEW') + actions(
    clear, nav_off, *pickup_restore, setvar('mh_side_cache',0), setvar('mh_side_retry_at','getunixtime[]+10'),
    setvar('tm_cache_anchor',0), setvar('tm_cache_id',0), setvar('tm_cache_probe_id',0),
    setvar('mh_reward_at',-1), setvar('mh_status','`Resuming the same map after the nearby cache check`'),
    goto('MAP_RESUME'), condition='Expr {getvar[mh_reward_at]<0 || '+reward_settled+'}',
)
states['MAP_DEATH'] = states['MAP_DEATH'].replace(goto('DEATH_WAIT'),
    setvar('mh_side_cache',0)+'\n\t\t\t\t'+goto('DEATH_WAIT'))
# The app can enter DEATH_WAIT on the pump without executing MAP_DEATH.
states['DEATH_READY'] = states['DEATH_READY'].replace(goto('HUNT_START'),
    setvar('mh_side_cache',0)+'\n\t\t\t\t'+goto('HUNT_START'))

position = 'wobjectgetphysicscoordinates[$1]'
near = f'coordinatedistanceflat[getplayercoordinates[],{position}]'
from_dig = f'coordinatedistanceflat[getvar[tm_cache_anchor],{position}]'
eligible = (
    'isfalse[listcontains[getpvar[mh_cache_before_dig],wobjectgetid[$1]]] && '
    'isfalse[listcontains[getvar[tm_cache_tried],wobjectgetid[$1]]] && '
    'isfalse[listcontains[getvar[tm_cache_rejected],wobjectgetid[$1]]] && '
    f'iif[getvar[mh_side_cache]==1,strlen[{position}]>0 && {near}<=3,strlen[{position}]==0 || {from_dig}<=55]'
)
distance = lambda arg: f'iif[strlen[wobjectgetphysicscoordinates[{arg}]]>0,coordinatedistanceflat[getplayercoordinates[],wobjectgetphysicscoordinates[{arg}]],1000]'
nearest = f'iif[{distance("$1")}<{distance("$2")},-1,iif[{distance("$1")}>{distance("$2")},1,0]]'
filtered = f'listfilter[{live_caches},`{eligible}`]'
states['CACHE_SCAN'] = re.sub(
    r'^\s*DoExpr \{setvar\[tm_cache_candidates,.*$',
    '\n\t\t\t\t'+setvar('tm_cache_candidates',f'listsort[{filtered},`{nearest}`]'),
    states['CACHE_SCAN'], flags=re.M,
)
states['CACHE_PREP'] = states['CACHE_PREP'].replace(goto('CACHE_SPAWN_WAIT'),
    setvar('mh_cache_return_checked',0)+'\n\t\t\t\t'+goto('CACHE_SPAWN_WAIT'))
states['CACHE_SPAWN_WAIT'] = states['CACHE_SPAWN_WAIT'].replace(goto('CACHE_RETURN_CHECK'),goto('CACHE_SCAN'))
after_candidates = rule('Expr {listcount[getvar[tm_cache_candidates]]>0}',goto('CACHE_TRY_NEXT'))
states['CACHE_CHOOSE'] = states['CACHE_CHOOSE'].replace(after_candidates,after_candidates+when(
    'getvar[mh_side_cache]==0 && getvar[mh_cache_return_checked]==0 && getvar[tm_cache_anchor]!=0 && '
    'strlen[getvar[tm_cache_anchor]]>0 && coordinatedistanceflat[getplayercoordinates[],getvar[tm_cache_anchor]]>3',
    'CACHE_RETURN',
)+actions(
    setvar('tm_cache_retry_at','getunixtime[]+1'),goto('CACHE_SEARCH'),condition='Expr {getvar[mh_side_cache]==1}',
))
states['CACHE_RETURN'] = states['CACHE_RETURN'].replace(
    setvar('tm_walk_target','getvar[tm_cache_anchor]'),
    setvar('mh_cache_return_checked',1)+'\n\t\t\t\t'+setvar('tm_walk_target','getvar[tm_cache_anchor]'),
)
# Side attempts never walk. Recheck range before opening and let a refused or
# vanished candidate expire quickly. An acknowledged item move keeps its normal
# settling window, and an unconfirmed move is still routed to inventory review.
gone = f'isfalse[listcontains[{live_ids},getvar[tm_cache_probe_id]]]'
states['CACHE_OPEN_SELECTED'] = states['CACHE_OPEN_SELECTED'].replace(
    '\tIF: Always',when('getvar[mh_side_cache]==1 && ('+gone+' || '
    'strlen[wobjectgetphysicscoordinates[wobjectfindbyid[getvar[tm_cache_probe_id]]]]==0 || '
    'coordinatedistanceflat[getplayercoordinates[],wobjectgetphysicscoordinates[wobjectfindbyid[getvar[tm_cache_probe_id]]]]>3)',
    'CACHE_SKIP_SELECTED')+'\tIF: Always',1,
).replace('getunixtime[]+8','getunixtime[]+iif[getvar[mh_side_cache]==1,3,8]')
states['CACHE_APPROACH_CHECK'] = states['CACHE_APPROACH_CHECK'].replace(
    'IF: Expr {strlen', 'IF: Expr {getvar[mh_side_cache]==0 && strlen',1)
states['CACHE_SEARCH'] = states['CACHE_SEARCH'].replace(
    'getvar[tm_cache_probe_id]!=0 && getunixtime[]>=getvar[tm_cache_probe_until]',
    f'getvar[tm_cache_probe_id]!=0 && (getunixtime[]>=getvar[tm_cache_probe_until] || (getvar[mh_side_cache]==1 && {gone}))',1,
)
states['CACHE_FINISH'] = states['CACHE_FINISH'].replace(
    '\tIF: Expr {getvar[mh_reward_at]<0', when('getvar[mh_side_cache]==1 && (getvar[mh_reward_at]<0 || '+reward_settled+')',
    'SIDE_CACHE_DONE')+'\tIF: Expr {getvar[mh_side_cache]==0 && (getvar[mh_reward_at]<0',1,
).replace(reward_settled+'}\n\t\tDO:\tDoAll',reward_settled+')}\n\t\tDO:\tDoAll',1)
for name, body in states.items():
    if name.startswith('CACHE_') and name not in ('CACHE_CONFIRM','CACHE_FINISH','CACHE_PREP'):
        states[name] = body.replace(death,death+when(
            'getvar[mh_side_cache]==1 && getunixtime[]>=getvar[tm_cache_deadline]',
            'SIDE_CACHE_DONE',
        ),1)
# The side exit honors any remaining doubloon settle interval without
# issuing another pickup or treating the side as a failed map.
for name, body in states.items():
    if name.startswith('CACHE_') and name not in ('CACHE_CONFIRM','CACHE_FINISH','CACHE_PREP'):
        states[name] = body.replace(
            'Expr {getunixtime[]>=getvar[tm_cache_deadline]}',
            'Expr {getvar[mh_side_cache]==0 && getunixtime[]>=getvar[tm_cache_deadline]}',
        )
states['CACHE_SEARCH'] = states['CACHE_SEARCH'].replace(
    death,death+when('getvar[mh_side_cache]==1 && getvar[tm_cache_id]!=0 && '
        f'isfalse[listcontains[{live_ids},getvar[tm_cache_id]]]', 'SIDE_CACHE_DONE'),1,
).replace(
    '&& getunixtime[]>=getvar[tm_cache_pickup_retry_at]}',
    '&& getunixtime[]>=getvar[tm_cache_pickup_retry_at] && (getvar[mh_side_cache]==0 || getunixtime[]<getvar[tm_cache_deadline])}',1,
)

# Currency confirmation is bounded. The pump logs and retires an expired
# intent before the meta skips that item and considers the remaining rewards.
for name in ('Default','MISSION_ERROR','DEATH_READY','SIDE_CACHE_DONE'):
    states[name] = states[name].replace(
        when('getpvar[mh_mm_pickup_unresolved]==1','INVENTORY_REVIEW'), '',
    )
confirm = states['CACHE_CONFIRM'].find('\tIF: SecsInStateGE 20')
assert confirm>=0
states['CACHE_CONFIRM'] = states['CACHE_CONFIRM'][:confirm].replace(
    'getinventorycountbytemplatetype[getvar[tm_cache_pending_template]]>getvar[tm_cache_before_count]',
    '(getvar[tm_cache_pending_template]!=1004101 || getinventorycountbytemplatetype[1004101]>getvar[tm_cache_before_count])',
) + rule(
    'All\n\t\t\tSecsInStateGE 5\n\t\t\tExpr {getvar[tm_cache_pending_template]!=1004101 && getvar[tm_cache_sent]==-1}',
    goto('CACHE_PICKUP_EXPIRED'),
) + rule('SecsInStateGE 20',goto('CACHE_PICKUP_EXPIRED'))
states['CACHE_PICKUP_EXPIRED'] = death
states['CACHE_PREP'] = states['CACHE_PREP'].replace(setvar('tm_cache_pickups',0),
    setvar('tm_cache_pickups',0)+'\n\t\t\t\t'+setvar('mh_pickup_expired',0))
states['CACHE_SEARCH'] = states['CACHE_SEARCH'].replace(
    'getvar[tm_cache_pickups]==0 &&','getvar[tm_cache_pickups]==0 && getvar[mh_pickup_expired]==0 &&',1,
).replace('&& getvar[tm_cache_pickups]>0}', '&& (getvar[tm_cache_pickups]>0 || getvar[mh_pickup_expired]==1)}',1)
states['CACHE_SEARCH'] = states['CACHE_SEARCH'].replace(death,death+when(
    f'getvar[mh_pickup_expired]==1 && getvar[tm_cache_id]!=0 && isfalse[listcontains[{live_ids},getvar[tm_cache_id]]]',
    'CACHE_FINISH',
),1)

# Optional ordinary corpse looting only in map fights. Suspend Rynth's
# nearby-chest search while this run controls a map, and restore it at Hunt.
combat_loot = 'getpvar[maphunt_combat_loot]==1'
hold_chests = expr('if['+combat_loot+' && getpvar[mh_nearby_chests_held]==0,listcreate['
    'setpvar[mh_old_nearby_chests,ragetsetting[LootNearbyChests]],'
    'setpvar[mh_nearby_chests_held,1],rasetsetting[LootNearbyChests,0]]]')
restore_chests = (
    expr('if[getpvar[mh_nearby_chests_held]==1,rasetsetting[LootNearbyChests,getpvar[mh_old_nearby_chests]]]'),
    expr('setpvar[mh_nearby_chests_held,0]'),
)
def insert_after(body,marker,*added):
    return body.replace(marker, '\n\t\t\t\t'.join((marker,*added)),1)

states['HUNT_START'] = insert_after(states['HUNT_START'],nav_off,*restore_chests)
states['MAP_CLEAR'] = insert_after(states['MAP_CLEAR'],'SetOpt {EnableLooting} {False}',
    hold_chests,expr('if['+combat_loot+',rasetsetting[EnableLooting,1]]'))
states['MAP_CLEAR_DONE'] = insert_after(states['MAP_CLEAR_DONE'],clear,
    expr('if['+combat_loot+' || getpvar[mh_nearby_chests_held]==1,rasetsetting[EnableLooting,0]]'))
states['ENCOUNTER_INIT'] = insert_after(states['ENCOUNTER_INIT'],'SetOpt {EnableLooting} {False}',
    hold_chests,expr('if['+combat_loot+',rasetsetting[EnableLooting,1]]'))
# Keep the original Aun reward-corpse exception even with the toggle off.
states['ENCOUNTER'] = insert_after(states['ENCOUNTER'],setvar('tm_aun_loot_active',0),
    expr('if['+combat_loot+',rasetsetting[EnableLooting,1]]'))
states['ENCOUNTER'] += actions(hold_chests,expr('rasetsetting[EnableLooting,1]'),
    condition='Expr {'+combat_loot+'}')
for name in ('DIGSITE_RETURN','DIGSITE_FORCE_RETURN'):
    marker = setvar('tm_walk_target','getvar[tm_cache_anchor]') if name=='DIGSITE_RETURN' else setvar('tm_anchor_forced',1)
    states[name] = insert_after(states[name],marker,
        expr('if['+combat_loot+' || getpvar[mh_nearby_chests_held]==1,rasetsetting[EnableLooting,0]]'))
for name in ('DIGSITE_RETURN_COMBAT','DIGSITE_RETURN_DONE'):
    states[name] = insert_after(states[name],'SetOpt {EnableCombat} {True}',
        hold_chests,expr('if['+combat_loot+',rasetsetting[EnableLooting,1]]'))

# Stop first, then use the selected cache from a settled position. Across a
# cache collection, each ID gets at most an initial use and one retry.
def cache_trace(channel, message, cache):
    return setvar('mh_cache_trace_'+channel,f'`{message} cache `+{cache}+` at `+{clock}')
probe = 'getvar[tm_cache_probe_id]'
opened = 'getvar[tm_cache_id]'
probe_pos = f'wobjectgetphysicscoordinates[wobjectfindbyid[{probe}]]'
probe_range = f'coordinatedistanceflat[getplayercoordinates[],{probe_pos}]'
visible_in_reach = f'isfalse[{gone}] && strlen[{probe_pos}]>0 && {probe_range}<=3'
open_counts = 'getvar[mh_cache_open_tried]'
was_used = f'listcontains[{open_counts},{probe}]==1'
open_retry = 'getvar[mh_cache_open_attempt]==1 && '+visible_in_reach
states['CACHE_PREP'] = insert_after(states['CACHE_PREP'],setvar('tm_cache_id',0),
    setvar('mh_cache_open_tried','listcreate[]'),setvar('mh_cache_open_failed','listcreate[]'),
    setvar('mh_cache_open_attempt',0))
states['CACHE_SCAN'] = states['CACHE_SCAN'].replace(
    'isfalse[listcontains[getvar[tm_cache_tried],wobjectgetid[$1]]]',
    'isfalse[listcontains[getvar[tm_cache_tried],wobjectgetid[$1]]] && '
    'isfalse[listcontains[getvar[mh_cache_open_failed],wobjectgetid[$1]]]',1)
states['CACHE_TRY_NEXT'] = insert_after(states['CACHE_TRY_NEXT'],
    setvar('tm_cache_probe_id','wobjectgetid[listgetitem[getvar[tm_cache_candidates],0]]'),
    setvar('mh_cache_open_attempt',0))
# If a previously confirmed window closes, a reopen uses its remaining retry.
states['CACHE_REOPEN_BOUND'] = insert_after(states['CACHE_REOPEN_BOUND'],setvar('tm_cache_probe_id',opened),
    setvar('mh_cache_open_attempt',f'iif[{was_used},1,0]'))
cache_deadline = death + when('getvar[mh_side_cache]==1 && getunixtime[]>=getvar[tm_cache_deadline]','SIDE_CACHE_DONE') + when(
    'getvar[mh_side_cache]==0 && getunixtime[]>=getvar[tm_cache_deadline]','MISSION_ERROR')
states['CACHE_OPEN_SELECTED'] = cache_deadline + actions(
    clear, nav_off, setvar('mh_status','`Settling before opening the selected cache`'), goto('CACHE_OPEN_SETTLE'),
)
out_of_reach = f'{gone} || (strlen[{probe_pos}]>0 && {probe_range}>3) || (getvar[mh_side_cache]==1 && strlen[{probe_pos}]==0)'
states['CACHE_OPEN_SETTLE'] = cache_deadline + when(out_of_reach,'CACHE_OPEN_FAILED') + rule(
    'All\n\t\t\tSecsInStateGE 1\n\t\t\tExpr {getbusystate[]==0}',goto('CACHE_OPEN_USE'),
) + rule('SecsInStateGE 4',goto('CACHE_OPEN_FAILED'))
states['CACHE_OPEN_USE'] = cache_deadline + when(out_of_reach,'CACHE_OPEN_FAILED') + actions(
    setvar('mh_cache_open_attempt','getvar[mh_cache_open_attempt]+1'),
    expr('if[getvar[mh_cache_open_attempt]==1,listadd[getvar[mh_cache_open_tried],'+probe+'],listadd[getvar[mh_cache_open_failed],'+probe+']]'),
    setvar('mh_cache_trace_open',f'`Open requested for cache `+{probe}+` (attempt `+getvar[mh_cache_open_attempt]+`, range `+{probe_range}+`) at `+{clock}'),
    setvar('tm_cache_probe_until','getunixtime[]+iif[getvar[mh_side_cache]==1,3,4]'),
    setvar('mh_status','`Waiting for the selected cache to open`'),
    expr('actiontryuseitem[wobjectfindbyid['+probe+']]'),goto('CACHE_SEARCH'),
)
open_failed = cache_trace('failure','No open confirmation or cache unavailable for',probe)
states['CACHE_OPEN_FAILED'] = cache_deadline + actions(
    open_failed, goto('CACHE_FINISH'),
    condition=f'Expr {{{probe}=={opened} && (getvar[tm_cache_pickups]>0 || getvar[mh_pickup_expired]==1)}}',
) + actions(
    open_failed,expr('listadd[getvar[mh_cache_open_failed],'+probe+']'),
    expr('if['+probe+'=='+opened+',setvar[tm_cache_id,0]]'),
    setvar('tm_cache_probe_id',0),goto('CACHE_SCAN'),
)
probe_timeout = r'^\tIF: Expr \{getvar\[tm_cache_probe_id\]!=0 && \(getunixtime\[\]>=getvar\[tm_cache_probe_until\][^\n]+\n\t\tDO: DoAll\n\t\t\t\tDoExpr \{setvar\[tm_cache_probe_id,0\]\}\n\t\t\t\tSetState \{CACHE_SEARCH\}\n'
states['CACHE_SEARCH'], timeout_replacements = re.subn(probe_timeout,
    lambda _: when(probe+'!=0 && getunixtime[]>=getvar[tm_cache_probe_until] && '+open_retry,'CACHE_OPEN_SELECTED')+
        when(probe+'!=0 && (getunixtime[]>=getvar[tm_cache_probe_until] || '+gone+')','CACHE_OPEN_FAILED'),
    states['CACHE_SEARCH'],flags=re.M)
assert timeout_replacements==1
states['CACHE_SEARCH'] = states['CACHE_SEARCH'].replace(
    'getvar[tm_cache_id]==0 && getvar[tm_cache_probe_id]!=0 && wobjectgetid[wobjectgetopencontainer[]]==getvar[tm_cache_probe_id]',
    '(getvar[tm_cache_id]==0 || getvar[tm_cache_id]==getvar[tm_cache_probe_id]) && getvar[tm_cache_probe_id]!=0 && wobjectgetid[wobjectgetopencontainer[]]==getvar[tm_cache_probe_id]',
)
states['CACHE_SEARCH'] = insert_after(states['CACHE_SEARCH'],setvar('tm_cache_id','wobjectgetid[wobjectgetopencontainer[]]'),
    cache_trace('bound','Open confirmed for',opened))
# Apply the same two-use budget when a confirmed window closes unexpectedly.
states['CACHE_CHOOSE'] = states['CACHE_CHOOSE'].replace(
    '\tIF: Expr {getvar[mh_side_cache]==1}\n',
    when('getvar[mh_side_cache]==1 && listcount[getvar[mh_cache_open_failed]]>0','SIDE_CACHE_DONE')+
    '\tIF: Expr {getvar[mh_side_cache]==1}\n',1,
)
states['CACHE_REOPEN_BOUND'] = states['CACHE_REOPEN_BOUND'].replace(
    '\tIF: Always', actions(setvar('tm_cache_probe_id',opened),goto('CACHE_OPEN_FAILED'),
        condition=f'Expr {{listcontains[getvar[mh_cache_open_failed],{opened}]==1}}')+'\tIF: Always',1)
states['CACHE_RELEASE_EMPTY'] = insert_after(states['CACHE_RELEASE_EMPTY'],expr('listadd[getvar[tm_cache_rejected],getvar[tm_cache_id]]'),
    setvar('mh_cache_trace_failure',f'`Opened cache `+{opened}+` yielded no eligible readable currency; open ID `+wobjectgetid[wobjectgetopencontainer[]]+`, visible items `+listcount[wobjectfindallbycontainer[wobjectgetopencontainer[]]]+` at `+{clock}'),
    expr('listadd[getvar[mh_cache_open_failed],'+opened+']'))
# Give the normal event reward path one minute. Let any already-issued
# pickup finish its bounded confirmation before giving Rynth ownership.
states['CACHE_PREP'] = insert_after(states['CACHE_PREP'],setvar('tm_cache_id',0),
    setvar('mh_cache_watch_at','getunixtime[]+60'),setvar('mh_cache_fallback_done',0))
unpaid_reward = ('getvar[mh_side_cache]==0 && getvar[mh_cache_fallback_done]==0 && '
    'getvar[mh_reward_at]<0 && getinventorycountbytemplatetype[1004101]<=getvar[tm_doubloon_before]')
for name in states:
    if name.startswith('CACHE_') and name not in (
        'CACHE_PREP','CACHE_FINISH','CACHE_CONFIRM','CACHE_PICKUP_EXPIRED',
    ):
        states[name] = states[name].replace(death,death+when(
            unpaid_reward+' && getunixtime[]>=getvar[mh_cache_watch_at]', 'CACHE_NATIVE_START',
        ),1)

# An exhausted currency search can finish early without a confirmed reward.
# If it collected nothing, keep the watchdog alive until the native fallback.
states['CACHE_FINISH'] = states['CACHE_FINISH'].replace(death,death+when(
    unpaid_reward+' && getvar[tm_cache_pickups]==0', 'CACHE_WATCH_WAIT',
),1)
states['CACHE_WATCH_WAIT'] = death + actions(
    stamp_reward, goto('CACHE_FINISH'),
    condition='Expr {getinventorycountbytemplatetype[1004101]>getvar[tm_doubloon_before]}',
) + when('getunixtime[]>=getvar[mh_cache_watch_at]','CACHE_NATIVE_START')

# Reuse the persistent nearby-chest setting snapshot so Stop, logout and death
# use the same cleanup as ordinary map combat. No Outdoor Hunt or map movement
# runs during the lease. Rynth chooses loot using the character's profile.
states['CACHE_NATIVE_START'] = death + actions(
    clear, nav_off, 'EmbedNav None {once}',
    expr('if[getpvar[mh_nearby_chests_held]==0,listcreate['
         'setpvar[mh_old_nearby_chests,ragetsetting[LootNearbyChests]],setpvar[mh_nearby_chests_held,1]]]'),
    setvar('mh_cache_fallback_done',1),
    setvar('mh_cache_fallback_before','getinventorycountbytemplatetype[1004101]'),
    setvar('mh_cache_trace_failure','`Event reward watchdog: yielding to native chest looting for 30 seconds. Busy state `+getbusystate[]+`, open container `+wobjectgetid[wobjectgetopencontainer[]]+`.`'),
    setvar('mh_status','`Trying Rynth Loot Nearby Chests`'),
    'SetOpt {EnableCombat} {True}', 'SetOpt {EnableLooting} {True}',
    expr('rasetsetting[LootNearbyChests,1]'), goto('CACHE_NATIVE_WAIT'),
)
states['CACHE_NATIVE_WAIT'] = death + actions(
    stamp_reward,
    setvar('mh_cache_trace_failure','`Native chest recovery observed a doubloon increase; resuming after five seconds.`'),
    condition='Expr {getvar[mh_reward_at]<0 && getinventorycountbytemplatetype[1004101]>getvar[mh_cache_fallback_before]}',
) + when('getvar[mh_reward_at]>=0 && '+reward_settled,'CACHE_NATIVE_END') + actions(
    expr('if[getvar[mh_reward_at]<0,setvar[mh_cache_trace_failure,`Native chest recovery timed out without a doubloon increase; continuing the map batch.`]]'),
    goto('CACHE_NATIVE_END'), condition='SecsInStateGE 30',
)
states['CACHE_NATIVE_END'] = death + actions(
    'SetOpt {EnableLooting} {False}', *restore_chests,
    setvar('mh_status','`Rechecking maps after cache recovery`'), goto('CACHE_FINISH'),
)
for name in ('Default','MAP_DEATH'):
    states[name] = insert_after(states[name], 'SetOpt {EnableLooting} {True}', *restore_chests)

reachable = set()
pending = ['Default']
while pending:
    name = pending.pop()
    if name in reachable:
        continue
    reachable.add(name)
    pending.extend(re.findall(r'SetState \{(\w+)\}', states[name]))
(root / 'metas/maphunt-app/MapHunt App.af').write_text(''.join(
    f'STATE: {{{name}}} ~~ {{\n{body}~~ }}\n\n' for name, body in states.items() if name in reachable
))
print(f'Built Treasure Hunter app resource with {len(reachable)} states.')

// Rebuild with node build.cjs. No network calls or writes outside this directory.
const fs=require('node:fs'),assert=require('node:assert/strict')
process.chdir(__dirname)
const read=f=>fs.readFileSync(f,'utf8'), write=(f,s)=>fs.writeFileSync(f,s+'\n')
const seq=[
 ['TownNetworkToJondorTorgren','Jondor Torgren',13.6,.7],
 ['GYBunkerToJawaqIbnJanath','Jawaq ibn Janath',-65.3,-42.3],
 ['JawaqToBlightRevenantPit','Blight Lictor pit'],
 ['BlightRevenantPitBacktoJawaq','Jawaq ibn Janath',-65.3,-42.3],
 ['TownNetworkToVieranaDuCanamorra','Vierana du Canamorra',-60,-87.8],
 ['TownNetworkToJondorTorgren','Return Tenets to Jondor',13.6,.7],
 ['JawaqToKousuTemo','Kousu Temo',-64.2,-44],
 ['KousuToBlightRatBunker','Large Blight Rat',-64,-44.2],
 ['LargeBlightRatToBlightRatChest','Blight Rat Chest'],
 ['BlightRatChestToKousu','Return to Kousu',-64.2,-44],
 ['TownNetworkToQurakhAlTaal','Qurakh al-Taal',-59.9,-87.9],
 ['KousuToCandrusSteadyHand','Candrus Steady-Hand',-65.8,-45.3],
 ['CandrusToBlightSpirits','Blight Spirits'],
 ['BlightSpiritsBackToCandrus','Return to Candrus',-65.8,-45.3],
 ['TownNetworkToJokuShunja','Joku Shunja',-60.1,-88]
]
assert.equal(read('source/RecallGraveyard.nav').trim().split(/\s+/).at(-1),'4128')
assert(read('source/RecallGraveyard.af').includes('{Call of the Mhoire Forge}'))
const pad=n=>String(n).padStart(2,'0')
const pos=l=>l.trim().split(/\s+/).slice(1,4).map(Number)
const coord=([x,y],n=3)=>Math.abs(y).toFixed(n)+(y<0?'S':'N')+' '+Math.abs(x).toFixed(n)+(x<0?'W':'E')
const dist=(a,b)=>240*Math.hypot(...a.map((v,i)=>v-b[i]))
fs.mkdirSync('routes',{recursive:true})
let rows=['Leg,Branch,Destination,Source,Start,End,Guide,Check,Nodes,Portals'],walk=[],navs=['']
for(const [i,[name,label,ns,ew]] of seq.entries()){
 const id=pad(i+1), original=read('source/'+name+'.af')
 assert.equal((original.match(/^NAV:/gm)||[]).length,1)
 const nodes=original.split(/\r?\n/).map(x=>x.trim()).filter(x=>/^(pnt|ptl) /.test(x))
 assert.equal(nodes.length,original.split(/^NAV:.*$/m)[1].split(/\r?\n/).filter(x=>x.trim()&&!x.startsWith('~~')).length)
 for(const [j,node] of nodes.entries()){
  assert(pos(node).every(Number.isFinite))
  if(node.startsWith('ptl ')){
   // The old exporter repeated the final NPC position in each portal node.
   // Use the approach for the current point, retaining the actual portal object coordinates.
   nodes[j]='ptl '+nodes[j-1].slice(4)+' '+node.split(/\s+/).slice(4).join(' ')
   const target=node.split(/\s+/).slice(4,7).map(Number)
   assert(dist(target,pos(nodes[j-1]))<12 && / 14 \{.+\}$/.test(node))
  }else if(j && nodes[j-1].startsWith('pnt '))assert(dist(pos(node),pos(nodes[j-1]))<100,name+' gap '+j)
 }
 const first=pos(nodes[0]),end=pos(nodes.at(-1)),guide=ns===undefined?'':coord([ew,ns],1)
 const result=!guide?'Route only':coord(end,1)===guide?'Match':'Review'
 assert.notEqual(result,'Review',name)
 const portals=nodes.filter(x=>x.startsWith('ptl ')).map(x=>x.split('{')[1].slice(0,-1))
 rows.push([id,i<6?'Radiant Blood':i<11?'Eldrytch Web':'Celestial Hand',label,name+'.af',coord(first),coord(end),guide,result,nodes.length,portals.join(' > ')].join(','))
 walk.push({first,end,nodes})
 const nav='NAV: nav'+(i+1)+' once ~~ {\n'+nodes.map(x=>'\t'+x).join('\n')+'\n~~ }'
 write('routes/'+id+'-'+name+'.af',nav)
 navs.push(nav)
}
assert.equal(new Set(seq.map(x=>x[0])).size,14)
for(const [a,b] of [[2,3],[3,4],[4,7],[7,8],[8,9],[9,10],[10,12],[12,13],[13,14]])assert(dist(walk[a-1].end,walk[b-1].first)<6,'join '+a+'-'+b)
write('route-index.csv',rows.join('\n'))
const head="Blight Lictor's Head",letter='Radiant Blood Letter of Introduction',book='Tenets of the Radiant Blood'
const items={Head:head,Letter:letter,Book:book}
write('LootProfiles/Radiant Investigation.utl',['UTL','1','1',head,'','0;1;1','0','(?i)^'+head+'$','1'].join('\n'))
const q=x=>'\x60'+x+'\x60',p=k=>'getpvar[IRB_'+k+']',set=(k,v)=>'setpvar[IRB_'+k+','+v+']'
const setting=(k,v)=>'vtsetsetting['+q('Enable'+k)+','+v+']'
const t='getunixtime[]',idle='getbusystate[]==0 && isportaling[]==0',player='wobjectgetplayer[]'
const toe='wobjectgetid['+player+']==1342178333',samm='wobjectgetid['+player+']==1342177480'
const loot=b=>setting('Looting',b),combat=b=>setting('Combat',b),nav=b=>setting('Navigation',b)
const clear=[nav(false),'/vt nav load [None]'],echo=x=>'echo['+q('[Investigation] '+x)+',1]'
const all=[],states=new Set(),edges=[]
const rule=(test,...act)=>[test,act.flat()]
const expr=x=>/^(Always|Death|SecsInStateGE |CellE |ChatMatch |NavEmpty)/.test(x)?x:'Expr {'+x+'}'
const after=n=>'SecsInStateGE '+n, go=s=>'>'+s
const fail=why=>[set('Error',q(why)),go('Recover')]
function state(name,...rules){
 assert(!states.has(name));states.add(name)
 if(!['Default','Recovery','Recover','Exit','Handoff','WrongActor','Fallback'].includes(name)){
   rules.unshift(rule('Death',...fail('Death in '+name)))
 }
 let out='STATE: {'+name+'} ~~ {'
 for(const [test,actions] of rules){
   out+='\n\tIF: '+(Array.isArray(test)?'All\n'+test.map(x=>'\t\t\t'+expr(x)).join('\n'):expr(test))+'\n\t\tDO: DoAll'
   for(const x of actions){
    if(x.startsWith('>'))edges.push([name,x.slice(1)])
    out+='\n\t\t\t\t'+(x.startsWith('>')?'SetState {'+x.slice(1)+'}':x.startsWith('/')?'Chat {'+x+'}':x.startsWith('@')?x.slice(1):'DoExpr {'+x+'}')
   }
 }
 all.push(out+'\n~~ }')
}
const inv=k=>'wobjectfindallinventorybynamerx['+q('^'+items[k]+'$')+']'
const added=k=>'listfilter['+inv(k)+','+q('listcontains['+p('Old'+k)+',$1]==0')+']'
const have=k=>'listcount['+added(k)+']>0'
const one=k=>'listgetitem['+added(k)+',0]'
const npc=name=>'wobjectfindnearestbynameandobjectclass[37,'+q('^'+name+'$')+']'
const near=(x,r)=>'getplayercoordinates[]!='+q('')+' && coordinatedistancewithz[getplayercoordinates[],'+q([x[1],x[0],x[2]].map(v=>v.toFixed(12)).join('|'))+']<='+r
const reach=o=>o+'!=0 && strlen[wobjectgetphysicscoordinates['+o+']]>0 && coordinatedistancewithz[getplayercoordinates[],wobjectgetphysicscoordinates['+o+']]<=5'
const chat=s=>'ChatMatch {^'+s+'}'
const take=k=>set('Checkpoint',q(k))
// VT reads distance in landblocks (240 yd). Never increase a shorter range.
const radius='vtgetsetting[AttackDistance]', saved=p('TravelRange')
const travel=['if['+radius+'>0.020834,'+set('TravelRange',radius)+']',
 'if['+radius+'>0.020834,vtsetsetting[AttackDistance,5]]']
const restore=['if[testpvar[IRB_TravelRange]==1 && '+saved+'>0.020834 && '+radius+'>0.02083 && '+radius+'<=0.020834,vtsetsetting[AttackDistance,'+saved+']]',
 set('TravelRange',0)]
state('Default',
 rule('('+samm+' && wobjectgetname['+player+']=='+q('Samm')+') || ('+toe+' && wobjectgetname['+player+']=='+q('Toe')+')',
 ...Object.keys(items).map(k=>set('Old'+k,inv(k))),set('Recovery',0),set('BookSent',0),set('Error',q('')),set('Done',0),set('Started',t),set('Checkpoint',q('Start')),
 clear,restore,combat(true),setting('Buffing',true),loot(false),set('ForgeID',0),go('CheckRecall')),
 rule('Always',go('WrongActor')))
state('WrongActor',rule('Always',echo('Samm or Toe only.'),setting('Meta',false)))
state('CheckRecall',rule('Always',
 set('Single','getisspellknown[4128]'),set('Listed','listcontains[getknownspells[],4128]'),
 set('KnownCount','listcount[getknownspells[]]'),'setvar[IRB_spellname,'+q('Call of the Mhoire Forge')+']',
 'setvar[IRB_matches,listfilter[getknownspells[],'+q('spellname[$1]==getvar[IRB_spellname]')+']]',
 go('ResolveRecall')))
state('ResolveRecall',
 rule('listcount[getvar[IRB_matches]]==1',set('ForgeID','listgetitem[getvar[IRB_matches],0]'),go('Preflight')),
 rule(p('Listed')+'==1 || '+p('Single')+'==1',set('ForgeID',4128),go('Preflight')),
 rule('Always',set('Error',q('Could not verify Graveyard recall in the current spellbook.')),go('Exit')))
state('Preflight',
 rule('rabuffsdue[899]==0',go('Begin')),rule('rabuffsdue[899]>0','/ra forcebuff',go('BuffWait')),
 rule(after(15),...fail('Buff status unavailable')))
state('BuffWait',rule([after(6),idle+' && rabuffsdue[899]==0'],go('Begin')),
 rule(after(240),'/ra cancelforcebuff',...fail('Rebuff timeout')))
state('Begin',rule('Always','/vt loot load Radiant Investigation.utl',go('Town01')))
function town(i){
 const id=pad(i),next='Route'+id
 state('Town'+id,rule('Always',clear,loot(false),take(id),set('Recall',0),go('Recall'+id)))
 state('Recall'+id,rule(['CellE 00070145','isportaling[]==0'],go(next)),
 rule(after(95),...fail('Town Network '+id)),
 rule(idle+' && '+t+'-'+p('Recall')+'>=30',set('Recall',t),'/tn'))
}
for(const i of [1,5,6])town(i)
function gear(name,next,stance){
 state(name,rule(samm,clear,'/mt combatstate magic',go(next)),rule('Always',clear,set('GearAt',t),'setpvar[DailyGear,0]',go(name+'Wait')))
 state(name+'Wait',rule(samm+' && getcombatstate[]=='+q('Magic'),go(next)),
 rule(toe+' && getpvar[DailyGear]==1',go(next)),
 rule(after(30),...fail('Equipment check '+name)),
 rule(samm+' && '+idle+' && '+t+'-'+p('GearAt')+'>=3',set('GearAt',t),'/mt combatstate magic'),
 rule(toe+' && '+idle+' && '+t+'-'+p('GearAt')+'>=2',go(stance)))
 state(stance,rule(toe+' && getpvar[DailyGear]==1',go(next)),rule(after(18),...fail('Gear helper '+name)),
 rule('getpvar[DailyGear]==0','setpvar[DailyGear,-1]','/lua start DailyGearCheck'))
}
gear('PrepareRecall','Forge','RecallGear')
gear('PrepareHunt','Route02','BowGear')
state('Forge',rule('Always',set('Recall',0),go('ForgeWait')))
state('ForgeWait',rule('isportaling[]==0 && '+near(walk[1].first,15),go('PrepareHunt')),
 rule(after(95),...fail('Forge landing unverified')),
 rule(idle+' && '+t+'-'+p('Recall')+'>=25',set('Recall',t),'actiontrycastbyidontarget['+p('ForgeID')+','+player+']'))

const j='Jondor Torgren',w='Jawaq ibn Janath',v='Vierana du Canamorra'
const ready={1:'TalkJondor',2:'TalkJawaq',3:'Hunt',4:'GiveHead',5:'GiveLetter',6:'GiveBook'}
const segments=[]
for(let i=1;i<=6;i++){
 const id=pad(i),leg=walk[i-1],target=ready[i]
 const parts=[[]]
 for(const node of leg.nodes){
  parts.at(-1).push(node)
  if(node.startsWith('ptl '))parts.push([])
 }
 assert.deepEqual(parts.flat(),leg.nodes)
 const base=segments.length+1
 for(const part of parts){
  assert(part[0].startsWith('pnt '))
  segments.push('NAV: nav'+(segments.length+1)+' once ~~ {\n'+part.map(x=>'\t'+x).join('\n')+'\n~~ }')
 }
 const loadPart=k=>'@EmbedNav nav'+(base+k)+' {IRB'+id+'part'+k+'}'
 const walking=k=>k===parts.length-1?'Walk'+id:'Portal'+id+'part'+k
 state('Route'+id,rule('Always',clear,i===3?restore:travel,combat(true),loot(i===3||i===4),take(id),set('Attempt',0),
  echo(id+' '+seq[i-1][1]),loadPart(0),nav(true),go(walking(0))))
 for(let k=0;k<parts.length-1;k++){
  const landing=pos(parts[k+1][0])
  assert(dist(landing,pos(parts[k].at(-1)))>100)
  state(walking(k),rule('isportaling[]==0 && '+near(landing,35),clear,loadPart(k+1),nav(true),go(walking(k+1))),
   rule(after(300),...fail('Portal landing '+id+' part '+k)))
 }
 const rules=[]
 if(i===3)rules.push(rule(have('Head'),clear,loot(false),go('Route04')))
 rules.push(rule([after(2),'isportaling[]==0 && '+near(leg.end,i===3?6:3)],clear,set('Attempt',0),go(target)))
 rules.push(rule([after(6),'NavEmpty','isportaling[]==0 && '+near(leg.end,10)],clear,set('Attempt',0),go(target)))
 rules.push(rule(after([2,4,5].includes(i)?600:190),...fail('Route '+id+' missed its destination')))
 state('Walk'+id,...rules)
}
const retry=idle+' && '+t+'-'+p('Attempt')+'>=6'
function talk(name,who,match,next){
 const o=npc(who)
 state(name,...(who===w?[rule(have('Head'),go('GiveHead'))]:[]),rule(chat(who+' tells you, .*'+match),go(next)),
 rule(chat(who+' tells you, .*(?:too recently|come back later|return to me in)'),echo('Server cooldown from '+who),go('Exit')),
 rule(after(55),...fail('No quest acknowledgement from '+who)),
 rule(retry+' && '+reach(o),set('Attempt',t),'actiontryuseitem['+o+']'))
}
talk('TalkJondor',j,'(?:simple scholar|trust of these scouts|written materials|If you have a manifesto that you would be willing to allow me to copy)','PrepareRecall')
talk('TalkJawaq',w,'(?:Arcanum scholar|Blight Lictor|[Ll]ictor)','Route03')
const corpse='wobjectfindnearestbynameandobjectclass[27,'+q('^Corpse of Blight Lictor$')+']'
state('Hunt',rule(have('Head'),clear,loot(false),go('Route04')),
 rule(after(360),...fail('No new Lictor head')),
 rule(retry+' && '+corpse+'!=0 && strlen[wobjectgetphysicscoordinates['+corpse+']]>0 && coordinatedistancewithz[getplayercoordinates[],wobjectgetphysicscoordinates['+corpse+']]<=25',
 set('Attempt',t),'actiontryuseitem['+corpse+']'))
for(const [k,who,result,next] of [['Head',w,'Letter','Town05'],['Letter',v,'Book','Town06'],['Book',j,null,'Complete']]){
 const o=npc(who),name='Give'+k
 const rules=result?[rule(have(result),go(next))]:[
  rule(chat(j+' gives you Tenets of the Radiant Blood[.]'),go(next)),
  rule(chat(j+' tells you, .*copied what I need'),go(next)),
  rule(chat(j+' is too busy to accept gifts'),set('BookSent',0),set('Attempt',t))]
 rules.push(rule(after(65),...fail('Unverified '+k+' exchange at '+who)))
 rules.push(rule(retry+' && '+p('BookSent')+'==0 && '+have(k)+' && '+reach(o),
 set('Attempt',t),...(result?[]:[set('BookSent',1)]),'actiontrygiveitem['+one(k)+','+o+']'))
 state(name,...rules)
}
state('Complete',rule('Always',set('Error',q('')),set('Done',1),echo('Jondor confirmed the Radiant Blood investigation.'),go('Exit')))
state('Recover',rule('Always',clear,restore,loot(false),combat(true),'/ra cancelforcebuff',go('Recovery')))
state('Recovery',rule(after(95),go('Exit')),
 rule([after(5),idle+' && getcharvital_current[1]>0'],go('Reconcile')))
state('Reconcile',
 rule(p('BookSent')+'==1',echo('Book already offered. No duplicate submission.'),go('Exit')),
 rule(p('Recovery')+'>=1',go('Exit')),
 rule(have('Book'),set('Recovery',1),go('Town06')),
 rule(have('Letter'),set('Recovery',1),go('Town05')),
 rule(have('Head'),set('Recovery',1),go('PrepareRecall')),
 rule('Always',set('Recovery',1),go('Preflight')))
state('Exit',rule('Always',clear,restore,combat(true),setting('Buffing',true),loot(false),'/vt loot load DWv_4_Mod25_Clean.utl',
 'echo['+q('[Investigation] Exit. ' )+'+'+p('Error')+',1]',go('Handoff')))
state('Handoff',rule(samm,'/ra settings loadchar Samm',setting('Meta',true),go('Fallback'),'/vt meta load MapHunt App'),rule(toe,'/ra settings loadchar Toe',setting('Meta',true),go('Fallback'),'/vt meta load MapHunt App'))
state('Fallback',rule(after(10),go('Handoff')))
for(const [a,b] of edges)assert(states.has(b),a+' -> '+b)
const seen=new Set(['Default'])
for(let i=0;i<states.size;i++)for(const [a,b] of edges)if(seen.has(a))seen.add(b)
assert.equal(seen.size,states.size)
const body=['~~ Investigating the Societies / Radiant Blood. Routes by FlyingRagnar, MIT. See source/LICENSE.',...all,...segments].join('\n')
write('MetaFiles/Investigating the Societies - Radiant Blood.af',body)
console.log(states.size+' states, '+edges.length+' edges; '+walk.slice(0,6).reduce((t,x)=>t+x.nodes.length,0)+' route nodes')

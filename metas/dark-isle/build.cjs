const fs=require('fs'),assert=require('assert/strict'),R=require('./decode.cjs')
process.chdir(__dirname)
const items={Mote:'Pyreal Mote',Sliver:'Pyreal Sliver',Nugget:'Pyreal Nugget',Bar:'Pyreal Bar',Stone:'Swamp Stone',Jewel:'Yellow Jewel',Gem:"Sezzherei's Lair(?: Portal Gem)?",Market:'Stamped Marketplace Gem',Token:'Watcher Token',Radiant:'Radiant Shard',Dazzling:'Dazzling Shard',Brilliant:'Brilliant Shard',Water:'Watery Token',Key:'Locked Gate Key'}
const q=x=>'\x60'+x+'\x60',p=k=>'getpvar[DIF_'+k+']',set=(k,v)=>'setpvar[DIF_'+k+','+v+']'
const setting=(k,v)=>'vtsetsetting['+q('Enable'+k)+','+v+']'
const t='getunixtime[]',idle='getbusystate[]==0 && isportaling[]==0',player='wobjectgetplayer[]'
const toe='wobjectgetid['+player+']==1342178333',samm='wobjectgetid['+player+']==1342177480'
const loot=b=>setting('Looting',b),combat=b=>setting('Combat',b),nav=b=>setting('Navigation',b)
const clear=[nav(false),'/vt nav load [None]'],echo=x=>'echo['+q('[Dark Isle] '+x)+',1]'
const all=[],states=new Set(),edges=[]
const rule=(test,...act)=>[test,act.flat()]
const expr=x=>/^(Always|Death|P?SecsInStateGE |CellE |ChatMatch |NavEmpty)/.test(x)?x:'Expr {'+x+'}'
// Same-state transitions rearm latched rules. The persistent clock still bounds the entire visit.
const after=n=>'PSecsInStateGE '+n, go=s=>'>'+s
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
const undoTravel=['if[testpvar[DIF_TravelRange]==1 && '+saved+'>0.020834 && '+radius+'>0.02083 && '+radius+'<=0.020834,vtsetsetting[AttackDistance,'+saved+']]',
 set('TravelRange',0)]

const lootRadius='vtgetsetting[CorpseApproachRange]'
const undoFarm=[
 'if[testpvar[DIF_PatrolLoot]==1 && '+p('PatrolLoot')+'>=0 && '+lootRadius+'==0.25,vtsetsetting[CorpseApproachRange,'+p('PatrolLoot')+']]',
 set('PatrolLoot',-1),
 'if[testpvar[DIF_PatrolAttack]==1 && '+p('PatrolAttack')+'>0.125 && '+radius+'==0.125,vtsetsetting[AttackDistance,'+p('PatrolAttack')+']]',
 set('PatrolAttack',0)]
const restore=[...undoFarm,...undoTravel]
const patrol=[...undoTravel,
 'if['+lootRadius+'<0.25,'+set('PatrolLoot',lootRadius)+']',
 'if['+lootRadius+'<0.25,vtsetsetting[CorpseApproachRange,60]]',
 'if['+radius+'>0.125,'+set('PatrolAttack',radius)+']',
 'if['+radius+'>0.125,vtsetsetting[AttackDistance,30]]']
const navs=[],index=[],count=k=>'getitemcountininventorybynamerx['+q('^'+items[k]+'$')+']',has=k=>count(k)+'>0',lack=k=>count(k)+'==0',first=k=>'listgetitem['+inv(k)+',0]'
const actor='(('+samm+' && wobjectgetname['+player+']=='+q('Samm')+') || ('+toe+' && wobjectgetname['+player+']=='+q('Toe')+'))'
const ready='isportaling[]==0 && getcharvital_current[1]>0',due=(s=6)=>idle+' && '+t+'-'+p('Try')+'>='+s
const attempt=set('Try',t),reset=set('Try',0),end=(msg)=>[set('Error',q(msg)),echo(msg),go('Exit')]
const delay=(n,why)=>rule(after(n),...fail(why)),again=(s,c,act,n)=>rule(due(n)+' && '+c,attempt,act,go(s))
const pos=v=>v.map(x=>Number(x).toFixed(10)).join(' '),at=(v,d=6)=>ready+' && '+near(v,d)
const obj=(name,c=37)=>'wobjectfindnearestbynameandobjectclass['+c+','+q('^'+name+'$')+']',use=o=>'actiontryuseitem['+o+']',close=(o,d=8)=>reach(o).replace('<=5','<='+d)
const step=(n,l)=>[set('Stage',n),echo(l)],fresh=['Radiant','Dazzling','Brilliant','Key','Water']
const point=p=>({p,k:0,a:[]}),get=(n,l=0,h)=>R[n].slice(l,h),only=v=>v.filter(x=>!x.k),rev=v=>only(v).reverse()
function split(v){
 let a=[],out=[]
 for(const {k,p:v0,a:data} of v){
  if(k===0||k===8)a.push({p:v0,line:'pnt '+pos(v0)})
  if(k===6){
   const target=data.slice(3).map(Number)
   if(!a.length)a.push({p:target,line:'pnt '+pos(target)})
   const last=a.at(-1).p
   assert(Math.hypot(...last.map((x,i)=>x-target[i]))<0.24,'portal approach '+data[0])
   a.push({p:last,line:'ptl '+pos(last)+' '+pos(target)+' 14 {'+data[0]+'}',portal:data[0]})
   out.push(a);a=[]
  }
  if(k===4&&/^\/mt (?:s?jumpw \d+|face \d+|use (?:door|Candle))$/i.test(data[0])){
   assert(a.length,data[0]);const z=a.at(-1).p
   a.push({p:z,line:'cht '+pos(z)+' {'+data[0]+'}'},{p:z,line:'pau '+pos(z)+' 2000'})
  }
 }
 if(a.length)out.push(a)
 return out
}
const gate=[-4.42,-87.62,0.83332]
function path(name,v,next,opt={}){
 const chunks=split(v);assert(chunks.length,name)
 for(let j=0;j<chunks.length;j++){
  const nodes=chunks[j],last=nodes.at(-1),s=j?name+'P'+j:name,w='Walk'+s,id='nav'+(navs.length+1)
  const target=chunks[j+1]?.[0].p||opt.landing
  const dest=chunks[j+1]?name+'P'+(j+1):next
  let arrived=last.portal?(chunks[j+1]?at(target,110):opt.arrive||at(target,90)):opt.arrive||at(last.p,opt.radius||5)
  if(last.portal)assert(target||opt.arrive)
  for(let i=1;i<nodes.length;i++)assert(Math.hypot(...nodes[i].p.map((x,d)=>x-nodes[i-1].p[d]))<1.55,s+' gap '+i)
  navs.push('NAV: '+id+' once ~~ {\n'+nodes.map(x=>'\t'+x.line).join('\n')+'\n~~ }')
  index.push([id,s,nodes.length,last.portal||'walk',...last.p.map(x=>x.toFixed(4)),dest].join(','))
  const hunt=!!opt.farm
  state(s,rule('Always',clear,/^(StoneEdge|StoneJoin|Stones|Jewels|JewelJoin)/.test(s)?patrol:opt.farm?restore:travel,combat(hunt),loot(hunt),take(s),reset,
    '@EmbedNav '+id+' {DI'+navs.length+'}',nav(true),go(w)))
  const early=opt.early||[]
  state(w,...early,rule([after(1),arrived],clear,reset,go(dest)),delay(opt.timeout||Math.max(300,nodes.length*12),s+' travel deadline'))
 }
}

function town(s,dest){
 state(s,rule('Always',clear,combat(false),restore,loot(false),reset,go(s+'Wait')))
 state(s+'Wait',rule(['CellE 00070145',ready],go(dest)),delay(130,'Town Network recall'),again(s+'Wait','1==1','/tn',30))
}
const prompt=(s,text,test,dest)=>state(s,rule(test,reset,go(dest)),rule('Always',clear,restore,combat(true),echo(text+' Continuing automatically when ready.')))
const keep='Dark Isle Quest.utl'
const lootRx='^(?:'+['Mote','Sliver','Nugget','Bar','Stone','Jewel','Gem','Key'].map(k=>items[k]).join('|')+')$'
fs.writeFileSync('LootProfiles/'+keep,['UTL','1','1','Dark Isle objectives','','0;1;1','0','(?i)'+lootRx,'1',''].join('\n'))
state('Default',rule(actor,clear,restore,set('Error',q('')),set('Retries',0),reset,combat(true),setting('Buffing',true),loot(false),go('Start')),rule('Always',go('WrongActor')))
state('WrongActor',rule('Always',echo('Only Samm or Toe.'),setting('Meta',false)))
state('Start',rule(p('Done')+'==1',echo('Previous Gateway landing recorded.'),go('Exit')),
 rule('Always',...fresh.map(k=>'if[testpvar[DIF_Old'+k+']==0,'+set('Old'+k,inv(k))+']'),'/vt loot load '+keep,go('Buff')))
state('Buff',rule('rabuffsdue[899]==0',go('Resume')),rule('rabuffsdue[899]>0','/ra forcebuff',go('BuffWait')),delay(20,'Buff read'))
state('BuffWait',rule([after(6),idle+' && rabuffsdue[899]==0'],go('Resume')),rule(after(240),'/ra cancelforcebuff',...fail('Buff timeout')))
state('Resume',rule(at(R.DeepMukkirNest[0].p,12)+' && '+p('Lanaith')+'==1',go('Nest')),rule(at(gate,30)+' && '+p('Gates')+'==1',go('GatePlan')),rule(at(R.NavToDevastatedWatcher[0].p,95)+' && '+has('Token'),go('Beach')),rule(at(R.CaulRoute27[0].p,90)+' && '+lack('Gem')+' && '+p('Stage')+'==1',go('CaulStart')),rule(p('Lanaith')+'==1',go('ToNest')),rule(p('Viss')+'==1',go('ToLanaith')),
 rule(have('Water'),go('WaterReturn')),rule(p('Gates')+'==1',go('ToGates')),
 rule('Always',...step(1,'1/3 Gathering Vissidal materials.'),go('Prep')))
state('Prep',rule('Always',clear,restore,loot(false),reset,go('Materials')))
state('Materials',rule('Always',echo("Mote farming skipped. Checking Swamp Stone, Yellow Jewel and Sezzherei's Lair.")),rule(lack('Stone'),go('StonePlan')),rule(lack('Jewel'),go('JewelPlan')),rule(lack('Gem'),go('NeedCaul')),rule(lack('Bar'),go('BarTown')),rule('Always',go('Gateway')))
town('BarTown','BarSupply')
prompt('BarSupply','Move one Pyreal Bar from your mule to your main pack.',''+has('Bar'),'Prep')
// Explicit /vt setmetastate entry only. No preference persists across runs.
state('FarmMotes',rule(actor,clear,reset,go('Craft')),rule('Always',go('WrongActor')))
function farm(name,v,k,stop=has(k)){
 const finish=rule(stop,clear,restore,loot(false),go(k==='Mote'?'Craft':'Prep'))
 const opts={early:[finish],farm:true,timeout:2400}
 path(name,v,name+'Back',opts)
 path(name+'Back',rev(v),name,opts)
}
const parts=['Nugget','Sliver','Mote'],pair=k=>'listcount['+inv(k)+']>=2'
state('Craft',rule(has('Bar'),go('Prep')),delay(120,'Mote combining failed'),
 ...parts.map(k=>again('Craft',pair(k),'actiontryapplyitem['+first(k)+',listgetitem['+inv(k)+',1]]',3)),
 rule(parts.map(k=>'listcount['+inv(k)+']<2').join(' && '),go('ToMotes')))
town('ToMotes','Metos')
path('Metos',get('NavToTufaMetos',15),'Motes',{landing:R.HallsofMetos[0].p})
farm('Motes',R.HallsofMetos,'Mote','('+has('Bar')+' || '+parts.map((k,i)=>count(k)+'*'+[4,2,1][i]).join('+')+'>=8)')
// Freehold route numbers below are one-based. Preserve recorded turns during transit.
// Rejoin only near recorded approaches. No blind jump from the Freehold drop to the swamp.
const trail=R.FreeholdOutside
assert(trail.length===504 && trail.every(v=>v.k===0))
const stoneFound=rule(has('Stone'),clear,restore,loot(false),go('Prep'))
const approach=[1,40,65,85,95,105,115,125,135,145]
const local=[rule(at(trail[149].p,28),go('Stones')),rule(at(trail[195].p,28),go('StonesBack'))]
for(let j=0;j<approach.length-1;j++){
 const a=approach[j],b=approach[j+1],name='StoneRun'+a
 path(name,trail.slice(a-1,b),b===145?'StoneEdge':'StoneRun'+b,{early:[stoneFound],timeout:600})
 if(a>=85)local.unshift(rule(at(trail[a-1].p,62),go(name)))
}
const rejoin=[]
for(const n of [156,166,176,186,193]){
 const link='StoneJoin'+n
 rejoin.push(rule(at(trail[n-1].p,50),go(link)))
 path(link,trail.slice(n-1,196),'StonesBack',{farm:true,early:[stoneFound],timeout:1200})
}
state('StonePlan',stoneFound,rule(at(trail[144].p,28),go('StoneEdge')),...rejoin,...local,rule('Always',go('ToStone')))
town('ToStone','Freehold')
path('Freehold',get('NavToFreehold',5),'StoneRun1',{arrive:at(trail[0].p,450)})
path('StoneEdge',trail.slice(144,150),'Stones',{farm:true,early:[stoneFound]})
farm('Stones',trail.slice(149,196),'Stone')
const jewels=JSON.parse(fs.readFileSync('routes/JewelCircuit.json','utf8')).map(point),jewelFound=rule(has('Jewel'),clear,restore,loot(false),go('Prep'))
const entry=[]
assert.equal(jewels.length,52)
const anchors=Array.from({length:26},(_,i)=>i*2)
jewels.push(jewels[0])
const legs=[0,12,26,38,52],legName=n=>n%52===0?'Jewels':'Jewels'+n
const jewelGap=(a,b)=>240*Math.hypot(...a.map((v,i)=>v-b[i]))
for(const {p:v} of R.YellowJewelFarm)assert(anchors.some(n=>jewelGap(v,jewels[n].p)<50),'old patrol rejoin')

for(let i=1;i<jewels.length;i++)for(let t=0;t<=100;t++){
 const v=jewels[i].p.map((x,j)=>x+(jewels[i-1].p[j]-x)*t/100)
 assert(anchors.some(n=>240*Math.hypot(...v.map((x,j)=>x-jewels[n].p[j]))<50),"jewel join gap "+i)
}
for(const n of anchors){
 const end=legs.find(k=>k>n),dest=legs.includes(n)?legName(n):'JewelJoin'+n
 entry.push(rule(at(jewels[n].p,50),go(dest)))
 const segment=jewels.slice(n,end+1)
 assert(segment.slice(0,-1).every(v=>jewelGap(v.p,jewels[end].p)>10),'premature arrival '+n)
 path(dest,segment,legName(end),{farm:true,early:[jewelFound],timeout:1200})
}
state('JewelPlan',jewelFound,...entry,rule('Always',go('ToJewel')))
town('ToJewel','Yellow')
path('Yellow',get('YellowCrystal',15),'Jewels')

// DreamWeave routes are deliberately separate from Almar's paid Candeth transfer.
const caulDrop=at(R.CaulRoute27[0].p,105),beachDrop=at(R.NavToDevastatedWatcher[0].p,110)
function recording(file,expected){
 const l=fs.readFileSync('routes/'+file+'.nav','utf8').trim().split(/\r?\n/)
 assert.equal(l[0],'uTank2 NAV 1.2')
 const records=[]
 for(let i=3;i<l.length;){
  const k=+l[i++],p=l.slice(i,i+3).map(Number);i+=4
  assert([0,6].includes(k)&&p.length===3&&p.every(Number.isFinite),'review non-walk node '+k)
  const a=k===6?l.slice(i,i+=6):[]
  if(k===6)assert(a[1]==='14'&&a[2].toLowerCase()==='false'&&a.slice(3).map(Number).every(Number.isFinite))
  records.push({k,p,a})
 }
 assert.equal(records.length,+l[2])
 assert.deepEqual(records.filter(x=>x.k===6).map(x=>x.a[0]),expected)
 return records
}
const caulNav=recording('Marketplace-Caul',['Abandoned Mine','Singularity Caul'])
const gap=(a,b)=>240*Math.hypot(...a.map((v,j)=>v-b[j]))
assert(gap(caulNav.at(-1).p,R.CaulRoute27[0].p)<10)
const landed=(block,v,r)=>'getplayerlandblock[]=='+(block*65536)+' && '+at(v,r)
const market=landed(0x01f5,caulNav[0].p,26),mine=landed(0x01c9,caulNav[6].p,25)
function marketStart(name,next){
 const wait=name+'Supply',cast=name+'Cast'
 state(name,rule(market,go(next)),rule(lack('Market'),go(wait)),rule('Always',reset,go(cast)))
 state(wait,rule(market,go(next)),rule(has('Market'),reset,go(cast)),rule('Always',clear,restore,combat(true),echo('Put a Stamped Marketplace Gem in your main pack. I will continue when it appears.')))
 state(cast,rule(market,reset,go(next)),rule(after(105),...fail('Marketplace landing not confirmed')),
  rule([after(12),lack('Market')+' && '+idle],go(wait)),
  rule([after(4),due(25)+' && '+has('Market')+' && getplayerlandblock[]==458752'],attempt,use(first('Market')),go(cast)))
}
state('NeedCaul',rule(has('Gem'),go('Prep')),rule(caulDrop,go('CaulStart')),rule(mine,go('MineToCaul')),rule(market,go('MarketToMine')),rule('Always',go('ToCaul')))
town('ToCaul','CaulLink')
marketStart('CaulLink','MarketToMine')
path('MarketToMine',caulNav.slice(0,6),'MineToCaul',{arrive:mine})
path('MineToCaul',caulNav.slice(6,-1),'CaulStart',{arrive:landed(0x0904,caulNav.at(-1).p,30)})
path('CaulStart',R.CaulRoute27,'Fallen',{early:[rule(has('Gem'),clear,go('Prep'))]})
farm('Fallen',R.CaulRoute28,'Gem')

const give=(k,o,handle=first(k))=>'actiontrygiveitem['+handle+','+o+']'
const npcUse=(s,n,d=12)=>again(s,close(npc(n),d),use(npc(n)))
const accepted=(n,k)=>chat('You give '+n+' '+items[k]+'[.]')
const gateway=obj('Gateway',14),inGates=at(gate,38)
state('Gateway',rule('Always',...step(2,'2/3 Gateway to the Deep.'),go('TokenCheck')))
state('TokenCheck',rule(has('Token')+' && '+beachDrop,go('Beach')),rule(has('Token')+' && '+market,go('AerlintheMarket')),rule(has('Token')+' && '+mine,go('MineToAerlinthe')),rule(has('Token'),go('ToAerlinthe')),rule('Always',go('ToAyan')))
town('ToAyan','Ayan')
path('Ayan',[...get('NavToAyan1',15),...R.NavToAyan2],'Shuthoth',{radius:9})
state('Shuthoth',rule(has('Token'),go('ToAerlinthe')),delay(90,'Watcher Token'),npcUse('Shuthoth','Shuthoth'))
town('ToAerlinthe','AerlintheLink')
const aer=recording('Marketplace-Aerlinthe',['Abandoned Mine','Aerlinthe Island Portal'])
const branch=aer.findIndex(x=>x.k===6)+1
assert(gap(aer[0].p,caulNav[0].p)<5 && gap(aer[branch].p,caulNav[6].p)<5)
assert(gap(aer.at(-1).p,R.NavToDevastatedWatcher[0].p)<6)
marketStart('AerlintheLink','AerlintheMarket')
path('AerlintheMarket',aer.slice(0,branch),'MineToAerlinthe',{arrive:mine})
path('MineToAerlinthe',aer.slice(branch,-1),'Beach',{arrive:landed(0xbae8,aer.at(-1).p,35)})
path('Beach',get('NavToDevastatedWatcher',0,22),'Devastated')
const watch=npc('Devastated Watcher')
state('Devastated',rule(at(R.DevastatedFalatacotTemple[0].p,55),go('Temple')),delay(100,'Temple landing'),
 again('Devastated',has('Token')+' && '+close(watch,14),give('Token',watch)),
 again('Devastated',lack('Token')+' && '+close(watch,14),use(watch)))
path('Temple',R.DevastatedFalatacotTemple,'GatePlan',{landing:gate})
town('ToGates','Shortcut')
path('Shortcut',get('NavToGatekeepers',15),'GatePlan',{landing:gate})
const trials=[['Shemza','Jewel','Radiant','Route4'],['Lurza','Gem','Dazzling','Route6'],['Dmesne','Bar','Brilliant','Route8'],['Rhujun','Stone',null,null]]
const gatePos=n=>R.Gatekeepers.find(x=>x.a[0]===n).a.slice(3).map(Number)
state('GatePlan',rule(p('Trial')+'>=4',go('ApproachRhujun')),rule(have('Brilliant'),go('ApproachRhujun')),
 rule(p('Trial')+'==3',go('ApproachDmesne')),rule(have('Dazzling'),go('ApproachDmesne')),
 rule(p('Trial')+'==2',go('ApproachLurza')),rule(have('Radiant'),go('ApproachLurza')),rule('Always',go('ApproachShemza')))
for(const [j,[n,k,result,exit]] of trials.entries()){
 const o=npc(n),prev=j?trials[j-1][2]:null,room=result?n+'Dungeon':'WaterGolems'
 const inside=at(R[room][0].p,32),dest=result?'Run'+n:'FlameStart'
 const approach='Approach'+n,s='Speak'+n,offer='Offer'+n,waiting='Wait'+n
 const target=gatePos(n),v=target.map((x,i)=>x*.80+gate[i]*.20)
 path(approach,[point(v)],s,{radius:5})
 const ok=[set('Gates',1),set('Trial',j+1),reset,go(offer)]
 state(s,rule(inside,go(dest)),rule(p('Trial')+'>='+ (j+1),go(offer)),
 ...(prev?[rule(accepted(n,prev),...ok),rule(chat(n+' tells you, .*(?:Long have we waited|There is a metal|There are those of wet skin)'),...ok),
 rule(p('Offered')+'=='+j+' && '+lack(prev),...ok),
 rule(due()+' && '+have(prev)+' && '+close(o,10),set('Offered',j),attempt,give(prev,o,one(prev)),go(s))]:
 [rule(chat('Shemza tells you, .*(?:altered your body|seek a boon|use our portal)'),...ok),npcUse(s,n)]),
 delay(90,'Unconfirmed dialogue '+n))
 state(offer,rule(inside,go(dest)),rule(lack(k)+' && '+p('Spent')+'!='+(j+1),go(waiting)),delay(100,'Offering '+n),
 rule(accepted(n,k),set('Spent',j+1),reset,go('Enter'+n)),
 rule(due()+' && '+has(k)+' && '+close(o,11),attempt,give(k,o),go('Enter'+n)))
 prompt(waiting,'Put '+(k==='Gem'?"Sezzherei’s Lair":items[k])+' in the main pack for '+n+'.',has(k),offer)
 state('Enter'+n,rule(inside,reset,go(dest)),delay(95,n+' landing'),
 rule(accepted(n,k),set('Spent',j+1),attempt,go('Enter'+n)),
 again('Enter'+n,has(k)+' && '+close(o,10)+' && '+p('Spent')+'!='+(j+1),give(k,o),9),
 again('Enter'+n,lack(k)+' && '+close(o,10),use(o),12))
 if(!result)continue
 const pickup='Pick'+result,back='Return'+result
 path(dest,R[room],pickup,{radius:7,early:[rule(have(result),clear,go(back))]})
 state(pickup,rule(have(result),go(back)),rule('Always',restore,combat(true)),
 delay(420,result+' shard not found'),again(pickup,idle,'/mt usel '+items[result]))
 path(back,R[exit],'GatePlan',{landing:gate,early:[rule(inGates,clear,go('GatePlan'))]})
}
for(const [name,mob,src,next,landing] of [['Flame','Water','WaterGolems','Mirror',R.AbandonedMinesMirror[0].p],['Water','Fire','WaterGuardianIsle','WaterReturn',R.Route11[0].p]]){
 const n=name+' Guardian',s=name+'Start',out=name+'Hunt',back=name+'Back',turn=name+'Turn',v=only(R[src])
 const arrived=rule(at(landing,60),clear,restore,reset,go(next))
 state(s,arrived,rule(chat(n+' tells you, .*'),attempt,go(name+'Brief')),delay(65,n+' dialogue'),npcUse(s,n,18))
 state(name+'Brief',arrived,rule(after(6),set('Pass',0),go(out)))
 path(out,v,back,{farm:true,early:[arrived],timeout:500})
 path(back,rev(v),turn,{farm:true,early:[arrived],timeout:500})
 state(turn,arrived,rule('Always',restore),rule(after(25),set('Pass',p('Pass')+'+1'),go(name+'More')),npcUse(turn,n,15))
 state(name+'More',arrived,rule(p('Pass')+'>=4',...fail(mob+' Golems')),rule('Always',go(out)))
}
path('Mirror',R.AbandonedMinesMirror,'BurLizk',{radius:9,early:[rule(at(R.WaterGuardianIsle[0].p,75),clear,go('WaterStart'))]})
state('BurLizk',rule(at(R.WaterGuardianIsle[0].p,75),go('WaterStart')),rule('Always',restore,combat(true)),delay(500,'Bur Lizk Gateway'),again('BurLizk',close(gateway,35),use(gateway)))
const deep=npc('Watcher of the Deep')
state('WaterReturn',rule(at(R.Route11[0].p,65),reset,go('FinalToken')),rule(have('Water'),go('ToWatcher')),delay(45,'Watery Token missing'))
town('ToWatcher','WatcherRun')
path('WatcherRun',get('NavToMukkirNestDI',15,57),'FinalToken',{radius:7})
state('FinalToken',rule(chat('.*[Tt]he isle of the deep is yours'),set('Viss',1),go('ToLanaith')),
 rule(after(100),...end('Watcher turn-in unconfirmed. No Dark Isle completion recorded.')),
 again('FinalToken',have('Water')+' && '+close(deep,40),give('Water',deep,one('Water')),10))
town('ToLanaith','Bandit')
path('Bandit',[...get('NavToDarkIsleNPC',15),...R.NavToDarkIsleNPC2],'Lanaith',{radius:7})
state('Lanaith',rule(chat('Lanaith tells you, .*(?:opened the path to the Dark Isle|located a nest of Mukkir)'),set('Lanaith',1),go('ToNest')),
 rule('Always',...step(3,'3/3 Dark Isle flagging.')),delay(90,'Lanaith acknowledgement'),npcUse('Lanaith','Lanaith'))
town('ToNest','NestTravel')
path('NestTravel',get('NavToMukkirNestDI',15),'Nest',{landing:R.DeepMukkirNest[0].p})
path('Nest',get('DeepMukkirNest',0,87),'Ward',{radius:7})
const corpse=obj('Corpse of Fanatical Mukkir Ward Guardian',27),door='wobjectfindnearestdoor[]'
state('Ward',rule(have('Key'),loot(false),go('DoorRun')),rule('Always',restore,combat(true),loot(true)),delay(600,'Guardian key missing'),again('Ward',close(corpse,28),use(corpse)))
path('DoorRun',get('DeepMukkirDoor',0,2),'Unlock')
const gateNear=close(door,10)+' && wobjectgetname['+door+']=='+q('Locked Gate')
const opened=()=>rule(gateNear+' && wobjectgetisdooropen['+door+']==1',go('Beyond'))
state('Unlock',opened(),delay(70,'Gate unavailable'),rule(due()+' && '+gateNear+' && '+have('Key'),attempt,'actiontryapplyitem['+one('Key')+','+door+']',go('Open')))
state('Open',opened(),delay(65,'Gate stayed shut'),again('Open',gateNear,use(door),3))
path('Beyond',[...get('DeepMukkirDoor',8),...R.DeepMukkirNest2],'Spire',{radius:8})
const island=ready+' && coordinategetns[getplayercoordinates[]]>=83 && coordinategetns[getplayercoordinates[]]<=98 && coordinategetwe[getplayercoordinates[]]>=49 && coordinategetwe[getplayercoordinates[]]<=64'
state('Spire',rule('Always',restore,combat(true)),delay(540,'Spire Gateway missing'),
 rule(due()+' && '+close(gateway,35),attempt,use(gateway),go('Landing')))
state('Landing',rule([after(5),island],set('Done',1),set('Error',q('')),echo('Gateway landed in Dark Isle area. Verify access flag on DreamWeave.'),go('Exit')),
 rule(after(95),...end('Gateway landing unverified. Check location.')),again('Landing',close(gateway,35),use(gateway)))
state('Recover',rule('Always',clear,restore,loot(false),combat(true),'/ra cancelforcebuff','echo['+q('[Dark Isle] Recovery: ')+'+'+p('Error')+',1]',go('Recovery')))
state('Recovery',rule(after(120),go('Exit')),rule([after(7),ready+' && '+idle],go('Recheck')))
state('Recheck',rule(p('Retries')+'>=1',go('Exit')),rule('Always',set('Retries',1),reset,go('Buff')))
state('Exit',rule('Always',clear,restore,combat(true),loot(false),'/vt loot load DWv_4_Mod25_Clean.utl','echo['+q('[Dark Isle] End. ')+'+'+p('Error')+',1]',setting('Meta',false)))
for(const [from,to] of edges)assert(states.has(to),from+' -> '+to)
const seen=new Set(['Default','FarmMotes'])
for(let i=0;i<states.size;i++)for(const [a,b] of edges)if(seen.has(a))seen.add(b)
assert.deepEqual([...states].filter(x=>!seen.has(x)),[])
fs.writeFileSync('MetaFiles/Dark Isle Flagging.af',['~~ Three-stage DreamWeave trial. Adapted from Almar DarkIsleFlagging.met.',...all,...navs].join('\n')+'\n')
fs.writeFileSync('routes.csv',['Nav,State,Nodes,End,EW,NS,Z,Next',...index].join('\n')+'\n')
console.log(states.size,'states',navs.length,'segments',index.reduce((s,x)=>s+Number(x.split(',')[2]),0),'nodes')

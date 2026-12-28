const fs=require('node:fs'),assert=require('node:assert/strict')
process.chdir(__dirname)
const items={Key:'Slimy Key',Shard:'Corrupted Mana Shard',Writ:'Radiant Blood Initiate Armor Writ'}
const paths=[],pt=s=>s.split(/\s+/).slice(1,4).map(Number)
function route(name){
 const lines=fs.readFileSync('source/'+name+'.af','utf8').split(/^NAV:.*$/m)[1].split(/\r?\n/).map(x=>x.trim()).filter(x=>x&&!x.startsWith('~~'))
 for(const [j,line] of lines.entries()){
  assert(/^(pnt|ptl) /.test(line)&&pt(line).every(Number.isFinite))
  if(line.startsWith('ptl '))lines[j]='ptl '+lines[j-1].slice(4)+' '+line.split(/\s+/).slice(4).join(' ')
 }
 return lines
}
const za=route('TownNetworkToJondorTorgren'),saw=route('TownNetworkToCorruptedCatacombs')
const split=a=>a.findIndex(x=>x.startsWith('ptl '))+1
assert(split(za)&&split(saw))
paths.push(za.slice(0,split(za)),[za[split(za)],'pnt 0.6637 13.425 0.51669','pnt 0.65 13.32 0.51669','pnt 0.65 13.2 0.51669','pnt 0.67 13.08 0.51669','pnt 0.69 12.96 0.51669','pnt 0.70 12.87 0.51669','pnt 0.70 12.80 0.51669'],saw.slice(0,split(saw)),saw.slice(split(saw)),...['ToSlimyKey','ToLockedDoor','ToManaShard'].map(route))
assert.deepEqual(paths.flat().filter(x=>x.startsWith('ptl')).map(x=>x.split('{')[1]),['Portal to Zaikhal}','Sawato Portal}','Corrupted Catacombs}'])
const q=x=>'\x60'+x+'\x60',p=k=>'getpvar[RBI_'+k+']',set=(k,v)=>'setpvar[RBI_'+k+','+v+']'
const setting=(k,v)=>'vtsetsetting['+q('Enable'+k)+','+v+']'
const t='getunixtime[]',idle='getbusystate[]==0 && isportaling[]==0',player='wobjectgetplayer[]'
const toe='wobjectgetid['+player+']==1342178333',samm='wobjectgetid['+player+']==1342177480'
const loot=b=>setting('Looting',b),combat=b=>setting('Combat',b),nav=b=>setting('Navigation',b)
const clear=[nav(false),'/vt nav load [None]'],echo=x=>'echo['+q('[Initiation] '+x)+',1]'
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
const restore=['if[testpvar[RBI_TravelRange]==1 && '+saved+'>0.020834 && '+radius+'>0.02083 && '+radius+'<=0.020834,vtsetsetting[AttackDistance,'+saved+']]',
 set('TravelRange',0)]
const A='Ayesha of the Radiant Blood',a=npc(A),door='wobjectfindnearestdoor[]'
const retry=idle+' && '+t+'-'+p('Attempt')+'>=6',attempt=set('Attempt',t)
const owns=k=>'listcontains['+inv(k)+','+p(k)+']==1'
const missing=k=>'listcontains['+inv(k)+','+p(k)+']==0'
const allowed=id=>id+' && wobjectgetname['+player+']=='+q(id===samm?'Samm':'Toe')
state('Default',rule('('+allowed(samm)+') || ('+allowed(toe)+')',clear,restore,set('Recovery',0),set('Attempt',0),set('Error',q('')),...Object.keys(items).map(k=>set('Old'+k,inv(k))),go('Check')),
 rule('Always',go('WrongActor')))
state('WrongActor',rule('Always',setting('Meta',false)))
state('Check',rule(p('Done')+'==1',echo('Already completed.'),go('Exit')),
 rule(p('Sent')+'==1 && '+missing('Shard'),echo('Prior submission unresolved. No duplicate.'),go('Exit')),
 rule('Always',combat(true),setting('Buffing',true),set('Sent',0),go('Buff')))
state('Buff',rule('rabuffsdue[899]==0',go('Plan')),rule('rabuffsdue[899]>0','/ra forcebuff',go('BuffWait')),rule(after(20),...fail('Buff check')))
state('BuffWait',rule([after(6),idle+' && rabuffsdue[899]==0'],go('Plan')),rule(after(240),...fail('Buff deadline')))
state('Plan',rule(owns('Shard'),go('TownA')),rule(have('Shard'),set('Shard',one('Shard')),go('TownA')),
 rule(p('Protected')+'==1 && '+t+'-'+p('FlagAt')+'<3600',go('TownC')),
 rule('Always',go('TownA')))
function start(n){return [clear,travel,take(n),set('Attempt',0),'@EmbedNav nav'+n+' {RBI0'+n+'}',nav(true),go('Walk'+n)]}
for(const [name,n] of [['A',1],['C',3]]){
 state('Town'+name,rule('Always',clear,set('Recall',0),go('Recall'+name)))
 state('Recall'+name,rule(['CellE 00070145','isportaling[]==0'],...start(n)),rule(after(100),...fail('Town Network')),rule(idle+' && '+t+'-'+p('Recall')+'>=30',set('Recall',t),'/tn'))
}
for(const n of [1,3,4]){
 const land=pt(paths[n][0])
 state('Walk'+n,rule('isportaling[]==0 && '+near(land,40),...start(n+1)),rule(after(n===4?900:120),...fail('Portal '+n)))
}
state('Walk2',rule('isportaling[]==0 && '+reach(a).replace('<=5','<=25'),clear,go('Contact')),
 rule(after(120),...fail('Ayesha approach')))
const protectedRule=()=>rule(chat(A+' tells you, .*carry the Corrupted Mana Shard safely'),set('Protected',1),set('FlagAt',t),go('TownC'))
state('Contact',protectedRule(),rule(owns('Shard')+' && '+reach(a),go('Give')),
 rule(missing('Shard')+' && '+reach(a),go('Flag')),
 rule(after(45),...fail('Ayesha out of reach')),
 rule(retry+' && '+reach(a).replace('<=5','<=25'),attempt,'actiontryuseitem['+a+']'))
state('Flag',rule(chat(A+' tells you, .*carry the Corrupted Mana Shard safely'),set('Protected',1),set('FlagAt',t),go('TownC')),
 rule(chat(A+' tells you, .*learn more about the Societies'),echo('Investigation prerequisite missing'),go('Exit')),
 rule(after(60),...fail('Protection unconfirmed')),
 rule(retry+' && '+reach(a),attempt,'actiontryuseitem['+a+']'))
for(const [n,next] of [[5,'Key'],[6,'Door'],[7,'Shard']]){
 state('Walk'+n,rule('isportaling[]==0 && '+near(pt(paths[n-1].at(-1)),4),clear,set('Attempt',0),go(next)),
 rule(after(n===7?50:600),...fail('Dungeon approach '+n)))
}
for(const k of ['Key','Shard']){
 const next=k==='Key'?start(6):[go('TownA')]
 state(k,rule(owns(k),...next),rule(have(k),set(k,one(k)),...next),
 rule(after(100),...fail(k+' missing')),rule(retry,attempt,'/mt usel '+items[k]))
}
const close=reach(door).replace('<=5','<=8')+' && wobjectgetname['+door+']=='+q('Locked Door')
state('Door',rule(close+' && wobjectgetisdooropen['+door+']==1',...start(7)),
 rule(after(75),...fail('Locked Door')),
 rule(retry+' && '+close+' && '+owns('Key'),attempt,set('Applied',1),'actiontryapplyitem['+p('Key')+','+door+']',go('Open')),
 rule(retry+' && '+close+' && '+missing('Key'),attempt,'actiontryuseitem['+door+']'))
state('Open',rule(close+' && wobjectgetisdooropen['+door+']==1',...start(7)),
 rule(after(45),...fail('Door did not open')),
 rule([after(10),retry+' && '+close+' && '+owns('Key')+' && '+p('Applied')+'==1'],attempt,set('Applied',2),'actiontryapplyitem['+p('Key')+','+door+']'),
 rule([after(2),idle+' && '+close+' && '+t+'-'+p('Attempt')+'>=7'],attempt,'actiontryuseitem['+door+']'))
state('Give',rule(chat(A+' tells you, .*Welcome to the Society of the Radiant Blood'),go('Complete')),
 rule(chat(A+' gives you Radiant Blood Initiate Armor Writ'),go('Complete')),rule(have('Writ'),go('Complete')),
 rule(chat(A+' is too busy to accept gifts'),set('Sent',0),attempt),
 rule(after(65),...fail('Shard exchange unverified')),
 rule(retry+' && '+owns('Shard')+' && '+reach(a)+' && '+p('Sent')+'==0',attempt,set('Sent',1),'actiontrygiveitem['+p('Shard')+','+a+']'))
state('Complete',rule('Always',set('Done',1),set('Error',q('')),echo('Radiant Blood membership confirmed.'),go('Exit')))
state('Recover',rule('Always',clear,restore,'/ra cancelforcebuff',go('Recovery')))
state('Recovery',rule(have('Writ'),go('Complete')),rule(after(100),go('Exit')),
 rule([after(6),idle+' && getcharvital_current[1]>0'],go('Retry')))
state('Retry',rule(p('Recovery')+'>=1',go('Exit')),rule('Always',set('Recovery',1),go('Check')))
state('Exit',rule('Always',clear,restore,combat(true),'echo['+q('[Initiation] Exit. ' )+'+'+p('Error')+',1]',go('Handoff')))
state('Handoff',rule('Always',go('Fallback'),'/vt meta load MapHunt App'))
state('Fallback',rule(after(10),go('Handoff')))
for(const [from,to] of edges)assert(states.has(to),from+' -> '+to)
const navs=paths.map((nodes,i)=>'NAV: nav'+(i+1)+' once ~~ {\n\t'+nodes.join('\n\t')+'\n~~ }')
fs.writeFileSync('MetaFiles/Radiant Blood Initiation.af',['~~ Radiant Blood Initiation. Routes adapted from FlyingRagnar (MIT).',...all,...navs].join('\n')+'\n')
console.log(paths.map(x=>x.length))

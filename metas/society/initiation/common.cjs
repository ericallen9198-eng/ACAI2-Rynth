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
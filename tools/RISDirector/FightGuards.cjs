const fs=require('fs'),path=require('path'),assert=require('assert')
const src=process.argv[2],dest=process.argv[3]
fs.mkdirSync(dest,{recursive:true})
const dmg={
FightMasterWait:'Apostate Nexus Master',
FightJailorOneWait:'Virindi Jailor',FightJailorTwoWait:'Virindi Jailor',FightJailorThreeWait:'Virindi Jailor',
FightKeeperWait:'Virindi Keeper',FightDravannWait:'Dravann',
Base:'Master Bloodstone',Sweep:'Master Bloodstone'
}
const obs=(name,cls=5)=>'wobjectfindnearestbynameandobjectclass['+cls+',`^'+name+'$`]'
const act=x=>'\t\t\t\tDoExpr {'+x+'}\n'
const rule=(x,y)=>'\tIF: Expr {'+x+'}\n\t\tDO: DoAll\n'+y
for(const f of fs.readdirSync(src).filter(n=>/^(?:Lugian Assault (?:Drift|Solo)|Bloodstone Factory (?:Drift|Solo)|(?:Nexus Crawl|Virindi Rescue) Solo(?: Fresh)?)\.af$/.test(n))){
 const raw=fs.readFileSync(path.join(src,f),'utf8'),text=raw.replaceAll('\r','')
 let count=0
 const lg=f.startsWith('Lugian'),blood=f.startsWith('Bloodstone'),vr=f.startsWith('Virindi')
 assert(!text.includes('LGA_CastHold')&&!text.includes(' && isportaling[]==0 && (wobjectfindnearestbynameandobjectclass[5,'),'use original snapshot as input')
 let modified=text.replace(/^STATE: \{(\w+)\} ~~ \{\n[\s\S]*?^~~ \}/gm,(part,state)=>{
  if(lg){
   const hold=act('setpvar[LGA_CastPeace,vtgetsetting[PeaceModeWhenIdle]]')+act('setpvar[LGA_CastCombat,vtgetsetting[EnableCombat]]')+act('setpvar[LGA_CastHold,1]')+act('vtsetsetting[PeaceModeWhenIdle,false]')+act('vtsetsetting[EnableCombat,false]')
   const reset=['vtsetsetting[PeaceModeWhenIdle,getpvar[LGA_CastPeace]]','vtsetsetting[EnableCombat,getpvar[LGA_CastCombat]]','setpvar[LGA_CastHold,0]'].map(act).join('')
   if(state==='Prepare')part=part.replace(/\tIF: Expr \{wobjectgetid/,rule('testpvar[LGA_CastHold]==0 || getpvar[LGA_CastHold]!=1',hold)+'\tIF: Expr {wobjectgetid')
   if(['Landed','Recover','Handoff','Default'].includes(state)){
    let place=part.indexOf('\tIF:')
    if(state==='Default')return part.replace('\t\tDO: DoAll\n',m=>m+['vtsetsetting[PeaceModeWhenIdle,getpvar[LGA_CastPeace]]','vtsetsetting[EnableCombat,getpvar[LGA_CastCombat]]','setpvar[LGA_CastHold,0]'].map(x=>act('if[testpvar[LGA_CastHold]==1 && getpvar[LGA_CastHold]==1,'+x+']')).join(''))
    assert(place>0)
    part=part.slice(0,place)+rule('testpvar[LGA_CastHold]==1 && getpvar[LGA_CastHold]==1',reset)+part.slice(place)
   }
   if(state==='Cast'){
     const retry=rule('wobjectgetid[wobjectgetplayer[]]==1342177480 && getbusystate[]==0 && isportaling[]==0 && getcombatstate[]!=`Magic` && getunixtime[]-getpvar[LGA_LastCast]>=3',act('setpvar[LGA_LastCast,getunixtime[]]')+act('setcombatstate[`magic`]'))+rule('wobjectgetid[wobjectgetplayer[]]==1342178333 && getbusystate[]==0 && isportaling[]==0 && (getcombatstate[]!=`Magic` || getpvar[DailyGear]!=1) && getunixtime[]-getpvar[LGA_LastCast]>=12',act('setpvar[DailyGear,0]')+'\t\t\t\tSetState {RecallGear}\n')
     part=part.replace('\tIF: All\n\t\t\tPSecsInStateGE 2',retry+'\tIF: All\n\t\t\tPSecsInStateGE 2')
     part=part.replace('getpvar[LGA_LastCast]>=30}', 'getpvar[LGA_LastCast]>=12 && getcombatstate[]==`Magic` && (wobjectgetid[wobjectgetplayer[]]!=1342178333 || getpvar[DailyGear]==1)}')
        .replace(act('actiontrycastbyidontarget[6150,wobjectgetplayer[]]'),x=>x+act('if[wobjectgetid[wobjectgetplayer[]]==1342178333,setpvar[DailyGear,0]]'))
     assert(part.includes('SetState {RecallGear}')&&part.includes('>=12 && getcombatstate[]==`Magic`'))
   }
  }
  const boss=dmg[state]??(state==='FightDriftWait'?(vr?'Drifted Dravann':'Drifted Apostate Nexus Master'):state==='Fight'?(lg?'Captain Keeson':'Master Bloodstone'):state==='DriftFight'?(lg?'Drifted Captain Keeson':'Drift Master Bloodstone'):null)
  if(!boss)return part
  if(state==='FightDriftWait'&&vr)part=part.replace(/\tIF: SecsInStateGE 900\n[\s\S]*?SetState \{AbortDaily\}\n/,'')
  if(lg&&state==='DriftFight')part=part.replace(/\tIF: Expr \{getunixtime\[\]-getpvar\[LGA_At\]>=1200 && wobjectgethealth[^\n]*\n[\s\S]*?(?=\tIF: )/,'')
  const clock=/\tIF: Expr \{getunixtime\[\]-getpvar\[(\w+)\]>=(150|420|540|600|900|1200|1500)\}\n/g
  let timers=[...part.matchAll(clock)].map(m=>m[1])
  if(!timers.length)throw Error(f+' '+state)
  let seen=obs(boss)+'!=0'
  if(state==='DriftFight'&&lg)seen+=' || '+obs('Drifted Lugian Guardian')+'!=0'
  const refresh=timers.map(t=>act('setpvar['+t+',getunixtime[]]')).join('')
  const hit='\tIF: ChatMatch {^(?:Critical hit! |Sneak Attack! )*You .+ '+boss+' for [1-9][0-9,]* points? (?:of .+ damage|with .+)[.!]?}\n\t\tDO: DoAll\n'+refresh
  let inserted=false
  part=part.replace(clock,(orig,t,limit)=>{
    count++
    const prefix=inserted?'':rule('getunixtime[]-getpvar['+timers.at(-1)+']>=30 && ('+seen+')',refresh)+hit
    inserted=true
    return prefix+orig.replace('}\n',()=> ' && isportaling[]==0 && ('+seen.replaceAll('!=0','==0').replaceAll(' || ',' && ')+')}\n')
  })
  return part
 })
 assert(count>0)
 assert(!modified.split('\n').some(l=>l.indexOf('IF:')>1))
 assert.equal((modified.match(/ && isportaling\[\]==0 && \(wobjectfindnearestbynameandobjectclass\[5,/g)||[]).length,count)
 assert.deepEqual(modified.match(/^STATE: .+$/gm),text.match(/^STATE: .+$/gm))
 assert.deepEqual(modified.match(/^\s*IF: Death/gm),text.match(/^\s*IF: Death/gm))
 assert.equal(modified.slice(modified.indexOf('NAV: ')),text.slice(text.indexOf('NAV: ')))
 assert(!modified.includes('Drift fight deadline.'))
 fs.writeFileSync(path.join(dest,f),raw.includes('\r\n')?modified.replaceAll('\n','\r\n'):modified)
 console.log(f,count)
}

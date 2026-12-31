// Apply to the pre-fix native Solo and Fresh files. No live client commands.
const fs=require("fs"),path=require("path"),assert=require("assert");
const [src,out]=process.argv.slice(2);
fs.mkdirSync(out,{recursive:true});
const action=x=>"\t\t\t\tDoExpr {"+x+"}\n";
const save=["setpvar[NXC_PitEscape,vtgetsetting[EscapeHazards]]","setpvar[NXC_PitPeace,vtgetsetting[PeaceModeWhenIdle]]","setpvar[NXC_PitActive,1]","vtsetsetting[EscapeHazards,false]","vtsetsetting[PeaceModeWhenIdle,false]","vtsetsetting[EnableCombat,false]"].map(action).join("");
const restore=["vtsetsetting[EscapeHazards,getpvar[NXC_PitEscape]]","vtsetsetting[PeaceModeWhenIdle,getpvar[NXC_PitPeace]]","vtsetsetting[EnableCombat,true]","setpvar[NXC_PitActive,0]"].map(action).join("");
for(const suffix of [""," Fresh"]){
 const file="Nexus Crawl Solo"+suffix+".af";
 const raw=fs.readFileSync(path.join(src,file),"utf8"),s=raw.replaceAll("\r\n","\n");
 assert(!s.includes("NXC_PitActive"));
 const a=s.indexOf("STATE: {UseGateway}"),b=s.indexOf("STATE: {UseGatewayAttempt}"),c=s.indexOf("STATE: {ToLever}");
 assert(a>0&&a<b&&b<c);
 const before=s.slice(0,a).replace("\tIF: Expr {testpvar[NXC_Loading]", "\tIF: Expr {testpvar[NXC_PitActive]==1 && getpvar[NXC_PitActive]==1}\n\t\tDO: DoAll\n"+restore+"\t\t\t\tSetState {Default}\n\tIF: Expr {testpvar[NXC_Loading]");
 const entry=s.slice(a,b).replace(action("vtsetsetting[`EnableCombat`,true]"),save);
 const body=s.slice(b,c).replace(/^\t{4}SetState \{(?:AbortDaily|ToLever)\}/gm,m=>restore+m).replace("IF: SecsInStateGE 4","IF: SecsInStateGE 2");
 assert(before.includes("NXC_PitActive"));assert(entry.includes(save));assert.equal(body.split(restore).length,8);
 assert(body.includes("actiontryuseitem")&&body.includes("SecsInStateGE 2"));
 const result=before+entry+body+s.slice(c);
 assert.deepEqual(result.match(/^STATE: .+$/gm),s.match(/^STATE: .+$/gm));
 fs.writeFileSync(path.join(out,file),raw.includes("\r\n")?result.replaceAll("\n","\r\n"):result);
 console.log(file,"7 gateway exits restored, startup recovery, unchanged states");
}

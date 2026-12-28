const fs=require('fs'),assert=require('assert/strict')
const source=fs.readFileSync(process.argv[2],'utf8').replace(/\r/g,'')
const routes={}
for(const m of source.matchAll(/^NAVDATA: (\S+) (\d+) ~~ \{\n([\s\S]*?)^~~ \}/gm)){
 const [name,n,raw]=m.slice(1),ls=raw.trimEnd().split('\n')
 if(!ls[0].includes('NAV'))continue
 let i=3,pts=[]
 for(let j=0;j<+ls[2];j++){
  let k=+ls[i++],p=ls.slice(i,i+3).map(Number);i+=4
  let size=({0:0,2:1,3:1,4:1,5:2,6:6,7:6,8:0,9:3})[k];assert(size!=null,name+' '+k)
  let a=ls.slice(i,i+=size)
  pts.push({k,p,a})
 }
 assert.equal(i,ls.length,name);routes[name]=pts
}
module.exports=routes
if(require.main===module)for(const [name,pts] of Object.entries(routes))console.log(name,pts.length,pts.map(({k,a},i)=>[0,3,8].includes(k)?'':i+':'+a[k==5?1:0]).filter(Boolean).join('|'))

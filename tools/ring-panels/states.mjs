// Puts the approved page's panels in a set of states, keeps a picture of each and writes the state down, so that
// tools/panel-preview.sh can draw the mod's panels in the same states beside them.
// Usage: PLAYWRIGHT=<folder of the playwright package> node states.mjs <design site folder> <folder of the approved copy> <output folder>
import{mkdirSync,writeFileSync}from'node:fs'
import{createRequire}from'node:module'
import{serve}from'./serve.mjs'
const[,,site,approved,out]=process.argv,{chromium}=createRequire(import.meta.url)(process.env.PLAYWRIGHT||'playwright');mkdirSync(out,{recursive:true})
const browser=await chromium.launch(),page=await browser.newPage({viewport:{width:1500,height:1300},deviceScaleFactor:2});const server=await serve(site,approved);await page.clock.install();await page.goto(server.at);for(let i=0;i<100&&!await page.evaluate(()=>!!window.bench);i++)await new Promise(ok=>setTimeout(ok,100))
const STATES={
 cold:()=>{},
 dark:(b,R)=>{b.s.energy=0;b.run(5)},
 cooling:(b,R)=>{const s=b.s;s.energy=R.capacity(s);b.run(1);R.toggleVacuum(s);R.togglePump(s,0);R.togglePump(s,1);b.run(700);for(let i=0;i<4;i++)R.toggleChiller(s,i);b.run(1500);s.lost.chillers[1]=true;R.toggleFuel(s);b.run(100)},
 climbing:(b,R)=>{const s=b.s;Object.assign(s,{ship:{...s.ship}});R.inPort(s);b.run(900);R.setField(s,.8);b.run(200)},
 tuning:(b,R)=>{document.getElementById('tuning').click();b.run(3)},
 settling:(b,R)=>{const s=b.s;for(let i=0;i<3;i++){R.turn(s,i,'size',s.lumps[i].size+.02);R.turn(s,i,'shift',s.lumps[i].shift+.12)}b.run(45)},
 stable:(b,R)=>{b.run(70);b.lids.light=true},
 economical:(b,R)=>{const s=b.s;s.safety=true;const no=R.light(s);if(no)throw Error(no);b.lids.light=false;s.lever=1;b.run(900)},
 end:(b,R)=>{const s=b.s;s.safety=false;b.lids.safety=true;s.lever=2;b.run(2400)},
 overheating:(b,R)=>{const s=b.s;R.hit.radiator(s,0);R.hit.radiator(s,1);b.run(9000);s.lost.pumps[1]=true;b.run(20)},
 light:(b,R)=>{const s=b.s;R.hit.repair(s);s.ship={...s.ship,dry:40};b.run(5)},
}
for(const[name,act]of Object.entries(STATES)){
 await page.evaluate(`(async()=>{const R=await import('/ring.js');bench.hold(false);const slow=()=>document.querySelector('[data-speed="1"]').click();slow();(${act})(bench,R);slow();bench.hold(true)})()`)
 await page.clock.runFor(2600)
 // until a lamp that flashes is on, if there is one
 for(let i=0,best=-1;i<60;i++){await page.clock.runFor(16);const v=await page.evaluate(()=>(bench.A.now['s774,208']||0)+(bench.B.now['s170,138']||0));if(i>30&&v>=best-.02)break;best=Math.max(best,v)}
 const got=await page.evaluate(async()=>{const R=await import('/ring.js'),s=bench.s,q=s.lost,w=R.coolers(s)
  const o={Mass:R.mass(s),He3:s.he3,Deuterium:s.he3*2/3,Room:s.room,Air:s.air,RoomCooling:R.roomCooling(s),CoolerKW:w.kW,CoolerDraw:w.draw,Radiators:[0,1].map(i=>i<s.fit.tiles.length),LostRadiators:q.radiators,Energy:s.energy,Capacity:R.capacity(s),BusLoad:R.load(s),LostPumps:q.pumps,LostChillers:q.chillers,
   Damage:[s.damage.coils,s.damage.banks,s.damage.metering],Bus:s.bus,Vacuum:s.vacuum,Fuel:s.fuel,Lit:s.lit,Building:s.building,Falling:s.falling,Starved:s.starved,Tripped:s.tripped,Hand:s.hand,Safety:s.safety,Pumps:s.pumps,Chillers:s.chillers,Going:s.going,Salt:s.salt,KPa:s.kPa,Kelvin:s.kelvin,Charge:s.charge,Field:s.field,Built:s.built,Settle:s.settle,Slower:s.slower,Rough:s.rough,Chilled:s.chilled,Lever:s.lever,
   Trim:s.trim.flatMap(t=>[t.size,t.shift]),Lumps:s.lumps.flatMap(t=>[t.size,t.shift]),Paper:s.paper,Trace:s.trace.flat(),Lids:[bench.lids.light,bench.lids.safety],HoursLeft:R.hoursLeft(s)??-1}
  return{o,a:bench.A.c.toDataURL(),b:bench.B.c.toDataURL()}})
 writeFileSync(`${out}/${name}.state`,Object.entries(got.o).map(([k,v])=>k+' '+[v].flat().map(x=>x===true?1:x===false?0:x).join(' ')).join('\n')+'\n')
 writeFileSync(`${out}/${name}-cooling-page.png`,Buffer.from(got.a.split(',')[1],'base64'));writeFileSync(`${out}/${name}-ring-page.png`,Buffer.from(got.b.split(',')[1],'base64'));console.log(name)
}
await browser.close();server.close()

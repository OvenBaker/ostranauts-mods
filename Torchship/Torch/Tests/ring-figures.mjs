// Runs the approved design page's own sums and prints the figures RingFigures.cs holds, for the model to be compared with.
//   node ring-figures.mjs <folder with ring.js and beamline.js> > RingFigures.cs
// The four stories are told again in RingModelTests.cs, step for step.
import{pathToFileURL}from'node:url'
import path from'node:path'
const R=await import(pathToFileURL(path.resolve(process.argv[2],'ring.js')))
const{ring}=R,seeded=n=>()=>{n=(n*1664525+1013904223)%4294967296;return n/4294967296}
const row=(t,s)=>[t,s.kPa,s.kelvin,s.salt,s.room,s.field,R.lumpy(s),R.jitter(s),s.trim.reduce((a,b)=>a+b.size+b.shift,0),R.chilling(s),s.chilled,s.energy,s.he3,s.damage.coils+1000*s.damage.banks+1e6*s.damage.metering,
 [s.bus,s.vacuum,s.fuel,s.lit,s.building,s.falling,s.starved,s.tripped,s.hand,...s.pumps,...s.chillers,R.stable(s),R.alarm(s)].reduce((a,b,i)=>a+(b?2**i:0),0),R.load(s),R.hoursLeft(s)??-1,R.minutesLeft(s)??-1,R.gees(s)]
const cool=(s,t)=>{if(t===0){R.toggleVacuum(s);R.togglePump(s,0);R.togglePump(s,1)}for(let i=0;i<4;i++)if(!s.chillers[i]&&!s.lost.chillers[i]&&s.vacuum)R.toggleChiller(s,i)}
export const stories=[
 {name:'AUTO, then the end of the lever, and a radiator lost',every:1500,last:60000,make:()=>{const s=R.create({random:seeded(7)});s.ship={...s.ship,dry:900};return s},act(s,t){cool(s,t);if(t===1300)R.setField(s,1);if(t===1500)R.toggleFuel(s);if(R.stable(s)&&!s.lit&&s.lever===0){if(R.light(s)===undefined){s.safety=false;s.lever=2}}if(t===24000)s.lost.radiators[0]=true}},
 {name:'by hand on worn coils at half the field lever, held by the safety, then both salt pumps lost',every:200,last:7000,make:()=>{const s=R.create({random:seeded(11),berth:true,ship:1});s.damage={coils:40,banks:10,metering:3};return s},act(s,t){if(t<6000)cool(s,t);if(t===1300)R.setField(s,.5);if(t===1400)R.toggleFuel(s);if(t===1500)for(const i of[0,1,2]){R.turn(s,i,'size',s.lumps[i].size+.02);R.turn(s,i,'shift',s.lumps[i].shift+.1)}if(R.stable(s)&&!s.lit&&t<3000&&R.light(s)===undefined)s.lever=1.6;if(t===6000){R.hit.pump(s);R.hit.pump(s)}}},
 {name:'two batteries, flat before the field had settled',every:200,last:6000,make:()=>R.create({random:seeded(3),supply:0}),act(s,t){cool(s,t);if(t===1300)R.setField(s,1)}},
 {name:'a steady field with nobody lighting it until the batteries are flat, then taken down and raised at a berth',every:500,last:30000,make:()=>{const s=R.create({random:seeded(5),supply:1});s.energy=60;return s},act(s,t){if(t<20000)cool(s,t);if(t===1300)R.setField(s,1);if(t===1320){s.lever=0;for(const i of[0,1,2]){R.turn(s,i,'size',s.lumps[i].size);R.turn(s,i,'shift',s.lumps[i].shift)}}if(t===20000){s.berth=true}if(t===20002){R.setField(s,0);s.hand=false}if(t>=20003){if(t===20003){R.toggleVacuum(s);R.togglePump(s,0);R.togglePump(s,1)}for(let i=0;i<4;i++)if(!s.chillers[i]&&s.vacuum)R.toggleChiller(s,i)}if(t===22000)R.setField(s,1)}},
]
const n=v=>Object.is(v,-0)?'0':String(v),out=['// Made by ring-figures.mjs from the approved design page\'s ring.js. Do not edit.','internal static class RingFigures','{','    // lever, coil set, MN, km/s, helium-3 kg/h, kW into the salt, pumps','    internal static readonly double[,] Settings =','    {']
for(const coils of[0,1])for(const l of[0,.4,.7,1,1.25,1.5,1.75,2]){const q=R.setting(l,!!coils);out.push(`        { ${[l,coils,q.thrust,q.exhaust,q.he3,q.loop,q.pumps].map(n).join(', ')} },`)}
out.push('    };','    // second, kPa, coils K, salt, room, field, bulges, jitter, knobs added up, refrigerators going, fuel line, kWh, helium-3, damage, what is on (bits), load kW, hours to the alarm, minutes to the loss, g','    internal static readonly double[][,] Stories =','    {')
for(const q of stories){const s=q.make();out.push(`        new double[,]   // ${q.name}`,'        {');for(let t=0;t<=q.last;t++){if(t%q.every===0)out.push(`            { ${row(t,s).map(n).join(', ')} },`);q.act(s,t);R.run(s,1)}out.push('        },')}
out.push('    };','}');console.log(out.join('\n'))

// Makes the pictures of the rail reactor's two panels from the approved drawing on the design site (bnw-kit.js), at two pixels to a
// panel unit: each panel with its moving parts off, then every moving part alone. pack.py lays them out for the mod.
// Usage: PLAYWRIGHT=<folder of the playwright package> node export.mjs <page address> <output folder>
//        python3 pack.py <output folder> <Torchship/res>
// The drawing and its two fonts (Roboto Condensed and Droid Sans Fallback, both under the Apache licence) stay on the design site.
import{mkdirSync,writeFileSync}from'node:fs'
import{createRequire}from'node:module'
const[,,address,out]=process.argv
if(!address||!out){console.error('usage: node export.mjs <page address> <output folder>');process.exit(2)}
const{chromium}=createRequire(import.meta.url)(process.env.PLAYWRIGHT||'playwright')
mkdirSync(out,{recursive:true})
const browser=await chromium.launch(),page=await browser.newPage()
page.on('pageerror',e=>{console.error(String(e));process.exitCode=1})
await page.goto(address)
const made=await page.evaluate(async()=>{
 const{loadFonts,Console,Storage}=await import('/bnw-kit.js');await loadFonts()
 const S=2,W=1211,H=616,c=document.createElement('canvas'),k=new Console(c,'');k.s=S
 const sheet=()=>{c.width=W*S;c.height=H*S;k.g.setTransform(S,0,0,S,0,0);k.hits=[]}
 // The drawing eases its moving parts from frame to frame: here each is put where it is wanted.
 let set={};k.ease=(id,to)=>set[id[0]]??to
 // Needles and the glass over a meter are laid over its face in the game.
 const g=k.g,stroke=g.stroke,fill=g.fill;let needles=true,glare=true,only=''
 g.stroke=function(...a){const needle=this.strokeStyle==='#15130f'||this.strokeStyle==='rgba(0, 0, 0, 0.2)'&&this.lineWidth===2;if(needle?!needles:only==='glare')return;stroke.apply(this,a)}
 g.fill=function(...a){const it=this.fillStyle==='rgba(255, 255, 255, 0.16)';if(it?!glare:only==='glare')return;fill.apply(this,a)}
 const list=[]
 // One moving part: what it draws, less the empty space about it. x and y are the point the mod places it by.
 const pic=(name,x,y,draw,{scale=S}={})=>{
  sheet();draw();const d=g.getImageData(0,0,c.width,c.height).data;let a=1e9,b=1e9,e=-1,f=-1
  for(let j=0;j<c.height;j++)for(let i=0;i<c.width;i++)if(d[(j*c.width+i)*4+3]>1){a=Math.min(a,i);b=Math.min(b,j);e=Math.max(e,i);f=Math.max(f,j)}
  const w=e-a+1,h=f-b+1,o=document.createElement('canvas'),q=scale/S;o.width=Math.ceil(w*q);o.height=Math.ceil(h*q);const og=o.getContext('2d');og.imageSmoothingQuality='high';og.drawImage(c,a,b,w,h,0,0,o.width,o.height)
  list.push({name,png:o.toDataURL(),x:a/S-x,y:H-(f+1)/S-y,w:w/S,h:h/S})}
 const back=(name,draw)=>{sheet();g.fillStyle='#0b0a0a';g.fillRect(0,0,W,H);draw();list.push({name,png:c.toDataURL(),back:true})}
 const box=(a,b,w,h)=>[[a,b],[a+w,b],[a+w,b+h],[a,b+h]],mid=k.Y(500),cx=978,R=46,oct=r=>Array.from({length:8},(_,i)=>{const a=(i+.5)*Math.PI/4;return[cx+Math.cos(a)*r,mid+Math.sin(a)*r]})
 const start=[['母线','PWR BUS'],['清压','PURGE'],['低温','CRYO'],['线圈','COILS'],['燃料','FUEL REG'],['充电','CHARGE'],['试射','TEST SHOT'],['靶丸','TARGET'],['发电机','MHD'],['点火','IGNITE']]
 const five=[[0,'0'],[.25,''],[.5,'50'],[.75,''],[1,'100']],vac=[[0,'VAC'],[.25,''],[.5,''],[.75,''],[1,'AIR']]
 const tiles=[['gen','发电','GENERATING','g',32,24,102,32],['rough','粗抽','ROUGHING','w',398,24,102,32],['turbine','涡旋','TURBINE','g',516,24,102,32],
  ...[['standby','待机','STANDBY','w'],['ready','就绪','READY','g'],['thrust','推力','THRUST','g'],['light','过轻','TOO LIGHT','r'],['rail','导轨','RAIL','y'],['crossing','跨越','CROSSING','r']].map(([n,z,q,c],i)=>[n,z,q,c,946+i%3*81,207-(i/3|0)*38,76,32])]
 const held=[['heldLight','过轻','TOO LIGHT'],['heldCooling','冷却','COOLING'],['heldRail','导轨','RAIL'],['heldCrossing','跨越','CROSSING']].map(([n,z,q],i)=>[n,z,q,'y',890+i%2*146,520-(i>>1)*56,136,42])
 const tile=([n,z,q,c,x,y,w,h],on)=>k.tile(z,q,c,on,x,y,w,h)
 const views=[['加速','SLUG'],['导轨','RAIL'],['性能','PERF'],['冷却','COOLING']]
 const once=lit=>k.key('单发','ONCE',58+6*88.5-27,251,()=>{},{w:54,h:50,lit}),view=(i,lit)=>k.key(...views[i],26,432-i*80,()=>{},{w:66,h:54,lit})
 const lamps=[[0,cx-22,mid-R-22],[1,cx+22,mid-R-22],[2,cx-22,mid+R+16],[3,cx+22,mid+R+16],[4,cx+R+32,mid-34]]
 const breech=on=>k.lens(box(66,mid-7,54,14),'w',on),target=on=>k.lens(box(cx+R+39,mid-7,34,14),'w',on),mhd=on=>k.lens(box(cx+R+25,mid+29,48,16),'g',on)
 const coil=on=>{k.lens(oct(R*.8),'g',on);k.milled(oct(R*.5));k.lens(oct(R*.4),'w',0)}
 const trace=on=>{k.tile('','','w',on,772,573,112,26);k.cut('1 : 100 000',828,580,17,{color:on?'#231d12':'#a9a79c'})}
 needles=glare=false
 // ---- the start-up panel. Its heading is live lettering, and the sections and what is lettered by them depend on the rail.
 back('BnwStart',()=>{
  k.sheet(4,392,1203,220);k.badge(38,592)
  k.milled(box(120,mid-7,cx-160,14));k.milled([[50,mid-24],[62,mid-36],[122,mid-36],[136,mid-20],[136,mid+20],[122,mid+36],[62,mid+36],[50,mid+24]]);breech(0);k.label('进料','BREECH',92,424,12)
  k.cut('慢放 / TRACE SLOWED',760,583,12,{align:'right'});trace(false)
  k.milled(oct(R+6));coil(0);k.label('靶室','CHAMBER',cx,402,12);for(const[,x,y]of lamps)k.jewel(x,616-y,8,'g',0)
  k.milled(box(cx+R+6,mid-5,28,10));k.milled(box(cx+R+34,mid-12,44,24));target(0);k.milled(box(cx+R+20,mid+24,58,26));mhd(0)
  k.cut('低温泵 CRYO',cx+R+46,616-(mid-30),11,{align:'left'});k.label('靶丸','TARGET',cx+R+104,491,11.5);k.label('发电机','MHD',cx+R+104,454,11.5)
  k.sheet(4,188,914,198);start.forEach(([z,q],i)=>{const x=58+i*88.5;k.jewel(x+16,366,6.5,'y',0);k.cut(i+1,x-12,360,16);if(i===6)once(false);k.label(z,q,x,195,12)})
  k.sheet(4,4,914,178);[['电池','BATT 1 %',[0,.25]],['电池','BATT 2 %',[0,.25]],['载荷','LOAD %',null]].forEach(([zh,en,bad],i)=>k.meter('',0,28+i*118,74,110,92,{zh,en,marks:five,bad}))
  ;[['束管','BORE'],['靶室','CHAMBER']].forEach(([zh,en],i)=>k.meter('',0,394+i*118,74,110,92,{zh,en,marks:vac,warn:[.12,1]}))
  ;[['氦','HELIUM-3 KG',0],['氘','DEUTERIUM KG',0],['推力','HOURS OF THRUST',1],['船质量','SHIP T',1]].forEach(([z,q,pl],i)=>{const y=138-i*37;k.cut(z+' '+q,776,y+8,11.5,{align:'right'});k.drums('',0,788,y,6,pl,{cw:17.5,h:25})})
  k.sheet(924,4,283,382);k.meter('',0,944,250,243,120,{zh:'加速度',en:'ACCELERATION, G',size:12.5,marks:Array.from({length:17},(_,i)=>[i/16,i%2?'':String(i/2)]),warn:[3/8,5/8],bad:[5/8,1]})
  for(const t of tiles)tile(t,false)
  k.label('保险','SAFETY',990,17,12);k.cut('OFF',1022,112,12,{align:'left'});k.cut('3 G',1022,62,12,{align:'left'});k.label('推力','THRUST',1120,17,13)})
 // ---- the engineering panel
 back('BnwEngineering',()=>{
  k.sheet(4,4,846,608);k.badge(38,592);k.cut('工程 / ENGINEERING',818,587,13,{align:'right'})
  ;[['推力','THRUST MN',3,2],['排气','EXHAUST KM/S',5,0],['氦','HE3 KG/H',5,1],['加速度','ACCEL G',3,2],['冷却','CRYO LOAD %',4,1]].forEach(([z,q,d,pl],i)=>{const x=126+i*142;k.cut(z+' '+q,x+48,562,11);k.drums('',0,x+48-d*9.5,526,d,pl,{cw:19,h:28})})
  views.forEach((_,i)=>view(i,false));new Storage().draw(k,124,28,690,474,'x',()=>{},null,0);const t=new Storage();t.key='x';t.pen={strokes:[],total:0};t.sheet.width=1380;t.sheet.height=948;t.draw(k,124,28,690,474,'x',()=>{},null,60)
  k.sheet(856,432,351,180);k.cut('推力限制 / THRUST HELD BY',1031,582,14);for(const t of held)tile(t,false)
  k.sheet(856,4,351,422);k.label('模拟','SIM',966,376,14);k.label('实时','LIVE',966,332,14)
  ;[['船质量','SHIP T',4,1],['导轨段','SECTIONS',2,0],['最弱段','WORST %',3,0],['低温泵','PUMPS',1,0]].forEach(([z,q,d,pl],i)=>{const y=248-i*74;k.label(z,q,922,y+14,13);k.key('','−',968,y,()=>{},{w:48,h:46});k.drums('',0,1076-d*9.5,y+8,d,pl,{cw:19,h:30});k.key('','+',1136,y,()=>{},{w:48,h:46})})})
 // ---- what lights, each at its own place on the panel
 for(const t of[...tiles,...held])pic(t[0],0,0,()=>tile(t,true))
 pic('trace',0,0,()=>trace(true));pic('once',0,0,()=>once(true));views.forEach((v,i)=>pic('view'+i,0,0,()=>view(i,true)))
 pic('breech',0,0,()=>breech(1));pic('target',0,0,()=>target(1));pic('mhd',0,0,()=>mhd(1));pic('coil',0,0,()=>coil(1))
 for(const[n,q]of[['w','w'],['y','y']]){pic('core-'+n,0,0,()=>k.lens(oct(R*.4),q,1));pic('core-'+n+'-off',0,0,()=>k.lens(oct(R*.4),q,0))}
 for(const q of['g','y','r']){pic('jewel-'+q,100,100,()=>k.jewel(100,100,6.5,q,1));pic('jewel-'+q+'-off',100,100,()=>k.jewel(100,100,6.5,q,0))}
 pic('pump',100,100,()=>k.jewel(100,100,8,'g',1))
 // ---- the rail, by how many sections share its length. Placed by a section's left edge and the rail's middle.
 for(let n=5;n<=10;n++){
  const a=200,w=730/n-8,p=d=>[[a+5,mid+d*12],[a+w-5,mid+d*12],[a+w-5,mid+d*23],[a+w-12,mid+d*30],[a+12,mid+d*30],[a+5,mid+d*23]]
  pic('hole'+n,a,500,()=>{k.milled([[a,mid-28],[a+9,mid-37],[a+w-9,mid-37],[a+w,mid-28],[a+w,mid+28],[a+w-9,mid+37],[a+9,mid+37],[a,mid+28]]);k.lens(box(a+w/2-13,mid-5,26,10),'w',0)})
  // the upper lens only: the lower is the same turned over
  for(const q of['w','g','y','r']){pic('lens'+n+q,a,500,()=>k.lens(p(-1),q,1));pic('lens'+n+q+'-off',a,500,()=>k.lens(p(-1),q,0))}
  pic('grate'+n,a,500,()=>{g.fillStyle='#26292b';for(let X=a+13;X<a+w-9;X+=9)for(const d of[-1,1])g.fillRect(X,mid+(d>0?11:-31),2.6,20)})
 }
 pic('bore',200,500,()=>k.lens(box(187,mid-5,26,10),'w',1))
 for(let i=1;i<=10;i++)pic('S'+i,200,547,()=>k.cut('S'+i,200,547,14))
 pic('railName',200,424,()=>k.label('导轨','RAIL',200,424,12));pic('crossingName',200,424,()=>k.label('跨越','CROSSING',200,424,12))
 // ---- levers and caps, placed by the middle of the slot's foot
 for(const[n,w,h,marks]of[['paddle',34,76,true],['wide',58,78,true],['safety',32,68,false],['mode',44,70,false]])[-1,-.5,0,.5,1].forEach((t,i)=>{set={p:t};pic(n+i,300,300,()=>k.paddle(false,300,300,null,{w,h,marks}));set={}})
 const paddle=k.paddle;k.paddle=()=>{}
 for(const[n,w,h]of[['cap',34,76],['safetyCap',32,68]])[0,.25,.5,.75,1].forEach((t,i)=>{set={c:t};pic(n+i,300,300,()=>k.capped(false,false,300,300,null,null,{w,h}));set={}})
 k.paddle=paddle
 // ---- the glass over the meters
 glare=true;only='glare';pic('glare',300,300,()=>k.meter('',0,300,300,110,92,{zh:'',en:''}));pic('glareWide',300,300,()=>k.meter('',0,300,300,243,120,{zh:'',en:''}));only=''
 // ---- one drum of numbers, 0 to 9 and round to 0 again, black and pale; the shade at a window's edges; the point
 const cw=24,ch=30;for(const[n,face,ink]of[['drum','#101112','#ebe8dd'],['drumPale','#d9d3c0','#1a1a18']])pic(n,100,200,()=>{g.fillStyle=face;g.fillRect(100,H-200-11*ch,cw,11*ch);g.fillStyle=ink;g.font=`${ch*.78}px PanelCond`;g.textAlign='center';for(let q=0;q<11;q++)g.fillText(q%10,100+cw/2,H-200-11*ch+q*ch+ch*.78)})
 pic('shade',100,100,()=>{const Y=H-100-ch,f=g.createLinearGradient(0,Y,0,Y+ch);f.addColorStop(0,'rgba(0,0,0,.6)');f.addColorStop(.3,'rgba(0,0,0,.01)');f.addColorStop(.7,'rgba(0,0,0,.01)');f.addColorStop(1,'rgba(0,0,0,.6)');g.fillStyle=f;g.fillRect(100,Y,8,ch)})
 pic('point',100,100,()=>{g.fillStyle='#ebe8dd';g.beginPath();g.arc(100,H-100,2.1,0,7);g.fill();g.strokeStyle='#101112';g.lineWidth=.8;g.stroke()})
 // ---- the tube's glass, for the flash that clears it: a soft thing, kept small
 pic('flash',0,0,()=>{const X=124,Y=k.Y(28,474),w=690,h=474,b=6;g.beginPath();g.moveTo(X+20,Y);g.quadraticCurveTo(X+w/2,Y-b,X+w-20,Y);g.quadraticCurveTo(X+w,Y,X+w,Y+20);g.quadraticCurveTo(X+w+b,Y+h/2,X+w,Y+h-20);g.quadraticCurveTo(X+w,Y+h,X+w-20,Y+h);g.quadraticCurveTo(X+w/2,Y+h+b,X+20,Y+h);g.quadraticCurveTo(X,Y+h,X,Y+h-20);g.quadraticCurveTo(X-b,Y+h/2,X,Y+20);g.quadraticCurveTo(X,Y,X+20,Y);g.fillStyle='rgb(140,255,165)';g.fill()},{scale:.5})
 // ---- a plain stroke, soft along both edges: needles are cut from it. Its full width is five of its eight pixels.
 pic('stroke',100,100,()=>{[.02,.5,1,1,1,1,.5,.02].forEach((v,i)=>{g.fillStyle=`rgba(255,255,255,${v})`;g.fillRect(100+i/S,H-110,1/S,8)})})
 return list
})
await browser.close()
const list=made.map(({png,...rest})=>{writeFileSync(`${out}/${rest.name}.png`,Buffer.from(png.split(',')[1],'base64'));return rest})
writeFileSync(`${out}/list.json`,JSON.stringify(list))
console.log(list.length+' pictures')

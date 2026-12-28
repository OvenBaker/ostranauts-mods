// Makes the pictures of the ring reactor's two panels and of its manual from the approved drawing (ring-page.js, valadares-kit.js),
// at two pixels to a panel unit: each panel with its moving parts at rest, then every moving part alone, then the manual's sixteen
// leaves. pack.py lays them out for the mod.
// Usage: PLAYWRIGHT=<folder of the playwright package> node export.mjs <design site folder> <folder of the approved copy> <output folder>
//        python3 pack.py <output folder> <Torchship/res>
// Files in the approved copy are served in place of the site's own. The drawing and its font (Roboto Condensed, Apache licence) stay on the design site.
import{mkdirSync,writeFileSync,existsSync,readFileSync}from'node:fs'
import{createServer}from'node:http'
import{basename,extname,join,normalize}from'node:path'
import{createRequire}from'node:module'
const[,,site,approved,out]=process.argv
if(!site||!approved||!out){console.error('usage: node export.mjs <design site folder> <approved copy> <output folder>');process.exit(2)}
const{chromium}=createRequire(import.meta.url)(process.env.PLAYWRIGHT||'playwright')
mkdirSync(out,{recursive:true})
const KIND={'.js':'text/javascript','.html':'text/html','.css':'text/css','.png':'image/png','.ttf':'font/ttf'}
const server=createServer((q,a)=>{
 let path=normalize(decodeURIComponent(new URL(q.url,'http://x').pathname));if(path==='/ring')path='/ring.html'
 const file=[join(approved,basename(path)),join(site,'public',path),join(site,path)].find((f,i)=>(i||path.lastIndexOf('/')===0)&&extname(f)in KIND&&existsSync(f))
 if(!file){a.writeHead(404);a.end();return}a.writeHead(200,{'content-type':KIND[extname(file)]});a.end(readFileSync(file))})
await new Promise(ok=>server.listen(0,'127.0.0.1',ok))
const browser=await chromium.launch(),page=await browser.newPage({viewport:{width:1500,height:1300},deviceScaleFactor:1})
page.on('pageerror',e=>{console.error(String(e));process.exitCode=1})
await page.goto(`http://127.0.0.1:${server.address().port}/ring#test`);await page.waitForFunction(()=>window.bench)
const made=await page.evaluate(async()=>{
 const{Bench,plan,chart,gate,scope,loadFonts}=await import('/valadares-kit.js');await loadFonts();const{ring}=await import('/ring.js')
 const S=2,W=1211,H=616,c=document.createElement('canvas'),k=new Bench(c,'',()=>{});k.s=S;const g=k.g
 const clear=()=>{c.width=W*S;c.height=H*S;g.setTransform(S,0,0,S,0,0);k.hits=[];k.held=null}
 // The drawing eases its moving parts from frame to frame: here each is put where it is wanted.
 let set={},now='';k.ease=(id,to)=>{now=id;return set[id]??set[id[0]]??to}
 // Which of the drawing's own strokes to let through, by how each is made: that takes a control apart into what turns and what does not.
 let only=null;const raw={}
 for(const n of['fill','stroke','fillRect','fillText'])raw[n]=g[n],g[n]=function(...a){const r=only?only(n,typeof this.fillStyle==='string'?this.fillStyle:'shade',this.strokeStyle,a,this):1;if(r)raw[n].apply(this,a)}
 const list=[]
 // One moving part: what it draws, less the empty space about it. x and y are the point the mod places it by.
 const pic=(name,x,y,draw,{let:through=null,put={},pad=0}={})=>{
  clear();set=put;only=through;draw();only=null;set={}
  const d=g.getImageData(0,0,c.width,c.height).data;let a=1e9,b=1e9,e=-1,f=-1
  for(let j=0;j<c.height;j++)for(let i=0;i<c.width;i++)if(d[(j*c.width+i)*4+3]>1){a=Math.min(a,i);b=Math.min(b,j);e=Math.max(e,i);f=Math.max(f,j)}
  if(e<0)throw Error('nothing drawn for '+name)
  a-=pad;b-=pad;e+=pad;f+=pad;const w=e-a+1,h=f-b+1,o=document.createElement('canvas');o.width=w;o.height=h;o.getContext('2d').drawImage(c,a,b,w,h,0,0,w,h)
  list.push({name,png:o.toDataURL(),x:a/S-x,y:H-(f+1)/S-y,w:w/S,h:h/S})}
 // ---- the two panels at rest: no power, every lamp out, every lever down
 const SPOTS=[[544,0,1],[472,0,0],[404,0,0],[544,1,1],[472,1,0],[404,1,0]],spot=(y,right)=>right?{x:448,lamp:501}:{x:114,lamp:97},NONE=()=>{}
 const C=[622,330,562,238],still={paper:NaN,trace:[],bus:false,kelvin:300}
 const film=(what,fill,a)=>what==='fillText'?'words':what==='fillRect'&&(a[2]===34||a[2]===6)?'turn':what==='fillRect'&&(a[2]===32||a[2]===5)||what==='fill'&&fill==='#2c323b'?'pen':'film'
 const back=(name,printed,draw)=>{clear();g.fillStyle='#15181c';g.fillRect(0,0,W,H);printed(k);draw();list.push({name,png:c.toDataURL(),back:true})}
 back('RingCooling',window.bench.A.printed,()=>{
  plan.lamps(k,0,()=>0,0)
  for(const[y,right,pump]of SPOTS){const q=spot(y,right);k.button(q.x,y,36,false,NONE);k.lampLight(q.lamp,y+18,7.5,pump?'green':'blue',0)}
  k.button(206,306,36,false,NONE);k.lampLight(187,324,7.5,'green',0)
  k.digits(null,plan.middle[0]-56,plan.middle[1]-14,112,46,4);k.digits(null,790,130,88,56,3);for(const x of[928,1018,1108])k.digits(null,x,26,78,32,4)
  only=(w,f,s,a)=>film(w,f,a)==='film';chart.draw(k,still,...C,{paper:ring.paper,mark:ring.mark,amber:ring.amber,lost:ring.lost});only=null
  for(const[y,x,w,h]of[[182,438,300,44],[72,438,300,44],[144,926,261,34]])k.tape('',0,'#c8402a',x,y,w,h)
  for(const i of[0,1])k.sign('RADIADOR '+(i+1),'','green',false,928+i*134,206,122,44);k.sign('TEMP. ALTA','','red',false,774,208,108,46)
 })
 back('RingPanel',window.bench.B.printed,()=>{
  k.digits(null,32,540,80,42,3);scope.trace(k,363,399,168,{strength:null,stray:()=>0,fuzz:0,dt:0})
  k.sign('ESTÁVEL','','green',false,170,138,98,46);k.sign('TEMP. ALTA','','red',false,284,138,108,46)
  k.button(186,51,38,false,NONE);k.lampLight(166,70,7.5,'blue',0);k.digits(null,256,50,56,36,3)
  k.button(362,51,38,false,NONE,{kind:'amber'});k.lampLight(340,70,7.5,'red',0);k.lampLight(477,70,10,'green',0)
  for(let i=0;i<3;i++)k.digits(null,563+i*73,42,58,32,3)
  k.button(1018,276,56,false,NONE,{kind:'green',words:['LIGADA']});k.sign('BOBINAS','','amber',false,1102,304,88,34);k.sign('LEVE DEMAIS','','amber',false,1102,258,88,34)
  for(let i=0;i<4;i++)k.digits(null,1011+i%2*98,i<2?144:60,82,36,i===3?4:5)
 })
 // ---- what lights, each at its own place on the panel
 for(let i=0;i<12;i++)for(const[n,lit]of[['amber',0],['pink',1]])pic(`seg${i}-${n}`,0,0,()=>plan.lamps(k,1,()=>1,lit),{let:()=>now==='seg'+i})
 for(const i of[0,1])for(const[n,kind,on]of[['green','green',1],['red','red',1],['red-off','red',0]])pic(`rad${i+1}-${n}`,0,0,()=>k.sign('RADIADOR '+(i+1),'',kind,on,928+i*134,206,122,44))
 pic('hotCooling',0,0,()=>k.sign('TEMP. ALTA','','red',1,774,208,108,46));pic('hotRing',0,0,()=>k.sign('TEMP. ALTA','','red',1,284,138,108,46))
 pic('stable',0,0,()=>k.sign('ESTÁVEL','','green',1,170,138,98,46));pic('coilsWarm',0,0,()=>k.sign('BOBINAS','','amber',1,1102,304,88,34));pic('tooLight',0,0,()=>k.sign('LEVE DEMAIS','','amber',1,1102,258,88,34))
 for(const n of['green','blue','red'])pic('lamp-'+n,100,100,()=>k.lampLight(100,100,7.5,n,1));pic('lampBig-green',100,100,()=>k.lampLight(100,100,10,'green',1))
 // ---- buttons, placed by their bottom left corner; a pressed one brings the dark of its hole with it
 for(const[n,size,kind,words]of[['white36',36,'white'],['white38',38,'white'],['amber38',38,'amber'],['green56',56,'green',['LIGADA']]])for(const lit of[0,1])for(const down of[0,1]){if(!lit&&!down)continue
  pic(n+(lit?'-on':'-off')+(down?'-down':''),100,100,()=>{if(down){k.held={id:'100,100'};k.box(100,100,size,size,2);g.fillStyle='#20252c';g.fill()}k.button(100,100,size,lit,null,{kind,words:words||null})})}
 // ---- the hinged caps, from shut to open in eighths
 const button=k.button;k.button=NONE;for(const size of[38,56])for(let i=0;i<=8;i++)pic('cap'+size+'-'+i,100,100,()=>k.capped(100,100,size,false,false,NONE,NONE),{put:{c:i/8}});k.button=button
 // ---- a trim knob and the round switch, placed by their middles, as what stands still, the rim that turns, the light on it, the face, and the line that turns
 const faces=(n,draw,rim,ribs,line,body,ribAt,base)=>{
  pic(n+'Shadow',300,300,()=>draw(),{let:(w,f)=>w==='fill'&&f.startsWith('rgba(30, 30, 28')})
  pic(n+'Rim',300,300,()=>draw(),{pad:2,let:(w,f,s,a,q)=>{if(w==='fill')return f===rim;if(!s.startsWith('rgba(190, 200, 212'))return false;q.strokeStyle=`rgba(190,200,212,${ribs})`;return true}})
  pic(n+'Shade',300,300,()=>{const[a,b]=ribAt,X=k.X(300),Y=k.Y(300);for(let i=0;i<360;i++){const t=i*Math.PI/180;g.fillStyle=`rgba(${base},${1-body(t)/ribs})`;g.beginPath();g.arc(X,Y,b,t-.0088,t+.0088);g.arc(X,Y,a,t+.0088,t-.0088,true);g.fill()}})
  pic(n+'Face',300,300,()=>draw(),{let:(w,f,s)=>w==='fill'?f==='shade':s.startsWith('rgba(255, 255, 255')})
  pic(n+'Line',300,300,()=>draw(),{pad:2,let:(w,f,s)=>w==='stroke'&&s===line})}
 const knob=held=>()=>{k.held=held?{id:'x'}:null;k.knob('x',300,300,29,0,{})}
 faces('knob',knob(0),'#20252b',.44,'#e3dece',t=>.1+.34*Math.max(0,-Math.sin(t-.5)),[22.4,28.2],'32,37,43')
 pic('knobFace-held',300,300,knob(1),{let:(w,f,s)=>w==='fill'?f==='shade':s.startsWith('rgba(255, 255, 255')});pic('knobLine-held',300,300,knob(1),{pad:2,let:(w,f,s)=>w==='stroke'&&s==='#ffd58a'})
 faces('switch',()=>k.rotary(0,[90],300,300,56,NONE),'#23282f',.42,'#e3dece',t=>.12+.3*Math.max(0,-Math.sin(t+.6)),[21.2,27.4],'35,40,47')
 pic('handle',832,62,()=>gate.draw(k,0,NONE,NONE))
 // ---- the glowing numerals, one to a tube, placed by the tube's middle: large, middling and small, as they are drawn no larger or smaller than they are shown
 for(const[n,s]of[['L',1.85],['M',1.3],['S',1.08]]){const cw=s*10/.66,h=s*16/.72,wire=(w,f,st)=>w==='stroke'&&!st.includes('0.05')
  for(let d=0;d<10;d++)pic('n'+n+d,300,300,()=>k.digits(d,300-cw/2,300-h/2,cw,h,1),{let:wire})
  pic('dot'+n,300,300,()=>k.digits(0,300-cw,300-h/2,2*cw,h,2,1),{let:(w,f)=>w==='fill'&&!f.startsWith('rgba(255, 255, 255')})}
 // ---- meters: the pointer, placed by the meter's left edge and its own height, and the glass over the face
 for(const w of[68,50])pic('blade'+w,300,200,()=>k.blade('',.5,300,100,w,200),{let:(n,f)=>f!=='shade'})
 pic('glass',300,100,()=>{g.beginPath();g.rect(k.X(300),k.Y(100,8),68,8);g.clip();k.blade('',.5,300,0,68,200)},{let:(n,f)=>f==='shade'})
 // ---- the coloured tapes: a strip of each, drawn out to length
 for(const[n,colour,h]of[['red','#c8402a',44],['blue','#3d86c4',44],['orange','#e0913a',34],['hot','#d8492c',34]])pic('tape-'+n,300,100,()=>{g.save();g.beginPath();g.rect(300,k.Y(100,h),8,h);g.clip();k.tape('',1,colour,290,100,60,h);g.restore()})
 // ---- the chart: what lies over the film, the pen by its point, and one hole of the film's edge
 for(const n of['words','turn'])pic('film-'+n,0,0,()=>chart.draw(k,still,...C,{paper:ring.paper,mark:ring.mark,amber:ring.amber,lost:ring.lost}),{let:(w,f,s,a)=>film(w,f,a)===n})
 pic('pen',C[0]+C[2]-74+11,454,()=>chart.draw(k,still,...C,{paper:ring.paper,mark:ring.mark,amber:ring.amber,lost:ring.lost}),{put:{pen:26},let:(w,f,s,a)=>film(w,f,a)==='pen'})
 pic('hole',300,300,()=>{g.fillStyle='#2b3037';g.beginPath();g.arc(k.X(300),k.Y(300),2.7,0,7);g.fill()})
 // ---- a plain stroke, soft along both edges: thin lines are cut from it. Its full width is five of its eight pixels. And a plain white.
 pic('stroke',100,100,()=>{[.02,.5,1,1,1,1,.5,.02].forEach((v,i)=>{g.fillStyle=`rgba(255,255,255,${v})`;g.fillRect(100+i/S,H-110,1/S,8)})})
 pic('white',100,100,()=>{g.fillStyle='#fff';g.fillRect(100,H-108,8,8)})
 return list
})
const list=made.map(({png,...rest})=>{writeFileSync(`${out}/${rest.name}.png`,Buffer.from(png.split(',')[1],'base64'));return rest})

// ---- the manual: each leaf as a page of the stock manuals' shape, with the panels on it as they stand before a start
const LEAF=650,TALL=842
await page.evaluate(async([w,h])=>{
 bench.hold(true);const m=document.getElementById('manual');document.querySelector('[data-manual="0"]').click();await new Promise(ok=>setTimeout(ok,400))
 const css=document.createElement('style');css.textContent=`#manual{transition:none!important;transform:none!important;translate:none!important;inset:0 auto auto 0!important;margin:0!important;width:${2*w}px!important;max-height:none!important;box-shadow:none!important}.leaf{flex:none!important;width:${w}px;height:${h}px}.leaf+.leaf:not([hidden]){border-left:0!important}#manual .turn{box-sizing:border-box;height:60px}`
 document.head.append(css)},[LEAF,TALL])
await page.setViewportSize({width:2*LEAF,height:TALL+120})
const bars=[]
const zoom=await browser.newPage({viewport:{width:2*LEAF,height:TALL+120},deviceScaleFactor:1536/TALL});await zoom.goto(page.url());await zoom.waitForFunction(()=>window.bench)
const css=await page.evaluate(()=>[...document.querySelectorAll('style')].at(-1).textContent)
await zoom.evaluate(async css=>{bench.hold(true);document.querySelector('[data-manual="0"]').click();await new Promise(ok=>setTimeout(ok,400));const s=document.createElement('style');s.textContent=css;document.head.append(s)},css)
for(let i=0;i<16;i+=2){
 await zoom.evaluate(()=>document.activeElement?.blur());await zoom.mouse.move(5,TALL+115);await zoom.waitForTimeout(250)
 const at=await zoom.evaluate(()=>{const box=e=>{const r=e.getBoundingClientRect();return[r.left,r.top,r.width,r.height]};return{leaves:[...document.querySelectorAll('.leaf:not([hidden])')].map(l=>({box:box(l),over:l.scrollHeight-l.clientHeight})),bar:box(document.querySelector('.turn')),buttons:['back','on','shut'].map(id=>box(document.getElementById(id)))}})
 at.leaves.forEach((l,j)=>{if(l.over>0){console.error(`leaf ${i+j+1} is ${l.over} too tall`);process.exitCode=1}})
 for(const[j,l]of at.leaves.entries()){const[x,y,width,height]=l.box;await zoom.screenshot({path:`${out}/manual${String(i+j+1).padStart(2,'0')}.png`,clip:{x,y,width,height}})}
 {const[x,y,width,height]=at.bar;await zoom.screenshot({path:`${out}/bar${i/2}.png`,clip:{x,y,width,height}})}
 bars.push(at);if(i<14)await zoom.click('#on')
}
// ---- and what shows of it when it is tucked away
const tuck=await browser.newPage({viewport:{width:640,height:360},deviceScaleFactor:2});await tuck.goto(page.url());await tuck.waitForFunction(()=>window.bench)
await tuck.evaluate(()=>{const t=document.querySelector('.tuck').cloneNode(true);document.body.replaceChildren(t);t.style.cssText='position:fixed;left:100px;top:100px;right:auto;transform:none;width:430px;max-width:none;transition:none';document.documentElement.style.background=document.body.style.background='transparent'})
await tuck.screenshot({path:`${out}/tuck.png`,omitBackground:true,clip:{x:80,y:80,width:470,height:150}})
// placed by its top left corner: its shadow reaches 20 past it
list.push({name:'tuck',x:-20,y:-130,w:470,h:150})
await browser.close();server.close()
writeFileSync(`${out}/list.json`,JSON.stringify({pics:list,bars}))
console.log(list.length+' pictures, 16 leaves')

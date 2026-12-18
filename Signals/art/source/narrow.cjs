const fs=require('fs'),z=require('zlib')
process.chdir(__dirname)
function u(i){let b=Buffer.alloc(4);b.writeUInt32BE(i);return b}
function chunk(k,b){let d=Buffer.concat([Buffer.from(k),b]);return Buffer.concat([u(b.length),d,u(z.crc32(d))])}
let W,H,p,parts={}
function start(w,h){W=w;H=h;p=Array(w*h).fill(null)}
function save(n){parts[n]=[W,H,p.slice()];let b=Buffer.alloc((W*4+1)*H)
p.forEach((c,i)=>{if(c!=null)b.writeUInt32BE(c*256+255,1+i*4+Math.floor(i/W))})
fs.writeFileSync(n.startsWith('panel')?n+'.png':'narrow/SigLight'+n+'.png',Buffer.concat([Buffer.from('89504e470d0a1a0a','hex'),chunk('IHDR',Buffer.concat([u(W),u(H),Buffer.from([8,6,0,0,0])])),chunk('IDAT',z.deflateSync(b)),chunk('IEND',Buffer.alloc(0))]))}
function dot(x,y,c){p[x+W*y]=c}
function shade(c,d){return [16,8,0].reduce((v,s)=>v*256+Math.min(255,Math.max(0,(c>>s&255)+d)),0)}
function area(x,y,w,h,f){for(let j=0;j<h;j++)for(let i=0;i<w;i++){let c=typeof f=='function'?f(i,j):f;if(c!=null)dot(x+i,y+j,c)}}
function disk(x,y,r,f){area(x-r,y-r,r*2,r*2,(i,j)=>{let a=i-r+.5,b=j-r+.5,d=Math.hypot(a,b);if(d<=r)return typeof f=='function'?f(a,b,d):f})}
function box(x,y,w,h,r,c){
area(x,y,w,h,(i,j)=>{
let a=Math.min(i,w-1-i),b=Math.min(j,h-1-j)
if(Math.hypot(Math.max(0,r-a-.5),Math.max(0,r-b-.5))<=r)return typeof c=='function'?c(i,j):c})}
function rim(x,y,w,h,r,c,d){box(x,y,w,h,r,(i,j)=>Math.min(i,j)<Math.min(w-1-i,h-1-j)?c:d)}
for(let s of [0,1]){
for(let key of [true,false]){
start(key?22:48,key?40:24)
let r=key?4:6
box(0,0,W,H,r,0x18181a)
rim(1,1,W-2,H-2,r-1,0x565657,0x797978)
box(2,2,W-4,H-4,r-2,0x101012)
let y=3+s*(key?2:1),w=W-6,h=H-(key?9:7)
box(3,y,w,H-y-3,r-2,0x242322)
rim(3,y,w,h,r-2,s?0x464442:0x676461,0x2c2a28)
box(4,y+1,w-2,h-2,r-3,(i,j)=>shade(s?0x302e2c:0x403e3b,Math.round(4-6*j/h-3*i/w)))
if(key){dot(6,y,0x797673);dot(15,y+h-2,0x504e4a)}
if(key){disk(11,14+s*2,6,(a,b)=>a+b>2?0x605e59:0x1c1b1d);disk(11,14+s*2,5,0x111112)}
save((key?'Key':'Btn')+(s?'Down':'Up'))}
start(22,40)
disk(11,14+s*2,5,(a,b,d)=>{let v=s?Math.min(255,249-16*Math.round(d*d/4)):d>4.3?70:54+Math.round((b+4)/2)*6
if(Math.hypot(a+2,b+2)<1.2)v=s?255:127
return v*65793})
save(s?'LensLit':'LensUnlit')
start(28,28)
disk(14,14,14,(a,b,d)=>{
if(d>13.3)return 0x292725
if(d>10.6){
let k=Math.round((a+b)*1.7)
return d>12.5?shade(0x69696a,-k):d>11.5?shade(0x393738,k):shade(0x8e8b87,-k)}
if(d>9.5)return 0x280f12
let c=(s?[0xfff6c2,0xffe394,0xffc76b,0xff9e49,0xff742f,0xff5423,0xf5381f,0xe42312,0xbf1010,0x820912,0x65080a]:[0x430609,0x470809,0x520b0c,0x5a0c10,0x620e12,0x651017,0x711115,0x5c0a10,0x42070a,0x300508,0x280306])[Math.min(10,Math.floor(Math.hypot(a,b-1)))]
if(Math.hypot(a+4,b+4)<1.7)return s?0xfff6ed:0xbf8a81
if(Math.hypot(a+4,b+4)<3)return s?0xff9177:0x823a39
return b>3&&a>1&&d>7&&d<8.2?(s?0xff622a:0xa31617):c})
save(s?'EmgyOn':'EmgyOff')
}
for(let s of [0,1]){
start(22,40)
area(0,10,22,20,(i,j)=>{let a=Math.min(i,21-i),b=Math.min(j,19-j),k=a-Math.floor((9-b)*.6)
if(k<0)return
return k==0||b==0?0x28231e:b==1?0xb3b2ad:b<3?0x797873:b<4&&j>10?0x534e47:i<11?0x6c6965:0x504f4e})
disk(11,20,9,(a,b,d)=>d>8?0x302522:d>7?0x120c0e:d>6?b>0?0x623332:0x35191c:0x522429)
disk(11,20,5,(a,b,d)=>d>4?0x211010:b>2?0x807971:0x332b2a)
for(let i=0;i<19;i++){
let wide=i>=12, y=s?20+i:19-i
let row=wide?[0x252221,0x878581,0xf8f6f1,0xc5c3bd,0x777575,0x393737,0x595759,0x1f1e1d]:[0x1d1919,0xaba7a3,0xe4ded5,0x686666,0x414044,0x201d1f]
if(i==18||i==0)row=[0x262527,0x454444,0x262527,0x171718]
if(i==17)row=[0x454343,0xc3c1bb,0xedeae7,0x989692,0x585759,0x292729]
if(i==16||i==15)row=[0x3e3d3b,0xe7e3dd,0xffffff,0xf7f5ef,0xcfcdd0,0x8d8c90,0x4b4949,0x252427]
row.forEach((c,j)=>dot(11-row.length/2+j,y,shade(c,i<3?-38:c>0x999999?-39:-5)))}
save(s?'PowerOff':'PowerOn')}
let seed=7123
function rand(n){seed=seed*16807%2147483647;return seed%n}
function screw(x,y,r,dir){
disk(x,y,r,(a,b,d)=>{
let u=Math.abs(a*dir+b*Math.sqrt(1-dir*dir)),v=Math.abs(b*dir-a*Math.sqrt(1-dir*dir))
if(d>r-1)return a+b>0?0x68655e:0x363431
if(d>r-2)return 0x292827
if(Math.min(u,v)<1&&d<r-2.5)return 0x252423
return shade(0x888781,-Math.round((a+b)*4))})}
function plate(c){
box(0,0,W,H,6,0x34332f)
rim(1,1,W-2,H-2,5,shade(c,24),shade(c,-57))
box(2,2,W-4,H-4,4,(i,j)=>shade(c,Math.round(5-6*i/W-5*j/H+2*Math.sin(i/28))+rand(3)-1))
}
for(let rail of [0,1]){
start(192,rail?56:200)
plate(rail?0x8a8882:0xd1c4ac)
if(rail){screw(9,28,6,.25);screw(183,28,6,.62)}
else for(let x of [14,178])for(let y of [14,186])screw(x,y,7,rand(8)/10)
save(rail?'Rail':'PlateEmgy')}
function put(n,x,y,t=0xffffff){let [w,h,q]=parts[n];area(x,y,w,h,(i,j)=>{let c=q[i+w*j];if(c!=null)return [16,8,0].reduce((v,s)=>v*256+Math.round((c>>s&255)*(t>>s&255)/255),0)})}
for(let s of [0,1]){
start(36,40);p.fill(0x191712)
let y=2+s*2
area(2,y,32,36-s*2,(i,j)=>shade(s?0x605e51:0x756f5f,i==31||j>=35-s*2?-24:j==0||i==0?14:j==18?37:j==19?9:j>19?-5:0))
disk(18,y+9,6,(a,b,d)=>d<5?0x0e100d:a+b>2?0x888475:0x2b2923)
save(s?'KeyDown':'KeyUp')
start(36,40)
disk(18,y+9,5,(a,b,d)=>{let v=s?253-Math.floor(d*d*4):Math.round(93-2*d*d+b*3)
if(Math.hypot(a+1.6,b+1.8)<1.6)v=s?255:159
return v*65793})
save(s?'LensLit':'LensUnlit')}
function metal(x,w,y,h,col){area(x,y,w,h,(i,j)=>shade(col,Math.round(5*Math.sin(i/w*5-2)+j/h*3)+rand(3)-1))}
start(64,118);metal(0,64,0,118,0x403d38);save('PlateEmgy')
start(44,256);metal(0,44,0,256,0x302e29);save('Rail')
start(64,473)
p.fill(0x1b1b1b)
metal(0,64,1,471,0x403d38)
put('PlateEmgy',0,22)
put('Rail',19,190)
for(let y of [13,460])screw(32,y,8,.39)
put('EmgyOff',18,45);put('BtnUp',8,80);put('BtnUp',8,108)
area(1,140,62,1,0x292722)
put('PowerOn',33,146)
;[0x77bbff,0xffab55,0xff5a48,0xcd82ff,0x64db76,0xffffff].forEach((t,i)=>{
let y=193+i*42
put(i?'KeyUp':'KeyDown',23,y);put(i?'LensUnlit':'LensLit',23,y,t)})
save('panel-strip-base')

const fs=require('fs'),z=require('zlib')
process.chdir(__dirname)
function u(i){let b=Buffer.alloc(4);b.writeUInt32BE(i);return b}
function chunk(k,b){let d=Buffer.concat([Buffer.from(k),b]);return Buffer.concat([u(b.length),d,u(z.crc32(d))])}
let W,H,p,parts={}
function start(w,h){W=w;H=h;p=Array(w*h).fill(null)}
function save(n){parts[n]=[W,H,p.slice()];let b=Buffer.alloc((W*4+1)*H)
p.forEach((c,i)=>{if(c!=null)b.writeUInt32BE(c*256+255,1+i*4+Math.floor(i/W))})
fs.writeFileSync(n=='preview'?'preview.png':'../SigLight'+n+'.png',Buffer.concat([Buffer.from('89504e470d0a1a0a','hex'),chunk('IHDR',Buffer.concat([u(W),u(H),Buffer.from([8,6,0,0,0])])),chunk('IDAT',z.deflateSync(b)),chunk('IEND',Buffer.alloc(0))]))}
function dot(x,y,c){p[x+W*y]=c}
function shade(c,d){return [16,8,0].reduce((v,s)=>v*256+Math.min(255,Math.max(0,(c>>s&255)+d)),0)}
function area(x,y,w,h,f){for(let j=0;j<h;j++)for(let i=0;i<w;i++){let c=typeof f=='function'?f(i,j):f;if(c!=null)dot(x+i,y+j,c)}}
function disk(x,y,r,f){area(x-r,y-r,r*2,r*2,(i,j)=>{let a=i-r+.5,b=j-r+.5,d=Math.hypot(a,b);if(d<=r)return typeof f=='function'?f(a,b,d):f})}
function bevel(x,y,w,h,t,l,b,r,cut=1){area(x,y,w,h,(i,j)=>{let a=w-1-i,k=h-1-j;if(Math.min(i,a)+Math.min(j,k)<cut)return
return j==0?t:i==0?l:k==0?b:a==0?r:null})}
function frame(){
area(0,0,W,H,(x,y)=>Math.min(x,W-1-x)+Math.min(y,H-1-y)>=2?0x393730:null)
bevel(0,0,W,H,0x4d483e,0x393730,0x171614,0x211f1d,2)
bevel(1,1,W-2,H-2,0xe1d9c6,0xb1ab9e,0x514b44,0x665f56)
bevel(2,2,W-4,H-4,0x726b60,0x696358,0xa69d8b,0x958d80)
area(3,3,W-6,H-6,0x151415)
dot(3,1,0xfff7e5);dot(1,7,0x847d72);dot(W-6,2,0x52483e)}
for(let s of [0,1]){
for(let key of [true,false]){
start(key?22:48,key?40:24);frame()
let y=4+s*(key?2:1),w=W-8,h=H-(key?12:10),c=s?0x343336:0x48474a
area(4,y,w,H-7-y,0x222123)
area(4,y,w,h,(i,j)=>shade(c,((i*13+j*5)%7<2?-3:0)+(j<2?5:0)))
bevel(4,y,w,h,s?0x504e4e:0x999795,s?0x5f5c5b:0x797878,0x302d2d,0x302f31)
dot(5,y+1,s?0x777474:0xb6b4ac);dot(5,y+2,0x625f5e)
dot(W-7,y+h-3,0x605950);dot(W-8,y+h-2,0x756859)
if(key){disk(11,14+s*2,6,(a,b)=>a+b>2?0x686465:0x1c1b1d);disk(11,14+s*2,5,0x111112)}
save((key?'Key':'Btn')+(s?'Down':'Up'))}
start(22,40)
disk(11,14+s*2,5,(a,b,d)=>{let v=s?Math.min(255,260-4*Math.round(d*d/4)*4):d>4.3?85:36+Math.round((b+4)/2)*6
if(Math.hypot(a+2,b+2)<1.2)v=s?255:173
return v*65793})
save(s?'LensLit':'LensUnlit')
start(28,28)
disk(14,14,14,(a,b,d)=>{
if(d>13.3)return 0x292725
let v=[0xa4a099,0xe5e1d8,0xfffafa,0xaba7a1,0x625d59,0x948f89,0x494747,0x332f2f,0x696661,0x47433f,0x898582,0xc8c5bd,0x706b65,0x514d4b,0xaaa49e,0x73706b][Math.floor((Math.atan2(b,a)+Math.PI)*8/Math.PI)]
if(d>10.6)return shade(v,d<11.5?-45:d>12.6?10:0)
if(d>9.5)return 0x280f12
let c=(s?[0xfff6c2,0xffe394,0xffc76b,0xff9e49,0xff742f,0xff5423,0xf5381f,0xe42312,0xbf1010,0x820912,0x65080a]:[0x430609,0x470809,0x520b0c,0x5a0c10,0x620e12,0x651017,0x711115,0x5c0a10,0x42070a,0x300508,0x280306])[Math.min(10,Math.floor(Math.hypot(a,b-1)))]
if(Math.hypot(a+4,b+4)<1.7)return s?0xfff6ed:0xf8d6ce
if(Math.hypot(a+4,b+4)<3)return s?0xff9177:0xa35456
return b>3&&a>1&&d>7&&d<8.2?(s?0xff622a:0xa31617):c})
save(s?'EmgyOn':'EmgyOff')
}
for(let s of [0,1]){
start(22,40)
area(0,10,22,20,(i,j)=>{let a=Math.min(i,21-i),b=Math.min(j,19-j),k=a-Math.floor((9-b)*.6)
if(k<0)return
return k==0||b==0?0x28231e:b==1?0xf6eddb:b<3?0xb3ad9c:b<4&&j>10?0x534e47:i<11?0x9c978b:0x777268})
disk(11,20,9,(a,b,d)=>d>8?0x302522:d>7?0x120c0e:d>6?b>0?0x783e3a:0x35191c:0x522429)
disk(11,20,5,(a,b,d)=>d>4?0x211010:b>2?0x807971:0x332b2a)
for(let i=0;i<19;i++){
let wide=i>=12, y=s?20+i:19-i
let row=wide?[0x252221,0x878581,0xf8f6f1,0xc5c3bd,0x777575,0x393737,0x595759,0x1f1e1d]:[0x1d1919,0xaba7a3,0xe4ded5,0x686666,0x414044,0x201d1f]
if(i==18||i==0)row=[0x262527,0x454444,0x262527,0x171718]
if(i==17)row=[0x454343,0xc3c1bb,0xedeae7,0x989692,0x585759,0x292729]
if(i==16||i==15)row=[0x3e3d3b,0xe7e3dd,0xffffff,0xf7f5ef,0xcfcdd0,0x8d8c90,0x4b4949,0x252427]
row.forEach((c,j)=>dot(11-row.length/2+j,y,shade(c,i<3?-38:i==12?-24:0)))}
save(s?'PowerOff':'PowerOn')}
let seed=7123
function rand(n){seed=seed*16807%2147483647;return seed%n}
function screw(x,y,r,dir){
disk(x,y,r,(a,b,d)=>{let k=a+b*dir
return d>r-1?0x39352f:d>r-2?a+b<0?0xd5d4c9:0x535350:Math.abs(k)<=1&&d<r-2.4?0x212021:k==2?0xc2c4b9:shade(0x949a94,-Math.round((a+b)*5))})}
for(let rail of [0,1]){
start(192,rail?56:200)
let c=rail?0x999489:0xdacbae
area(0,0,W,H,(i,j)=>{let a=Math.min(i,W-1-i),b=Math.min(j,H-1-j)
if(a+b<5)return
let d=Math.min(a,b,a+b-5),top=i+j<W/2+H/2
if(d<4)return (j<4||i<4&&j<H-4||d<a&&d<b&&top?[0x514c42,0xfff6dd,0xe7deca,0xb4aa98]:[0x2a2825,0x524e46,0x726d62,0x948b7a])[d]
return shade(c,rand(3)*3-3+(d<7?-6:0)+(rail?Math.floor((28-j)/7)*3:0))})
for(let k=0;k<(rail?45:130);k++){
let x=6+rand(180),y=6+rand(H-12)
if(k%2)y=rand(2)?5+rand(5):H-6-rand(5)
else if(!rail&&k%3)x=rand(2)?5+rand(6):W-6-rand(6)
let n=1+rand(5),deep=rand(4)==0
for(let i=0;i<n;i++){let a=x+i,b=y-Math.floor(i/3)
dot(a,b,shade(c,deep?-61+rand(28):-15));dot(a,b+1,shade(c,15))
if(deep&&rand(2))dot(a,b-1,shade(c,-35))}}
if(rail){screw(10,28,6,1);screw(182,28,6,-1)}
else for(let x of [16,176])for(let y of [16,184])screw(x,y,8,x==y-8?-1:1)
save(rail?'Rail':'PlateEmgy')}
function put(n,x,y,t=0xffffff){let [w,h,q]=parts[n];area(x,y,w,h,(i,j)=>{let c=q[i+w*j];if(c!=null)return [16,8,0].reduce((v,s)=>v*256+Math.round((c>>s&255)*(t>>s&255)/255),0)})}
start(210,336);p.fill(0xf3e7cf);put('PlateEmgy',9,4)
for(let s of [0,1]){
put(s?'EmgyOn':'EmgyOff',91,36+s*74);put(s?'BtnDown':'BtnUp',81,68+s*74)
let y=212+s*62;put('Rail',9,y);put(s?'PowerOff':'PowerOn',26,y+8)
;[0x589aff,0xff992d,0xff352b,0xc365ff,0x45ff71,0xffffff].forEach((t,i)=>{put(s?'KeyDown':'KeyUp',52+22*i,y+8);put(s?'LensLit':'LensUnlit',52+22*i,y+8,t)})}
let q=p;start(630,1008);area(0,0,W,H,(x,y)=>q[Math.floor(y/3)*210+Math.floor(x/3)]);save('preview')

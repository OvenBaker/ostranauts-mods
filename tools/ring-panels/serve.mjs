// Serves the approved copy of the ring's page, for export.mjs and states.mjs. A file in the approved copy is given in place of the
// design site's own, which goes on changing; the rest, such as its font, comes from the site's folder.
import{existsSync,readFileSync}from'node:fs'
import{createServer}from'node:http'
import{basename,extname,join,normalize}from'node:path'
const KIND={'.js':'text/javascript','.html':'text/html','.css':'text/css','.png':'image/png','.ttf':'font/ttf'}
export async function serve(site,approved){
const server=createServer((q,a)=>{
 let path=normalize(decodeURIComponent(new URL(q.url,'http://x').pathname));if(path==='/ring')path='/ring.html'
 const file=[join(approved,basename(path)),join(site,'public',path),join(site,path)].find((f,i)=>(i||path.lastIndexOf('/')===0)&&extname(f)in KIND&&existsSync(f))
 if(!file){a.writeHead(404);a.end();return}a.writeHead(200,{'content-type':KIND[extname(file)]});a.end(readFileSync(file))})
await new Promise(ok=>server.listen(0,'127.0.0.1',ok))
return{at:`http://127.0.0.1:${server.address().port}/ring#test`,close:()=>server.close()}
}

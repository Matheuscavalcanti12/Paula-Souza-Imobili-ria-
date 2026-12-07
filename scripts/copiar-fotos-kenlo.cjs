// Copia fotos antigas para uploads e registra o resultado para retomada.
const fs = require('fs');
const path = require('path');
const https = require('https');
const crypto = require('crypto');

const root = path.resolve(__dirname, '..');
const catalogPath = path.join(root, 'Data', 'properties.json');
const output = path.join(root, 'wwwroot', 'uploads', 'migracao-kenlo');
const manifest = path.join(root, 'Data', 'fotos-kenlo-manifesto.ndjson');
fs.mkdirSync(output, {recursive:true});
const properties = JSON.parse(fs.readFileSync(catalogPath, 'utf8'));
const urls = [...new Set(properties.flatMap(p=>p.photos||[]).filter(u=>{try{return new URL(u).hostname==='img.kenlo.io'}catch{return false}}))];
const digest = u=>crypto.createHash('sha256').update(u).digest('hex');
const filename = u=>`${digest(u)}.jpg`;
function valid(file){try{const fd=fs.openSync(file,'r'), head=Buffer.alloc(3);const count=fs.readSync(fd,head,0,3,0);fs.closeSync(fd);return count===3&&head[0]===0xff&&head[1]===0xd8&&head[2]===0xff&&fs.statSync(file).size>1000}catch{return false}}
function get(url,redirects=0){return new Promise((resolve,reject)=>{const request=https.get(url,{timeout:30000,headers:{'User-Agent':'PaulaSouzaCatalogMigration/1.0'}},res=>{
 if([301,302,303,307,308].includes(res.statusCode)&&res.headers.location&&redirects<3){const next=new URL(res.headers.location,url);res.resume();if(next.hostname!=='img.kenlo.io'||next.protocol!=='https:')return reject(new Error('Redirecionamento fora da origem permitida'));return resolve(get(next.href,redirects+1));}
 if(res.statusCode!==200){res.resume();return reject(new Error(`HTTP ${res.statusCode}`));}
 let size=0;const chunks=[];res.on('data',c=>{size+=c.length;if(size>20*1024*1024){request.destroy(new Error('Imagem excede 20 MB'));return}chunks.push(c)});res.on('end',()=>resolve(Buffer.concat(chunks)));res.on('error',reject);
 });request.on('timeout',()=>request.destroy(new Error('Tempo esgotado')));request.on('error',reject);});}
let cursor=0,downloaded=0,skipped=0,failures=0;const errors=[];
async function worker(){while(true){const index=cursor++;if(index>=urls.length)return;const url=urls[index],target=path.join(output,filename(url));if(valid(target)){skipped++;continue;}let error;for(let attempt=1;attempt<=3;attempt++){try{const bytes=await get(url);if(bytes.length<1000||bytes[0]!==0xff||bytes[1]!==0xd8||bytes[2]!==0xff)throw new Error('Conteúdo não é JPEG válido');const temp=target+'.part';fs.writeFileSync(temp,bytes);fs.renameSync(temp,target);fs.appendFileSync(manifest,JSON.stringify({url,file:'/uploads/migracao-kenlo/'+filename(url),bytes:bytes.length})+'\n');downloaded++;error=null;break;}catch(e){error=e;await new Promise(r=>setTimeout(r,attempt*1000));}}if(error){failures++;errors.push({url,error:error.message});}if((downloaded+skipped+failures)%100===0)console.log(`Processadas: ${downloaded+skipped+failures}/${urls.length}; baixadas: ${downloaded}; reaproveitadas: ${skipped}; falhas: ${failures}`);}}
(async()=>{console.log(`Iniciando cópia de ${urls.length} imagens.`);await Promise.all(Array.from({length:8},worker));fs.writeFileSync(path.join(root,'Data','fotos-kenlo-falhas.json'),JSON.stringify(errors,null,2));console.log(JSON.stringify({total:urls.length,downloaded,skipped,failures}));if(failures)process.exitCode=1;})().catch(e=>{console.error(e);process.exitCode=1});

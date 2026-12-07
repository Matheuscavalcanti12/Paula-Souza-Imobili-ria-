// Verifica as cópias e troca os endereços das fotos somente quando estão disponíveis.
const fs=require('fs');
const path=require('path');
const crypto=require('crypto');
const root=path.resolve(__dirname,'..');
const catalog=path.join(root,'Data','properties.json');
const properties=JSON.parse(fs.readFileSync(catalog,'utf8'));
const pending=[];let converted=0;const copy=JSON.parse(JSON.stringify(properties));
for(const property of copy){property.photos=(property.photos||[]).map(url=>{
 let host;try{host=new URL(url).hostname}catch{return url}if(host!=='img.kenlo.io')return url;
 const name=crypto.createHash('sha256').update(url).digest('hex')+'.jpg';const file=path.join(root,'wwwroot','uploads','migracao-kenlo',name);
 try{const fd=fs.openSync(file,'r');const header=Buffer.alloc(3);const n=fs.readSync(fd,header,0,3,0);fs.closeSync(fd);if(n!==3||header[0]!==0xff||header[1]!==0xd8||header[2]!==0xff||fs.statSync(file).size<1000)throw Error('arquivo inválido');}catch{pending.push({code:property.code,url});return url;}
 converted++;return '/uploads/migracao-kenlo/'+name;
});}
console.log(JSON.stringify({properties:copy.length,photosToLocalize:converted,missing:pending.length},null,2));
if(process.argv.includes('--apply')){if(pending.length)throw Error('Há fotos pendentes; o catálogo não foi alterado.');const backup=catalog+'.antes-das-fotos-locais-'+Date.now()+'.bak';fs.copyFileSync(catalog,backup,fs.constants.COPYFILE_EXCL);const temp=catalog+'.fotos.tmp';fs.writeFileSync(temp,JSON.stringify(copy,null,2)+'\n');fs.renameSync(temp,catalog);console.log('Catálogo atualizado. Backup: '+backup);}

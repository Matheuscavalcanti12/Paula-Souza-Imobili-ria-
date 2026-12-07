// Lê as páginas guardadas e prepara ou aplica a importação sem substituir códigos existentes.
const fs = require('fs');
const path = require('path');
const directories = ['kenlo-importacao','kenlo-importacao-conferencia'].map(x=>path.join('Data',x)).filter(fs.existsSync);
const files = directories.flatMap(directory=>fs.readdirSync(directory).filter(x=>/^pagina-\d+\.html$/.test(x)).sort().map(x=>path.join(directory,x)));
function embedded(html) {
 const marker='})({"settings":'; const index=html.indexOf(marker); if(index<0) throw new Error('Dados incorporados não encontrados');
 const start=index+3; let depth=0, quoted=false, escaped=false;
 for(let i=start;i<html.length;i++){const c=html[i];if(quoted){if(escaped)escaped=false;else if(c==='\\')escaped=true;else if(c==='"')quoted=false;}else if(c==='"')quoted=true;else if(c==='{')depth++;else if(c==='}'&&!--depth)return JSON.parse(html.slice(start,i+1));}
 throw new Error('Dados incorporados incompletos');
}
const records=[]; const errors=[]; let reported=null; let complete=false;
for(const file of files){try{const html=fs.readFileSync(file,'utf8'); const data=embedded(html).settings.listings; if(!Array.isArray(data.data))throw new Error('Lista ausente'); if(reported===null)reported=data.count; records.push(...data.data); if(!html.includes('class="btn btn-md btn-primary btn-next"'))complete=true;}catch(e){errors.push(`${file}: ${e.message}`)}}
const unique=new Map();for(const r of records){if(r.property_full_reference && !unique.has(r.property_full_reference)) unique.set(r.property_full_reference,r);}
const sample=[...unique.values()];
const existingPath=path.join('Data','properties.json'); const existing=JSON.parse(fs.readFileSync(existingPath,'utf8'));const known=new Set(existing.map(x=>x.code.toUpperCase()));
const types={APARTMENT:'Apartamento',HOUSE:'Casa',STUDIO_APARTMENT:'Kitnet',ROOM:'Sala',HALL:'Salão',ANNEX:'Edícula',BUSINESS:'Loja',SHED:'Barracão',OUTHOUSE:'Galpão',LAND:'Terreno',SMALL_FARM:'Chácara',FARM:'Fazenda',SMALLHOLDING:'Sítio',TWO_STORY_HOUSE:'Sobrado',POINT:'Ponto',DUPLEX_APARTMENT:'Apartamento duplex',RANCH:'Rancho',AREA:'Área',BUILDING:'Prédio',OFFICE_FLOOR:'Conjunto'};
const first=x=>Array.isArray(x)?Number(x[0]||0):Number(x||0);
const converted=[];
for(const r of sample){try{
 if(known.has(r.property_full_reference.toUpperCase()))continue;
 if(!types[r.property_type])throw Error('Tipo desconhecido: '+r.property_type);
 const purposes=Array.isArray(r.property_purposes)?r.property_purposes:[r.property_purposes];if(!purposes.includes('FOR_SALE')&&!purposes.includes('FOR_RENT'))throw Error('Finalidade desconhecida');
 if(!r.city || !r.property_full_reference || !r.url)throw Error('Faltam dados essenciais');
 const sale=purposes.includes('FOR_SALE'),rent=purposes.includes('FOR_RENT');
 const photos=(r.photos||[]).filter(p=>p.photo_type==='LISTING' && typeof p.picture_full==='string' && p.picture_full.startsWith('https://img.kenlo.io/')).map(p=>p.picture_full);
 const item={code:r.property_full_reference,title:r.website_title||r.heading1||types[r.property_type],purpose:sale?'Venda':'Locação',type:types[r.property_type],city:r.city,district:r.neighborhood_display||r.neighborhood||'',region:'',condo:r.condo_name||'',price:first(sale?r.sale_price:r.rent_price),area:first(r.area),bedrooms:first(r.bedrooms),bathrooms:first(r.bathrooms),parking:first(r.garages),description:r.listing_description||'',photos:[...new Set(photos)],featured:false,sourceUrl:new URL(r.url,'https://www.imobiliariabauru.com.br').href,status:'Publicado',suites:first(r.suites),condoFee:r.condo_fees>0?r.condo_fees:null,propertyTax:r.property_tax>0?r.property_tax:null,propertyTaxPeriod:r.property_tax_payment||'',additionalPurpose:sale&&rent?'Locação':'',rentPrice:sale&&rent?first(r.rent_price):null,amenities:r.amenities||[],sourceUpdatedAt:r.updated_at||'',condoDescription:r.condo_description||'',videoUrl:r.video_url||''};
 if(!Number.isFinite(item.price)||!Number.isFinite(item.area))throw Error('Valor numérico inválido');converted.push(item);
}catch(e){errors.push(`${r.property_full_reference||'?'}: ${e.message}`)}}
const stats={pages:files.length,reported,entries:records.length,unique:unique.size,complete,existing:existing.length,alreadyPresent:sample.length-converted.length,importable:converted.length,withoutPhotos:converted.filter(x=>!x.photos.length).length,errors};console.log(JSON.stringify(stats,null,2));
if(process.argv.includes('--apply')){if(!complete||errors.length||unique.size<reported)throw Error('Importação incompleta; nenhum arquivo alterado.');const backup=existingPath+'.antes-da-importacao-'+Date.now()+'.bak';fs.copyFileSync(existingPath,backup,fs.constants.COPYFILE_EXCL);const tmp=existingPath+'.import.tmp';fs.writeFileSync(tmp,JSON.stringify([...existing,...converted],null,2)+'\n');fs.renameSync(tmp,existingPath);console.log(`Importação concluída. Backup: ${backup}`);}

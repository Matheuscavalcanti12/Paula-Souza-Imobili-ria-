// Inspeciona os metadados de uma amostra histórica de anúncio.
const fs=require('fs');
const s=fs.readFileSync(require('path').join(__dirname,'../../Data/kenlo-importacao/amostras/kenlo-detalhe.html'),'utf8');
for(const m of s.matchAll(/<script[^>]*type=["']?application\/ld\+json["']?[^>]*>([\s\S]*?)<\/script>/g)){try{console.log(JSON.stringify(JSON.parse(m[1]),null,2).slice(0,7000))}catch{}}
for(const term of ['property-description','description-content','detail-characteristics','property-features','detail-features','detail-value','digital-result']) {let i=s.indexOf(term); console.log(term,i,i>=0?s.slice(i-120,i+900):'')}

// Converte os atalhos de categorias e localidades para buscas no catálogo local.
const fs=require('fs');const p='Views/Shared/_ExploreLinks.cshtml';let source=fs.readFileSync(p,'utf8');
const typeMap={'edicula':'Edícula','apartamento':'Apartamento','area':'Área','predio':'Prédio','loja':'Loja','apartamento-duplex':'Apartamento duplex','fazenda':'Fazenda','salao':'Salão','casa':'Casa','terreno':'Terreno','conjunto':'Conjunto','galpao':'Galpão','ponto':'Ponto','rancho':'Rancho','sala':'Sala','barracao':'Barracão','sitio':'Sítio','chacara':'Chácara','kitnet':'Kitnet','sobrado':'Sobrado'};
let group=-1;source=source.replace(/<details><summary>|<a href="https:\/\/www\.imobiliariabauru\.com\.br\/imoveis\/([^"]+)">([^<]+)<\/a>/g,(match,original,label)=>{
 if(match.startsWith('<details>')){group++;return match;}
 let query;if(group===0){let [operation,slug]=original.split('/');let type=typeMap[slug];if(!type)throw Error('Tipo não mapeado: '+slug);query=`purpose=${encodeURIComponent(operation==='a-venda'?'Venda':'Locação')}&type=${encodeURIComponent(type)}`;}
 else if(group===3)query=`city=${encodeURIComponent(label)}`;
 else {let i=label.lastIndexOf(' - ');if(i<0)throw Error('Local sem cidade: '+label);query=`location=${encodeURIComponent(label.slice(0,i))}&city=${encodeURIComponent(label.slice(i+3))}`;}
 return `<a href="/imoveis?${query.replace(/&/g,'&amp;')}">${label}</a>`;
});fs.writeFileSync(p,source);console.log('Atalhos vinculados ao catálogo local.');

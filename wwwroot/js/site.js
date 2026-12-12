// Interações compartilhadas: menu, galeria, favoritos sincronizados e máscara monetária.
const menu = document.querySelector('.menu');
const nav = document.querySelector('#nav');
function setMenu(open) { if (!menu || !nav) return; menu.setAttribute('aria-expanded', String(open)); nav.hidden = !open; nav.classList.toggle('open', open); document.body.classList.toggle('menu-open', open); }
menu?.addEventListener('click', () => setMenu(menu.getAttribute('aria-expanded') !== 'true'));
document.addEventListener('keydown', e => { if (e.key === 'Escape' && menu?.getAttribute('aria-expanded') === 'true') { setMenu(false); menu.focus(); } });
document.querySelectorAll('[data-photo]').forEach(b=>b.addEventListener('click',()=>document.querySelector('#main-photo').src=b.dataset.photo));
document.querySelectorAll('[data-whatsapp-form]').forEach(form=>form.addEventListener('submit',event=>{event.preventDefault();const data=new FormData(form);const message=[data.get('message'),`Nome: ${data.get('name')}`,`Telefone: ${data.get('phone')}`,`E-mail: ${data.get('email')||'não informado'}`].filter(Boolean).join('\\n');location.href=`https://wa.me/5514981673727?text=${encodeURIComponent(message)}`;}));
document.querySelectorAll('[data-contact-tab]').forEach(tab=>tab.addEventListener('click',()=>{const target=tab.dataset.contactTab;document.querySelectorAll('[data-contact-tab]').forEach(item=>{const active=item===tab;item.classList.toggle('is-active',active);item.setAttribute('aria-selected',String(active));});document.querySelectorAll('[data-contact-panel]').forEach(panel=>{const active=panel.dataset.contactPanel===target;panel.classList.toggle('is-active',active);panel.hidden=!active;});}));
document.querySelector('#share')?.addEventListener('click',async()=>{try{await navigator.clipboard.writeText(location.href);document.querySelector('#share-status').textContent='Link copiado.'}catch{document.querySelector('#share-status').textContent='Copie o endereço na barra do navegador.'}});
document.querySelectorAll('.photo img, .gallery img').forEach(img=>{const fallback=()=>{if(!img.src.endsWith('/images/unavailable.svg')) img.src='/images/unavailable.svg';};img.addEventListener('error',fallback);if(img.complete&&!img.naturalWidth)fallback();});

// Favoritos persistem exclusivamente na conta do cliente, no PostgreSQL.
let favorites = new Set();
let accountFavorites = null;
const csrf = document.querySelector('#csrf-form input[name="__RequestVerificationToken"]')?.value;
const favoriteButtons = document.querySelectorAll('[data-favorite-code]');
const favoriteSync = favoriteButtons.length ? fetch('/conta/favoritos.json').then(response => response.ok ? response.json().then(codes => { accountFavorites = new Set(codes); favorites = accountFavorites; }) : null).catch(() => null) : Promise.resolve();
favoriteButtons.forEach(button=>{
  const code=button.dataset.favoriteCode;
  const update=()=>{const active=favorites.has(code);button.classList.toggle('is-favorite',active);button.setAttribute('aria-pressed',String(active));button.textContent=button.classList.contains('detail-favorite')?(active?'★ Favoritado':'☆ Favoritar'):(active?'★':'☆');};
  update();
  button.addEventListener('click',async event=>{event.preventDefault();event.stopPropagation();await favoriteSync;if(!accountFavorites){location.href='/conta/login?returnUrl='+encodeURIComponent(location.pathname+location.search);return;}const active=favorites.has(code);const response=await fetch(`/conta/favoritos/${encodeURIComponent(code)}`,{method:active?'DELETE':'POST',headers:{'RequestVerificationToken':csrf||''}});if(response.status===401||response.status===403){location.href='/conta/login?returnUrl='+encodeURIComponent(location.pathname+location.search);return;}if(response.ok){if(active)favorites.delete(code);else favorites.add(code);}update();});
});

// Máscara monetária brasileira: permite digitar valores sem apagar zeros ou separadores manualmente.
const numericParts = value => { const raw=value.trim().replace(/\s/g,''); const comma=raw.lastIndexOf(','); const dots=[...raw].reduce((total,char)=>total+(char==='.'?1:0),0); const lastDot=raw.lastIndexOf('.'); const dotIsDecimal=comma<0&&dots===1&&lastDot>=0&&raw.length-lastDot-1<=2; const separator=comma>=0?',':(dotIsDecimal?'.':null); return { integer:separator?raw.slice(0,raw.lastIndexOf(separator)):raw, fraction:separator?raw.slice(raw.lastIndexOf(separator)+1):'' }; };
const formatPriceInput = (input, complete = false) => { const value=input.value.trim(); if(!value||/^0([,.]0{1,2})?$/.test(value)){input.value='';return;} const parts=numericParts(value); let integer=parts.integer.replace(/\D/g,'').replace(/^0+(?=\d)/,'')||'0'; let cents=parts.fraction.replace(/\D/g,'').slice(0,2); integer=integer.replace(/\B(?=(\d{3})+(?!\d))/g,'.'); input.value=integer+(parts.fraction||complete?','+cents.padEnd(2,'0'):''); };
const sanitizeNumericInput=input=>{const value=input.value.replace(/[^0-9,.]/g,'');if(value!==input.value){const caret=input.selectionStart??value.length;input.value=value;input.setSelectionRange(Math.min(caret,value.length),Math.min(caret,value.length));}};
const formatWhileTyping=input=>{sanitizeNumericInput(input);if(/[,.]$/.test(input.value))return;const caret=input.selectionStart??input.value.length;const digitsBefore=(input.value.slice(0,caret).match(/\d/g)||[]).length;formatPriceInput(input);let position=0,digits=0;while(position<input.value.length&&digits<digitsBefore){if(/\d/.test(input.value[position]))digits++;position++;}input.setSelectionRange(position,position);};
const normalizePriceInput = input => { const parts=numericParts(input.value); const value=`${parts.integer.replace(/\D/g,'')||'0'}.${parts.fraction.replace(/\D/g,'')||'0'}`; const number=Number(value); input.value=Number.isFinite(number)&&number>0 ? number.toLocaleString('pt-BR',{useGrouping:false,minimumFractionDigits:0,maximumFractionDigits:2}) : ''; };
document.querySelectorAll('[data-price-input]').forEach(input=>{if(/^0([,.]0{1,2})?$/.test(input.value))input.value='';else formatPriceInput(input,true);input.addEventListener('focus',()=>{if(/^0([,.]0{1,2})?$/.test(input.value))input.value='';});input.addEventListener('input',()=>formatWhileTyping(input));input.addEventListener('blur',()=>formatPriceInput(input,true));input.form?.addEventListener('submit',()=>normalizePriceInput(input));});
document.querySelectorAll('form.property-form').forEach(form=>form.addEventListener('submit',()=>{['Price','Area','Bedrooms','Suites','Bathrooms','Parking'].forEach(name=>{const input=form.querySelector(`[name="${name}"]`);if(input&&!input.value.trim())input.value='0';});}));

// Consentimento: o cookie de medição só é criado após escolha explícita do visitante.
const cookieConsent = document.querySelector('#cookie-consent');
let consentShownThisSession = false;
try { consentShownThisSession = sessionStorage.getItem('paula_cookie_prompt_v1') === 'shown'; } catch {}
if (cookieConsent) cookieConsent.hidden = consentShownThisSession;
document.querySelectorAll('[data-cookie-choice]').forEach(button=>button.addEventListener('click',()=>{
  const choice = button.dataset.cookieChoice === 'analytics' ? 'analytics' : 'essential';
  try { sessionStorage.setItem('paula_cookie_prompt_v1', 'shown'); } catch {}
  document.cookie = `paula_cookie_consent_v7=${choice}; Max-Age=315360000; Path=/; SameSite=Lax${location.protocol === 'https:' ? '; Secure' : ''}`;
  if (cookieConsent) cookieConsent.hidden = true;
}));
document.querySelectorAll('[data-cookie-open]').forEach(button=>button.addEventListener('click',()=>{if(cookieConsent){cookieConsent.hidden=false;cookieConsent.scrollIntoView({block:'nearest'});}}));

// A faixa de localização funciona como acordeão: apenas um campo pode permanecer aberto.
document.querySelectorAll('.visual-discovery-field').forEach(field=>field.addEventListener('toggle',()=>{
  if(!field.open)return;
  document.querySelectorAll('.visual-discovery-field').forEach(other=>{if(other!==field)other.open=false;});
}));

// Seleção do comparador: executada no arquivo externo permitido pela CSP.
const compareForm=document.querySelector('#compare-selection');
if(compareForm){const boxes=[...compareForm.querySelectorAll('[data-compare-select]')],hidden=compareForm.querySelector('#compare-codes'),submit=compareForm.querySelector('#compare-submit'),count=compareForm.querySelector('#compare-count');const updateCompare=()=>{const selected=boxes.filter(x=>x.checked);boxes.forEach(x=>{x.disabled=!x.checked&&selected.length>=3;});hidden.value=selected.map(x=>x.value).join(',');count.textContent=`${selected.length} de 3 selecionados`;submit.disabled=selected.length<2;};boxes.forEach(x=>x.addEventListener('change',updateCompare));updateCompare();}

// Simulador de financiamento executado no arquivo externo permitido pela CSP.
const financeForm=document.querySelector('#finance-form');
if(financeForm){const result=financeForm.parentElement.querySelector('#finance-result');financeForm.addEventListener('submit',event=>{event.preventDefault();const value=Number(document.querySelector('#finance-property').value),down=Number(document.querySelector('#finance-down').value),years=Number(document.querySelector('#finance-years').value),annual=Number(document.querySelector('#finance-rate').value),principal=value-down,months=years*12,monthly=annual/100/12,payment=monthly===0?principal/months:principal*monthly*Math.pow(1+monthly,months)/(Math.pow(1+monthly,months)-1);result.textContent=principal>0?`Valor financiado: ${principal.toLocaleString('pt-BR',{style:'currency',currency:'BRL'})} · Parcela estimada: ${payment.toLocaleString('pt-BR',{style:'currency',currency:'BRL'})} por ${months} meses.`:'A entrada deve ser menor que o valor do imóvel.';});}

// Campos específicos de apartamento aparecem somente para tipos verticais.
const propertyType=document.querySelector('[data-property-type]');
const updateApartmentFields=()=>{if(!propertyType)return;const apartment=['Apartamento','Apartamento em condomínio','Apartamento duplex'].includes(propertyType.value);document.querySelectorAll('.apartment-only').forEach(field=>{field.hidden=!apartment;field.querySelectorAll('input,select').forEach(input=>{input.disabled=!apartment;});});};
propertyType?.addEventListener('change',updateApartmentFields); updateApartmentFields();
const codeField=document.querySelector('[name="Code"]');
if(codeField){codeField.readOnly=true;codeField.placeholder='Gerado automaticamente ao salvar';}

// Sugestão formal de descrição baseada exclusivamente nos dados preenchidos no cadastro.
const descriptionField=document.querySelector('[name="Description"]');
const suggestionField=document.querySelector('[data-description-suggestion]');
const generateSuggestion=document.querySelector('[data-description-generate]');
const useSuggestion=document.querySelector('[data-description-use]');
const readNumber=name=>document.querySelector(`[name="${name}"]`)?.value.trim()||'';
const pluralize=(value,singular,plural)=>`${value} ${Number(value)===1?singular:plural}`;
const joinNatural=items=>{const values=items.filter(Boolean);return values.length===0?'os dados informados':values.length===1?values[0]:values.length===2?`${values[0]} e ${values[1]}`:`${values.slice(0,-1).join(', ')} e ${values.at(-1)}`;};
const buildDescriptionSuggestion=()=>{
  const originalTitle=document.querySelector('[name="Title"]')?.value.trim()||'';
  const normalize=value=>value.normalize('NFD').replace(/[\u0300-\u036f]/g,'').toLowerCase();
  const titleKey=normalize(originalTitle);
  const type=document.querySelector('[data-property-type]')?.value.trim()||'Imóvel';
  const typeLower=type.toLowerCase();
  const classification=/comercial|sala/.test(typeLower)?'comercial':'residencial';
  const purpose=document.querySelector('[name="Purpose"]')?.value||'';
  const city=readNumber('City');
  const district=readNumber('District');
  const area=readNumber('Area');
  const landArea=readNumber('LandArea');
  const bedrooms=readNumber('Bedrooms');
  const suites=readNumber('Suites');
  const bathrooms=readNumber('Bathrooms');
  const parking=readNumber('Parking');
  const condo=readNumber('Condo');
  const amenities=[...document.querySelectorAll('[name="Amenities"]:checked')].map(x=>x.value).filter(Boolean);
  const titleLabels=[];
  const titleNotes=[];
  const hasAmenity=name=>amenities.some(item=>normalize(item)===normalize(name));
  if(titleKey.includes('alto padrao')){titleLabels.push('classificação Alto Padrão');titleNotes.push(`A classificação Alto Padrão presente ${district?`no ${district}`:'na localização informada'} orienta uma apresentação mais sofisticada, sempre respeitando as características cadastradas.`);}
  if(titleKey.includes('residencia terrea')||titleKey.includes('casa terrea')){titleLabels.push('residência térrea');titleNotes.push('A configuração de residência térrea valoriza a distribuição dos ambientes em um único pavimento.');}
  if(titleKey.includes('sobrado')){titleLabels.push('configuração em pavimentos');titleNotes.push('A configuração de sobrado destaca a distribuição dos ambientes em pavimentos distintos.');}
  if(titleKey.includes('condominio fechado')){titleLabels.push('condomínio fechado');titleNotes.push(hasAmenity('Portaria')?'A condição de condomínio fechado valoriza a privacidade e a infraestrutura informadas no cadastro.':'O título informa condomínio fechado; os itens de infraestrutura e as regras devem ser confirmados com a equipe.');}
  if(titleKey.includes('piscina')){titleLabels.push('piscina');titleNotes.push(hasAmenity('Piscina')?'A piscina integra os diferenciais cadastrados e amplia as possibilidades de lazer.':'O título destaca piscina; a disponibilidade e as condições de uso devem ser confirmadas com a equipe.');}
  if(titleKey.includes('espaco gourmet')){titleLabels.push('espaço gourmet');titleNotes.push('O espaço gourmet mencionado no título valoriza os momentos de convivência; os itens que o compõem devem ser confirmados no atendimento.');}
  if(titleKey.includes('mobiliado')){titleLabels.push('ambientes mobiliados');titleNotes.push(hasAmenity('Mobiliado')?'Os ambientes mobiliados cadastrados oferecem praticidade para a ocupação.':'O título informa imóvel mobiliado; os móveis e itens efetivamente inclusos devem ser confirmados na negociação.');}
  if(titleKey.includes('lancamento')){titleLabels.push('condição de lançamento');titleNotes.push('A condição de lançamento informada no título está sujeita à confirmação de vigência e disponibilidade.');}
  if(titleKey.includes('porteira fechada')){titleLabels.push('porteira fechada');titleNotes.push('A condição de porteira fechada deve considerar somente os móveis e itens efetivamente inclusos na negociação, a confirmar com a equipe.');}
  if(titleKey.includes('reformado')){titleLabels.push('imóvel reformado');titleNotes.push('O título informa que o imóvel foi reformado; os detalhes das melhorias realizadas devem ser confirmados no atendimento.');}
  if(titleKey.includes('terreno')){titleLabels.push('terreno');titleNotes.push(landArea?'As dimensões do terreno estão destacadas nas características do imóvel; as possibilidades construtivas dependem da legislação aplicável.':'O título identifica um terreno; as dimensões e possibilidades construtivas devem ser confirmadas no cadastro e na legislação aplicável.');}
  if(titleKey.includes('comercial')){titleLabels.push('uso comercial');titleNotes.push('A comunicação deste anúncio considera a finalidade comercial e as possibilidades de uso do imóvel, sujeitas à confirmação documental.');}
  if(titleKey.includes('venda')) titleNotes.push('A comunicação é direcionada à aquisição do imóvel.');
  if(titleKey.includes('locacao')) titleNotes.push('A comunicação é direcionada ao futuro locatário.');
  const neighborhood=district||city||'região não informada';
  const location=[district,city].filter(Boolean).join(', ');
  const locationPhrase=district&&city&&normalize(district)!==normalize(city)?`no ${district}, em ${city}`:city?`em ${city}`:`no ${neighborhood}`;
  const attributes=[];
  if(area) attributes.push(`${area} m² de área construída`);
  if(landArea) attributes.push(`${landArea} m² de área do terreno`);
  if(bedrooms) attributes.push(pluralize(bedrooms,'dormitório','dormitórios'));
  if(suites) attributes.push(pluralize(suites,'suíte','suítes'));
  if(bathrooms) attributes.push(pluralize(bathrooms,'banheiro','banheiros'));
  if(parking) attributes.push(`${parking} ${Number(parking)===1?'vaga':'vagas'} de garagem`);
  attributes.push(...amenities);
  attributes.push(...titleLabels);
  const principal=amenities[0]||titleLabels[0]||(area?`${area} m² de área construída`:condo?`localização no condomínio ${condo}`:'configuração compatível com os dados informados');
  const benefits=[];
  if(area||bedrooms) benefits.push('conforto');
  if(bathrooms||amenities.length) benefits.push('funcionalidade');
  if(parking||district) benefits.push('praticidade no dia a dia');
  if(!benefits.length) benefits.push('uma configuração coerente com os dados informados');
  const environment=amenities.length?amenities.slice(0,5).join(', '):'ambientes dimensionados conforme as informações cadastradas';
  let text=`# ${originalTitle||`${type} ${classification} com ${principal} – ${neighborhood}`}\n\n`;
  text+=`Conheça este(a) ${typeLower}, localizado(a) ${locationPhrase}, que reúne ${joinNatural(attributes.slice(0,5))}, proporcionando ${joinNatural(benefits)}.\n\n`;
  text+=`Com ambientes que incluem ${environment}, o imóvel oferece uma configuração que valoriza o conforto, a funcionalidade e a praticidade no dia a dia.\n\n`;
  text+='Características do imóvel:\n';
  if(area) text+=`- Área construída: ${area} m²;\n`;
  if(landArea) text+=`- Área do terreno: ${landArea} m²;\n`;
  if(bedrooms) text+=`- ${bedrooms} ${Number(bedrooms)===1?'dormitório':'dormitórios'}${suites?`, sendo ${suites} ${Number(suites)===1?'suíte':'suítes'}`:''};\n`;
  if(bathrooms) text+=`- ${bathrooms} ${Number(bathrooms)===1?'banheiro':'banheiros'};\n`;
  if(parking) text+=`- ${parking} ${Number(parking)===1?'vaga':'vagas'} de garagem;\n`;
  amenities.forEach(item=>{text+=`- ${item};\n`;});
  text+='\nDiferenciais:\n\n';
  text+=titleNotes.length?`${titleNotes.join(' ')} `:'';
  text+=amenities.length||condo?`O imóvel conta com ${amenities.length?joinNatural(amenities):'a localização informada'}${amenities.length&&condo?` e está localizado no condomínio ${condo}`:!amenities.length&&condo?` no condomínio ${condo}`:''}.\n\n`:'Os diferenciais serão confirmados conforme as informações complementares do cadastro.\n\n';
  text+='Localização:\n\n';
  text+=location?`Situado ${locationPhrase}. Consulte a equipe para obter informações específicas sobre os serviços e acessos da região.\n\n`:'A localização será complementada após o preenchimento dos dados do imóvel.\n\n';
  text+='Conheça de perto todos os diferenciais deste imóvel. Entre em contato com a Paula Souza Imobiliária e agende sua visita.';
  return text;
};
if(descriptionField && suggestionField && generateSuggestion){
  generateSuggestion.addEventListener('click',()=>{suggestionField.value=buildDescriptionSuggestion();useSuggestion.disabled=!suggestionField.value;});
  useSuggestion?.addEventListener('click',()=>{if(!suggestionField.value)return;descriptionField.value=suggestionField.value;descriptionField.dispatchEvent(new Event('input',{bubbles:true}));});
}

// Valores decimais também aceitam ponto ou vírgula nos formulários de proprietário e administração.
document.querySelectorAll('input[name="Area"],input[name="TotalArea"],input[name="LandArea"],input[name="Price"],input[name="RentPrice"],input[name="CondoFee"],input[name="PropertyTax"]').forEach(input=>{if(input.matches('[data-price-input]'))return;input.dataset.priceInput='true';formatPriceInput(input,true);input.addEventListener('input',()=>formatWhileTyping(input));input.addEventListener('blur',()=>formatPriceInput(input,true));input.form?.addEventListener('submit',()=>normalizePriceInput(input));});

// Grupos de armários e pisos: as opções ficam recolhidas dentro do próprio item.
const amenitySubgroups={
  'Armários':['Quartos','Cozinha','Banheiros','Área de serviço','Sala de estar'],
  'Piso':['Cerâmico','Porcelanato','Laminado','Vinílico','Madeira','Cimento queimado','Ladrilho hidráulico','Pedra natural']
};
Object.entries(amenitySubgroups).forEach(([group,options])=>{
  const input=[...document.querySelectorAll('input[name="Amenities"]')].find(item=>item.value===group);
  const parent=input?.closest('label');
  if(!input||!parent||parent.parentElement.querySelector(`[data-amenity-options="${group}"]`))return;
  const wrapper=document.createElement('div');wrapper.className='amenity-group';parent.parentElement.insertBefore(wrapper,parent);wrapper.appendChild(parent);
  input.removeAttribute('name');input.dataset.amenityToggle=group;
  const optionsBox=document.createElement('div');optionsBox.className='amenity-suboptions';optionsBox.dataset.amenityOptions=group;optionsBox.hidden=!input.checked;
  options.forEach(option=>{const optionLabel=document.createElement('label');optionLabel.className='check-label';const optionInput=document.createElement('input');optionInput.type='checkbox';optionInput.name='Amenities';optionInput.value=`${group} - ${option}`;optionLabel.append(optionInput,` ${option}`);optionsBox.appendChild(optionLabel);});
  wrapper.appendChild(optionsBox);input.addEventListener('change',()=>{optionsBox.hidden=!input.checked;});
});

// Histórico de logradouros e proprietários disponível no cadastro administrativo.
if(location.pathname.startsWith('/admin/novo')||location.pathname.startsWith('/admin/editar/')){
  fetch('/admin/cadastros.json').then(response=>response.ok?response.json():null).then(history=>{
    if(!history)return;
    const street=document.querySelector('[name="Street"]');
    if(street&&history.streets?.length){const list=document.createElement('datalist');list.id='street-history';history.streets.forEach(value=>{const option=document.createElement('option');option.value=value;list.appendChild(option);});document.body.appendChild(list);street.setAttribute('list',list.id);}
    const owner=document.querySelector('[name="OwnerName"]');
    if(owner&&history.owners?.length){const list=document.createElement('datalist');list.id='owner-history';history.owners.forEach(item=>{const option=document.createElement('option');option.value=item.name;option.dataset.phone=item.phone||'';option.dataset.email=item.email||'';list.appendChild(option);});document.body.appendChild(list);owner.setAttribute('list',list.id);owner.addEventListener('change',()=>{const option=[...list.options].find(item=>item.value.toLowerCase()===owner.value.trim().toLowerCase());if(!option)return;const phone=document.querySelector('[name="OwnerPhone"]'),email=document.querySelector('[name="OwnerEmail"]');if(phone&&!phone.value)phone.value=option.dataset.phone||'';if(email&&!email.value)email.value=option.dataset.email||'';});}
  }).catch(()=>{});
}

// Seleção discreta da foto de capa antes do envio.
const imageInput=document.querySelector('input[type="file"][name="Images"]');
if(imageInput){
  const form=imageInput.form;
  let coverField=form?.querySelector('[name="CoverPhotoIndex"]');
  if(form&&!coverField){coverField=document.createElement('input');coverField.type='hidden';coverField.name='CoverPhotoIndex';coverField.value='0';form.appendChild(coverField);}
  const existingPhotos=[...document.querySelectorAll('.admin-photos img')];
  const preview=document.createElement('div');preview.className='selected-photo-preview';
  const previewTitle=document.createElement('strong');previewTitle.className='selected-photo-title';previewTitle.textContent='Fotos selecionadas';
  const previewGrid=document.createElement('div');previewGrid.className='selected-photo-grid';preview.append(previewTitle,previewGrid);
  const wrapper=document.createElement('label');wrapper.className='cover-photo-select';wrapper.textContent='Foto de capa';
  const select=document.createElement('select');select.name='cover-photo-selection';select.innerHTML='<option value="0">Primeira foto selecionada</option>';
  existingPhotos.forEach((img,index)=>{const option=document.createElement('option');option.value=String(index);option.textContent=`Foto atual ${index+1}`;select.appendChild(option);});
  select.value=String(coverField?.value||0);select.addEventListener('change',()=>{if(coverField)coverField.value=select.value;});wrapper.appendChild(select);imageInput.insertAdjacentElement('afterend',preview);imageInput.insertAdjacentElement('afterend',wrapper);
  let selectedFiles=[];
  const renderPreviews=()=>{previewGrid.innerHTML='';while(select.options.length>existingPhotos.length+1)select.lastElementChild.remove();selectedFiles.forEach((file,index)=>{const url=URL.createObjectURL(file);const card=document.createElement('figure');card.className='selected-photo-card';const image=document.createElement('img');image.src=url;image.alt=`Prévia da foto ${index+1}`;const caption=document.createElement('figcaption');caption.textContent=`Foto ${index+1}`;card.append(image,caption);previewGrid.appendChild(card);const option=document.createElement('option');option.value=String(existingPhotos.length+index);option.textContent=`Nova foto ${index+1} — ${file.name}`;select.appendChild(option);});preview.hidden=selectedFiles.length===0;};
  const syncFileInput=()=>{const transfer=new DataTransfer();selectedFiles.forEach(file=>transfer.items.add(file));imageInput.files=transfer.files;};
  imageInput.addEventListener('change',()=>{const incoming=[...imageInput.files];selectedFiles=[...selectedFiles,...incoming.filter(file=>!selectedFiles.some(old=>old.name===file.name&&old.size===file.size&&old.lastModified===file.lastModified))].slice(0,10);syncFileInput();renderPreviews();});
  preview.hidden=true;
}

// Busca CEP: preenche os campos de localização assim que os oito dígitos são informados.
const postalCode=document.querySelector('[name="PostalCode"]');
let lastCep='';
const lookupCep=()=>{const cep=postalCode?.value.replace(/\D/g,'')||'';if(cep.length!==8||cep===lastCep)return;lastCep=cep;if(postalCode)postalCode.value=`${cep.slice(0,5)}-${cep.slice(5)}`;fetch(`https://viacep.com.br/ws/${cep}/json/`).then(response=>response.ok?response.json():null).then(data=>{if(!data||data.erro){lastCep='';return;}const fill=(name,value)=>{const field=document.querySelector(`[name="${name}"]`);if(field&&value)field.value=value;};fill('Street',data.logradouro);fill('District',data.bairro);fill('City',data.localidade);fill('State',data.uf);fill('Region',data.regiao||data.localidade);}).catch(()=>{lastCep='';});};
postalCode?.addEventListener('input',()=>{postalCode.value=postalCode.value.replace(/[^0-9-]/g,'');lookupCep();});
postalCode?.addEventListener('blur',lookupCep);


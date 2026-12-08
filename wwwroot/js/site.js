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
const formatPriceInput = (input, complete = false) => { const value=input.value.trim(); if(!value||/^0([,.]0{1,2})?$/.test(value)){input.value='';return;} const comma=value.indexOf(','); let integer=(comma>=0?value.slice(0,comma):value).replace(/\D/g,'').replace(/^0+(?=\d)/,'')||'0'; let cents=comma>=0?value.slice(comma+1).replace(/\D/g,'').slice(0,2):''; integer=integer.replace(/\B(?=(\d{3})+(?!\d))/g,'.'); input.value=integer+(comma>=0||complete?','+cents.padEnd(2,'0'):''); };
const normalizePriceInput = input => { const value=input.value.replace(/\./g,'').replace(/,/g,'.'); const number=Number(value); input.value=Number.isFinite(number)&&number>0 ? number.toLocaleString('pt-BR',{useGrouping:false,minimumFractionDigits:0,maximumFractionDigits:2}) : ''; };
document.querySelectorAll('[data-price-input]').forEach(input=>{if(/^0([,.]0{1,2})?$/.test(input.value))input.value='';else formatPriceInput(input,true);input.addEventListener('focus',()=>{if(/^0([,.]0{1,2})?$/.test(input.value))input.value='';});input.addEventListener('input',()=>formatPriceInput(input));input.addEventListener('blur',()=>formatPriceInput(input,true));input.form?.addEventListener('submit',()=>normalizePriceInput(input));});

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

// Sugestão local de descrição baseada nos dados já preenchidos no cadastro.
const descriptionField=document.querySelector('[name="Description"]');
if(descriptionField && document.querySelector('[data-property-type]')){const suggest=document.createElement('button');suggest.type='button';suggest.className='outline description-suggest';suggest.textContent='Sugerir sugestão';descriptionField.parentElement.appendChild(suggest);suggest.addEventListener('click',()=>{const type=document.querySelector('[data-property-type]')?.value||'imóvel',city=document.querySelector('[name="City"]')?.value||'sua região',district=document.querySelector('[name="District"]')?.value||'',area=document.querySelector('[name="Area"]')?.value||'',bedrooms=document.querySelector('[name="Bedrooms"]')?.value||'',bathrooms=document.querySelector('[name="Bathrooms"]')?.value||'',amenities=[...document.querySelectorAll('[name="Amenities"]:checked')].map(x=>x.value);descriptionField.value=`${type} localizado em ${district?district+', ':''}${city}. ${area?`São ${area} m²`:''}${bedrooms?` com ${bedrooms} quarto(s)`:''}${bathrooms?`, ${bathrooms} banheiro(s)`:''}. ${amenities.length?`Entre os diferenciais estão ${amenities.join(', ')}.`:'Imóvel com características que podem ser detalhadas pela equipe.'}`.replace(/\s+/g,' ').trim();descriptionField.dispatchEvent(new Event('input',{bubbles:true}));});}


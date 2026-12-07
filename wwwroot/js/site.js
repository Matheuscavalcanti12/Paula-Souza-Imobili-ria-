// Interações compartilhadas: menu, galeria, favoritos sincronizados e máscara monetária.
const menu = document.querySelector('.menu');
const nav = document.querySelector('#nav');
function setMenu(open) { if (!menu || !nav) return; menu.setAttribute('aria-expanded', String(open)); nav.hidden = !open; nav.classList.toggle('open', open); document.body.classList.toggle('menu-open', open); }
menu?.addEventListener('click', () => setMenu(menu.getAttribute('aria-expanded') !== 'true'));
document.addEventListener('keydown', e => { if (e.key === 'Escape' && menu?.getAttribute('aria-expanded') === 'true') { setMenu(false); menu.focus(); } });
document.querySelectorAll('[data-photo]').forEach(b=>b.addEventListener('click',()=>document.querySelector('#main-photo').src=b.dataset.photo));
document.querySelector('#share')?.addEventListener('click',async()=>{try{await navigator.clipboard.writeText(location.href);document.querySelector('#share-status').textContent='Link copiado.'}catch{document.querySelector('#share-status').textContent='Copie o endereço na barra do navegador.'}});
document.querySelectorAll('.photo img, .gallery img').forEach(img=>{const fallback=()=>{if(!img.src.endsWith('/images/unavailable.svg')) img.src='/images/unavailable.svg';};img.addEventListener('error',fallback);if(img.complete&&!img.naturalWidth)fallback();});

// Favoritos persistem na conta do cliente; visitantes continuam com uma experiência local até criarem conta.
const favoriteKey = 'paula-souza-favorites';
let favorites = new Set(JSON.parse(localStorage.getItem(favoriteKey) || '[]'));
let accountFavorites = null;
const csrf = document.querySelector('#csrf-form input[name="__RequestVerificationToken"]')?.value;
const favoriteButtons = document.querySelectorAll('[data-favorite-code]');
const favoriteSync = favoriteButtons.length ? fetch('/conta/favoritos.json').then(response => response.ok ? response.json().then(codes => { accountFavorites = new Set(codes); favorites = accountFavorites; localStorage.setItem(favoriteKey, JSON.stringify([...favorites])); }) : null).catch(() => null) : Promise.resolve();
favoriteButtons.forEach(button=>{
  const code=button.dataset.favoriteCode;
  const update=()=>{const active=favorites.has(code);button.classList.toggle('is-favorite',active);button.setAttribute('aria-pressed',String(active));button.textContent=button.classList.contains('detail-favorite')?(active?'★ Favoritado':'☆ Favoritar'):(active?'★':'☆');};
  update();
  button.addEventListener('click',async event=>{event.preventDefault();event.stopPropagation();await favoriteSync;const active=favorites.has(code);if(accountFavorites){const response=await fetch(`/conta/favoritos/${encodeURIComponent(code)}`,{method:active?'DELETE':'POST',headers:{'RequestVerificationToken':csrf||''}});if(response.status===401||response.status===403){location.href='/conta/login?returnUrl='+encodeURIComponent(location.pathname+location.search);return;}if(response.ok){if(active)favorites.delete(code);else favorites.add(code);}}else{if(active)favorites.delete(code);else favorites.add(code);localStorage.setItem(favoriteKey,JSON.stringify([...favorites]));}update();});
});

// Máscara monetária brasileira: permite digitar valores sem apagar zeros ou separadores manualmente.
const formatPriceInput = (input, complete = false) => { const value=input.value.trim(); if(!value||/^0([,.]0{1,2})?$/.test(value)){input.value='';return;} const comma=value.indexOf(','); let integer=(comma>=0?value.slice(0,comma):value).replace(/\D/g,'').replace(/^0+(?=\d)/,'')||'0'; let cents=comma>=0?value.slice(comma+1).replace(/\D/g,'').slice(0,2):''; integer=integer.replace(/\B(?=(\d{3})+(?!\d))/g,'.'); input.value=integer+(comma>=0||complete?','+cents.padEnd(2,'0'):''); };
const normalizePriceInput = input => { const value=input.value.replace(/\./g,'').replace(/,/g,'.'); const number=Number(value); input.value=Number.isFinite(number)&&number>0 ? number.toLocaleString('pt-BR',{useGrouping:false,minimumFractionDigits:0,maximumFractionDigits:2}) : ''; };
document.querySelectorAll('[data-price-input]').forEach(input=>{if(/^0([,.]0{1,2})?$/.test(input.value))input.value='';else formatPriceInput(input,true);input.addEventListener('focus',()=>{if(/^0([,.]0{1,2})?$/.test(input.value))input.value='';});input.addEventListener('input',()=>formatPriceInput(input));input.addEventListener('blur',()=>formatPriceInput(input,true));input.form?.addEventListener('submit',()=>normalizePriceInput(input));});

// Consentimento: o cookie de medição só é criado após escolha explícita do visitante.
const cookieConsent = document.querySelector('#cookie-consent');
const consentKey = `paula-souza-cookie-consent-v5:${location.host}`;
const storedConsent = localStorage.getItem(consentKey);
const hasValidConsent = storedConsent === 'essential' || storedConsent === 'analytics';
if (cookieConsent) cookieConsent.hidden = hasValidConsent;
document.querySelectorAll('[data-cookie-choice]').forEach(button=>button.addEventListener('click',()=>{
  const choice = button.dataset.cookieChoice === 'analytics' ? 'analytics' : 'essential';
  localStorage.setItem(consentKey, choice);
  document.cookie = `paula_cookie_consent_v5=${choice}; Max-Age=31536000; Path=/; SameSite=Lax${location.protocol === 'https:' ? '; Secure' : ''}`;
  if (cookieConsent) cookieConsent.hidden = true;
}));

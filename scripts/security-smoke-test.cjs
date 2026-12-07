// Exercita controles de segurança usando uma cópia temporária do catálogo.
const fs=require('fs'),os=require('os'),path=require('path'),http=require('http'),crypto=require('crypto'),{spawn,spawnSync}=require('child_process');
const root=path.resolve(__dirname,'..'),temp=fs.mkdtempSync(path.join(os.tmpdir(),'paula-security-'));
fs.mkdirSync(path.join(temp,'Data'),{recursive:true});fs.mkdirSync(path.join(temp,'wwwroot'),{recursive:true});fs.copyFileSync(path.join(root,'Data','properties.json'),path.join(temp,'Data','properties.json'));
const dll=process.env.PAULA_TEST_DLL||path.join(root,'bin','Debug','net8.0','PaulaSouza.preview.dll'),dotnet=process.env.PAULA_TEST_DOTNET||'dotnet',password=crypto.randomBytes(24).toString('hex');
const hash=spawnSync(dotnet,[dll,'--gerar-hash'],{input:password+'\n',encoding:'utf8'}).stdout.replace(/^.*Digite uma senha forte:\s*/,'').trim();
if(!hash.startsWith('AQ'))throw Error('Não foi possível criar a conta isolada.');
const env={...process.env,ASPNETCORE_ENVIRONMENT:'Development',Admin__Users__0__Username:'security-test',Admin__Users__0__PasswordHash:hash};
const child=spawn(dotnet,[dll,'--contentRoot',temp,'--urls','http://127.0.0.1:5095'],{env,stdio:'ignore',windowsHide:true});
const base='http://127.0.0.1:5095';const sleep=ms=>new Promise(r=>setTimeout(r,ms));
function check(ok,message){if(!ok)throw Error(message)}
function cookie(response){return (response.headers.get('set-cookie')||'').split(';')[0]}
function csrf(html){const m=html.match(/name="__RequestVerificationToken" type="hidden" value="([^"]+)"/);if(!m)throw Error('Token antifalsificação ausente');return m[1]}
async function request(url,opts={}){return fetch(base+url,{redirect:'manual',...opts})}
async function run(){
 let login;for(let n=0;n<80;n++){try{login=await request('/admin/login');break}catch{await sleep(250)}}check(login?.status===200,'Login indisponível');
 const antiCookie=cookie(login),token=csrf(await login.text());check(login.headers.get('content-security-policy')?.includes("frame-ancestors 'none'"),'CSP ausente');check(login.headers.get('x-content-type-options')==='nosniff','Cabeçalho nosniff ausente');
 const noCsrf=await request('/admin/login',{method:'POST',headers:{'Content-Type':'application/x-www-form-urlencoded'},body:'username=x&password=x'});check(noCsrf.status===400,'POST sem proteção antifalsificação não foi bloqueado');
 const auth=await request('/admin/login',{method:'POST',headers:{'Content-Type':'application/x-www-form-urlencoded','Cookie':antiCookie},body:new URLSearchParams({username:'security-test',password,__RequestVerificationToken:token})});check(auth.status===302,'Autenticação de teste falhou');const authCookie=cookie(auth);check(/httponly/i.test(auth.headers.get('set-cookie')||''),'Cookie sem HttpOnly');
 const cookies=antiCookie+'; '+authCookie;const form=await request('/admin/novo',{headers:{Cookie:cookies}});check(form.status===200,'Formulário indisponível');const formToken=csrf(await form.text());
 const baseFields={__RequestVerificationToken:formToken,Code:'SEC-TEST',Title:'<script>alert(1)</script>',Purpose:'Venda',Type:'Casa',City:'Bauru',District:'Centro',Price:'100000',Area:'100',Bedrooms:'2',Suites:'1',Bathrooms:'1',Parking:'1',Description:'Teste de segurança',Status:'Publicado',Featured:'false'};
 const invalid=new FormData();for(const [k,v] of Object.entries(baseFields))invalid.append(k,v);invalid.append('Images',new Blob([new Uint8Array([137,80,78,71,13,10,26,10,1,2,3])],{type:'image/png'}),'falsa.png');
 const bad=await request('/admin/salvar',{method:'POST',headers:{Cookie:cookies},body:invalid});check(bad.status===200 && (await bad.text()).includes('24 megapixels'),'Imagem inválida não foi rejeitada');
 const name=fs.readdirSync(path.join(root,'wwwroot','uploads','migracao-kenlo')).find(x=>x.endsWith('.jpg'));const picture=fs.readFileSync(path.join(root,'wwwroot','uploads','migracao-kenlo',name));
 const good=new FormData();for(const [k,v] of Object.entries(baseFields))good.append(k,v);good.append('Images',new Blob([picture],{type:'image/jpeg'}),'foto.jpg');
 const saved=await request('/admin/salvar',{method:'POST',headers:{Cookie:cookies},body:good});check(saved.status===302,'Cadastro com JPEG válido não foi salvo');
 const publicPage=await request('/imovel/SEC-TEST');const html=await publicPage.text();check(publicPage.status===200 && !html.includes('<script>alert(1)</script>') && html.includes('&lt;script&gt;'),'Texto não foi codificado na página');
 const image=html.match(/src="(\/uploads\/[a-f0-9]+\.jpg)"/);check(image,'Foto salva não apareceu');check((await request(image[1])).status===200,'Foto salva não pôde ser servida');
 for(let n=0;n<5;n++){let result=await request('/admin/login',{method:'POST',headers:{'Content-Type':'application/x-www-form-urlencoded',Cookie:antiCookie},body:new URLSearchParams({username:'invalido',password:'invalida',__RequestVerificationToken:token})});if(result.status===429)break;if(n===4)throw Error('Limite de tentativas não foi aplicado');}
 console.log('OK: CSRF, autenticação, cabeçalhos, upload válido/inválido, XSS, imagem e limite de tentativas.');
}
run().catch(e=>{console.error(e.message);process.exitCode=1}).finally(()=>child.kill());

// Simula uma instância de produção atrás de um proxy local confiável, sem tocar no catálogo real.
const fs=require('fs'),os=require('os'),path=require('path'),http=require('http'),crypto=require('crypto'),{spawn,spawnSync}=require('child_process');
const root=path.resolve(__dirname,'..'),temp=fs.mkdtempSync(path.join(os.tmpdir(),'paula-production-'));
const app=process.env.PAULA_TEST_PUBLISHED_ROOT||path.join(temp,'app'),storage=path.join(temp,'storage');for(const d of ['wwwroot'])fs.mkdirSync(path.join(app,d),{recursive:true});for(const d of ['data','uploads','keys'])fs.mkdirSync(path.join(storage,d),{recursive:true});fs.copyFileSync(path.join(root,'Data','properties.json'),path.join(storage,'data','properties.json'));
const dll=process.env.PAULA_TEST_DLL||path.join(root,'bin','Debug','net8.0','PaulaSouza.preview.dll'),dotnet=process.env.PAULA_TEST_DOTNET||'dotnet',password=crypto.randomBytes(24).toString('hex');const hash=spawnSync(dotnet,[dll,'--gerar-hash'],{input:password+'\n',encoding:'utf8'}).stdout.replace(/^.*Digite uma senha forte:\s*/,'').trim();
const env={...process.env,ASPNETCORE_ENVIRONMENT:'Production',Storage__Root:storage,AllowedHosts:'example.test;127.0.0.1;localhost',TrustedProxies__0:'127.0.0.1',Admin__Users__0__Username:'prod-test',Admin__Users__0__PasswordHash:hash};
const args=[dll,'--contentRoot',app,'--urls','http://127.0.0.1:5096'],headers={'X-Forwarded-Proto':'https',Host:'example.test'},sleep=ms=>new Promise(r=>setTimeout(r,ms));let child;
function check(value,message){if(!value)throw Error(message)}
const request=(url,opts={})=>fetch('http://127.0.0.1:5096'+url,{redirect:'manual',...opts,headers:{...headers,...opts.headers}});
async function start(){child=spawn(dotnet,args,{env,stdio:'ignore',windowsHide:true});for(let n=0;n<80;n++){try{const r=await request('/admin/login');if(r.status===200)return r}catch{}await sleep(250)}throw Error('Produção não iniciou')}
async function stop(){if(!child||child.exitCode!==null)return;child.kill();await new Promise(resolve=>child.once('exit',resolve));}
function cookie(r){return (r.headers.get('set-cookie')||'').split(';')[0]}
async function run(){
 const missingEnv={...env};delete missingEnv.Storage__Root;const failed=spawnSync(dotnet,args,{env:missingEnv,encoding:'utf8',timeout:10000});check(failed.status!==null && failed.status!==0 && /Storage:Root/.test(failed.stderr||''),'Produção sem armazenamento deveria falhar');
 let page=await start();check(page.headers.get('content-security-policy'),'CSP ausente');check(page.headers.get('strict-transport-security'),'HSTS ausente');if(process.env.PAULA_TEST_PUBLISHED_ROOT)check((await request('/css/site.css')).status===200,'CSS não foi publicado');const anti=cookie(page),token=(await page.text()).match(/name="__RequestVerificationToken" type="hidden" value="([^"]+)"/)?.[1];check(token,'Token ausente');
 const login=await request('/admin/login',{method:'POST',headers:{'Content-Type':'application/x-www-form-urlencoded',Cookie:anti},body:new URLSearchParams({username:'prod-test',password,__RequestVerificationToken:token})});const auth=cookie(login);check(login.status===302 && /; secure/i.test(login.headers.get('set-cookie')||''),'Cookie de produção sem Secure');
 check((await request('/admin',{headers:{Cookie:anti+'; '+auth}})).status===200,'Autenticação falhou');
 const secondArgs=[dll,'--contentRoot',app,'--urls','http://127.0.0.1:5097'];const second=spawnSync(dotnet,secondArgs,{env,encoding:'utf8',timeout:5000});check(second.status!==null && second.status!==0,'Duas instâncias no mesmo armazenamento deveriam ser recusadas');
 await stop();await start();check((await request('/admin',{headers:{Cookie:anti+'; '+auth}})).status===200,'Sessão não persistiu após reinício');
 const plain=await fetch('http://127.0.0.1:5096/',{redirect:'manual'});check(plain.status===307 && plain.headers.get('location')?.startsWith('https://'),'HTTP não redirecionou para HTTPS');
 const badHost=await new Promise((resolve,reject)=>{const req=http.get({hostname:'127.0.0.1',port:5096,path:'/',headers:{Host:'invalid.example','X-Forwarded-Proto':'https'}},response=>{response.resume();resolve(response.statusCode)});req.on('error',reject)});check(badHost===400,'Host não autorizado não foi bloqueado');
 console.log('OK: produção exige armazenamento, usa cookie seguro e HTTPS, preserva sessão e recusa duas instâncias.');
}
run().catch(e=>{console.error(e.message);process.exitCode=1}).finally(stop);

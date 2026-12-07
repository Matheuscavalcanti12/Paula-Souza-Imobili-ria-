# Exercita login e cadastro em uma cópia temporária, sem alterar o catálogo real.
Set-Location -LiteralPath (Join-Path $PSScriptRoot '..')
$ErrorActionPreference = 'Stop'
$testRoot = Join-Path $env:TEMP ('paula-admin-test-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path (Join-Path $testRoot 'Data'), (Join-Path $testRoot 'wwwroot') -Force | Out-Null
Copy-Item 'Data/properties.json' (Join-Path $testRoot 'Data/properties.json')
$dll = (Resolve-Path 'bin/Debug/net8.0/PaulaSouza.preview.dll').Path
$password = [guid]::NewGuid().ToString('N')
$hashOutput = $password | dotnet $dll --gerar-hash
$hash = ($hashOutput -join '') -replace '^.*Digite uma senha forte: ', ''
$env:Admin__Users__0__Username = 'test-user'
$env:Admin__Users__0__PasswordHash = $hash
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$p = Start-Process -FilePath 'dotnet' -ArgumentList @('"' + $dll + '"','--contentRoot','"' + $testRoot + '"','--urls','http://localhost:5093') -WorkingDirectory $testRoot -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $testRoot 'server.log') -RedirectStandardError (Join-Path $testRoot 'error.log')
try {
 for($i=0;$i -lt 40;$i++){try{$login=Invoke-WebRequest 'http://localhost:5093/admin/login' -SessionVariable session -UseBasicParsing;break}catch{Start-Sleep -Milliseconds 250}}
 if(!$login){throw 'Servidor de teste não iniciou.'}
 $token=[regex]::Match($login.Content,'name="__RequestVerificationToken" type="hidden" value="([^"]+)"').Groups[1].Value
 if(!$token){throw 'Token de login não encontrado.'}
 $response=Invoke-WebRequest 'http://localhost:5093/admin/login' -Method Post -WebSession $session -Body @{username='test-user';password=$password;__RequestVerificationToken=$token} -UseBasicParsing
 if($response.Content -notmatch 'admin-stats'){throw 'Login falhou.'}
 $form=Invoke-WebRequest 'http://localhost:5093/admin/novo' -WebSession $session -UseBasicParsing
 $token=[regex]::Match($form.Content,'name="__RequestVerificationToken" type="hidden" value="([^"]+)"').Groups[1].Value
 $body=@{__RequestVerificationToken=$token;Code='TESTE-123';Title='Casa de teste';Purpose='Venda';Type='Casa';City='Bauru';District='Centro';Price='100000';Area='100';Bedrooms='2';Suites='1';Bathrooms='1';Parking='1';Description='Imóvel para teste isolado.';Status='Publicado';Featured='false'}
 $saved=Invoke-WebRequest 'http://localhost:5093/admin/salvar' -Method Post -WebSession $session -Body $body -UseBasicParsing
 $public=Invoke-WebRequest 'http://localhost:5093/imovel/TESTE-123' -UseBasicParsing
 if($saved.Content -notmatch 'Casa de teste' -or $public.Content -notmatch 'Casa de teste'){throw 'Publicação não apareceu no catálogo.'}
 $request=[System.Net.HttpWebRequest]::Create('http://localhost:5093/admin'); $request.AllowAutoRedirect=$false; $anon=$request.GetResponse()
 if([int]$anon.StatusCode -ne 302){throw 'Acesso anônimo não foi redirecionado.'}; $anon.Close()
 'OK: login, cadastro, publicação imediata e bloqueio de acesso anônimo.'
} finally { Stop-Process -Id $p.Id -ErrorAction SilentlyContinue }

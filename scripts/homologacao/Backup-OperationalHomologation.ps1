[CmdletBinding()]
param(
    [string]$Root = 'C:\PaulaSouzaInfra\Homologacao-5434',
    [string]$PgBin = 'C:\Program Files\PostgreSQL\19\bin',
    [string]$BackupDirectory = ''
)

$ErrorActionPreference = 'Stop'
$metadataPath = Join-Path $Root 'instance.json'
$credentialsPath = Join-Path $Root ("credentials.{0}.xml" -f $env:USERNAME)
foreach ($path in @($metadataPath, $credentialsPath)) {
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Arquivo operacional não encontrado: $path" }
}
foreach ($tool in @('psql.exe', 'pg_dump.exe', 'pg_restore.exe')) {
    if (!(Test-Path -LiteralPath (Join-Path $PgBin $tool) -PathType Leaf)) { throw "Executável PostgreSQL não encontrado: $tool" }
}

$metadata = Get-Content -LiteralPath $metadataPath -Raw | ConvertFrom-Json
if ($metadata.Host -ne '127.0.0.1' -or [int]$metadata.Port -ne 5434 -or $metadata.Database -ne 'paula_souza_homologacao') {
    throw 'O destino não corresponde exclusivamente à homologação 5434 autorizada.'
}

$store = Import-Clixml -LiteralPath $credentialsPath
$identity = [System.Security.Principal.WindowsIdentity]::GetCurrent().Name
if ($store.CreatedBy -ne $identity) { throw "As credenciais foram protegidas para outra identidade Windows: $($store.CreatedBy)" }
$password = $store.App.GetNetworkCredential().Password
if ([string]::IsNullOrWhiteSpace($BackupDirectory)) { $BackupDirectory = Join-Path $Root 'backups' }
New-Item -ItemType Directory -Path $BackupDirectory -Force | Out-Null
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss-fff'
$backupPath = Join-Path $BackupDirectory "paula_souza_homologacao-5434-$stamp.dump"
$catalogPath = Join-Path $BackupDirectory "paula_souza_homologacao-5434-$stamp.catalog.txt"
$hashPath = Join-Path $BackupDirectory "paula_souza_homologacao-5434-$stamp.sha256.txt"

$env:PGPASSWORD = $password
try {
    $identityProbe = & (Join-Path $PgBin 'psql.exe') -X -A -t -w -v ON_ERROR_STOP=1 -F '|' -h 127.0.0.1 -p 5434 -U $store.App.UserName -d $store.Database -c "SELECT current_database(), current_user, host(inet_server_addr()), inet_server_port(), rolsuper FROM pg_roles WHERE rolname = current_user;"
    $identityExitCode = $LASTEXITCODE
    if ($identityExitCode -ne 0) { throw "Validação da conexão falhou com código $identityExitCode." }
    $fields = (($identityProbe -join "`n").Trim() -split '\|', -1) | ForEach-Object { $_.Trim() }
    if ($fields.Count -ne 5) { throw 'A consulta de identidade retornou campos inesperados.' }
    $roleSuper = switch ($fields[4].ToLowerInvariant()) { 'f' { 'false' } 'false' { 'false' } default { $fields[4] } }
    $expected = @($store.Database, $store.App.UserName, '127.0.0.1', '5434', 'false')
    $actual = @($fields[0], $fields[1], $fields[2], $fields[3], $roleSuper)
    $names = @('database', 'user', 'host', 'port', 'rolsuper')
    for ($i = 0; $i -lt $expected.Count; $i++) {
        if ($actual[$i] -ne $expected[$i]) { throw "Identidade inválida em $($names[$i]). Esperado '$($expected[$i])'; recebido '$($fields[$i])'." }
    }

    & (Join-Path $PgBin 'pg_dump.exe') -h 127.0.0.1 -p 5434 -U $store.App.UserName -d $store.Database --format=custom --file=$backupPath --no-owner --no-acl
    $dumpExitCode = $LASTEXITCODE
    if ($dumpExitCode -ne 0) { throw "pg_dump falhou com código $dumpExitCode." }
    if (!(Test-Path -LiteralPath $backupPath -PathType Leaf) -or (Get-Item -LiteralPath $backupPath).Length -le 0) { throw 'O arquivo de backup não foi criado ou está vazio.' }

    & (Join-Path $PgBin 'pg_restore.exe') --list $backupPath | Set-Content -LiteralPath $catalogPath -Encoding UTF8
    $catalogExitCode = $LASTEXITCODE
    if ($catalogExitCode -ne 0) { throw "pg_restore --list falhou com código $catalogExitCode." }
    $hash = Get-FileHash -LiteralPath $backupPath -Algorithm SHA256
    "$($hash.Hash)  $([IO.Path]::GetFileName($backupPath))" | Set-Content -LiteralPath $hashPath -Encoding ASCII
    Write-Output "Backup custom criado e validado: $backupPath"
    Write-Output "Catálogo pg_restore: $catalogPath"
    Write-Output "SHA-256 registrado em: $hashPath"
    Write-Output 'A listagem do catálogo não substitui uma restauração integral em banco isolado.'
} finally {
    Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue
    $password = $null
}

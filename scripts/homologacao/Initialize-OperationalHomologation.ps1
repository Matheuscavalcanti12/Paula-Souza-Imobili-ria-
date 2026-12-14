[CmdletBinding()]
param(
    [string]$Root = 'C:\PaulaSouzaInfra\Homologacao-5434',
    [string]$SourceRoot = 'C:\PaulaSouzaInfra\Homologacao',
    [string]$BackupPath = '',
    [string]$PgBin = 'C:\Program Files\PostgreSQL\19\bin',
    [ValidateRange(1024,65535)] [int]$Port = 5434,
    [ValidatePattern('^[A-Za-z_][A-Za-z0-9_]{0,62}$')] [string]$AdminUser = 'paulasouza_homolog_admin_5434',
    [ValidatePattern('^[A-Za-z_][A-Za-z0-9_]{0,62}$')] [string]$AppUser = 'paula_app_homolog_5434',
    [ValidatePattern('^[A-Za-z_][A-Za-z0-9_]{0,62}$')] [string]$DatabaseName = 'paula_souza_homologacao_5434'
)

$ErrorActionPreference = 'Stop'

if ($Port -in @(5432, 5433)) { throw "A porta $Port é reservada para outra instância e não pode ser usada por este script." }
if ($Port -ne 5434) { throw 'Este script deve criar a instância independente na porta 5434.' }
if (!(Test-Path -LiteralPath $PgBin)) { throw "Diretório PostgreSQL não encontrado: $PgBin" }
foreach ($tool in @('initdb.exe', 'pg_ctl.exe', 'pg_isready.exe', 'psql.exe', 'pg_restore.exe')) {
    if (!(Test-Path -LiteralPath (Join-Path $PgBin $tool))) { throw "Executável PostgreSQL não encontrado: $tool" }
}
if (Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue) { throw "A porta $Port já está em uso." }

$data = Join-Path $Root 'data'
$backupDirectory = Join-Path $Root 'backups'
$credentialsPath = Join-Path $Root ("credentials.{0}.xml" -f $env:USERNAME)
$logPath = Join-Path $Root 'postgresql.log'
$errorLogPath = Join-Path $Root 'postgresql-error.log'
$metadataPath = Join-Path $Root 'instance.json'

if (Test-Path -LiteralPath $Root) {
    $existing = Get-ChildItem -LiteralPath $Root -Force -ErrorAction Stop
    if ($existing.Count -gt 0) { throw "O diretório de destino já existe e não está vazio: $Root" }
}
New-Item -ItemType Directory -Path $Root, $backupDirectory | Out-Null

if ([string]::IsNullOrWhiteSpace($BackupPath)) {
    $candidates = @()
    foreach ($candidateRoot in @((Join-Path $SourceRoot 'backups'), 'C:\Backups')) {
        if (Test-Path -LiteralPath $candidateRoot) {
            $filter = if ($candidateRoot -eq 'C:\Backups') { '*homolog*.dump' } else { '*.dump' }
            $candidates += Get-ChildItem -LiteralPath $candidateRoot -Filter $filter -File -ErrorAction SilentlyContinue
        }
    }
    $selected = $candidates | Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1
    if ($null -eq $selected) { throw 'Nenhum backup .dump foi localizado. Informe -BackupPath explicitamente.' }
    $BackupPath = $selected.FullName
}
if (!(Test-Path -LiteralPath $BackupPath -PathType Leaf)) { throw "Backup não encontrado: $BackupPath" }

function Read-Secret([string]$Prompt) {
    $secret = Read-Host -Prompt $Prompt -AsSecureString
    if ($secret.Length -eq 0) { throw 'A senha não pode ser vazia.' }
    return $secret
}

function ConvertTo-PlainText([Security.SecureString]$Secret) {
    $ptr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($Secret)
    try { return [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ptr) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ptr) }
}

function New-PasswordFile([Security.SecureString]$Secret, [string]$Directory) {
    $path = Join-Path $Directory ("initdb-password-{0}.tmp" -f [Guid]::NewGuid().ToString('N'))
    $plain = ConvertTo-PlainText $Secret
    try {
        [IO.File]::WriteAllText($path, $plain, [Text.UTF8Encoding]::new($false))
        & icacls.exe $path /inheritance:r /grant:r "$([System.Security.Principal.WindowsIdentity]::GetCurrent().Name):F" | Out-Null
        return $path
    } finally { $plain = $null }
}

$adminSecret = Read-Secret "Senha do novo administrador $AdminUser (não será exibida)"
$appSecret = Read-Secret "Senha do novo usuário da aplicação $AppUser (não será exibida)"
$initPasswordFile = New-PasswordFile $adminSecret $Root
$adminPassword = ConvertTo-PlainText $adminSecret
$appPassword = ConvertTo-PlainText $appSecret

try {
    & (Join-Path $PgBin 'initdb.exe') -D $data -U $AdminUser --auth=scram-sha-256 --encoding=UTF8 --no-locale --pwfile=$initPasswordFile
    if ($LASTEXITCODE -ne 0) { throw "initdb falhou com código $LASTEXITCODE." }

    $startOptions = "-p $Port -h 127.0.0.1 -c listen_addresses=127.0.0.1 -c password_encryption=scram-sha-256"
    & (Join-Path $PgBin 'pg_ctl.exe') -D $data -o $startOptions -l $logPath -w -t 60 start
    if ($LASTEXITCODE -ne 0) { throw "pg_ctl não iniciou a instância na porta $Port." }

    & (Join-Path $PgBin 'pg_isready.exe') -h 127.0.0.1 -p $Port -d postgres
    if ($LASTEXITCODE -ne 0) { throw 'A instância 5434 não ficou pronta.' }

    $env:PGPASSWORD = $adminPassword
    try {
        $sql = @"
CREATE ROLE $AppUser LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS PASSWORD '$($appPassword.Replace("'", "''"))';
CREATE DATABASE $DatabaseName OWNER $AdminUser;
"@
        $sql | & (Join-Path $PgBin 'psql.exe') -X -v ON_ERROR_STOP=1 -h 127.0.0.1 -p $Port -U $AdminUser -d postgres
        if ($LASTEXITCODE -ne 0) { throw 'Não foi possível criar a role ou o banco de homologação.' }

        & (Join-Path $PgBin 'pg_restore.exe') --exit-on-error --no-owner --no-acl -h 127.0.0.1 -p $Port -U $AdminUser -d $DatabaseName $BackupPath
        if ($LASTEXITCODE -ne 0) { throw 'pg_restore falhou.' }

        $grants = @"
GRANT CONNECT ON DATABASE $DatabaseName TO $AppUser;
GRANT USAGE ON SCHEMA public TO $AppUser;
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO $AppUser;
GRANT USAGE, SELECT, UPDATE ON ALL SEQUENCES IN SCHEMA public TO $AppUser;
ALTER DEFAULT PRIVILEGES FOR ROLE $AdminUser IN SCHEMA public GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO $AppUser;
ALTER DEFAULT PRIVILEGES FOR ROLE $AdminUser IN SCHEMA public GRANT USAGE, SELECT, UPDATE ON SEQUENCES TO $AppUser;
"@
        $grants | & (Join-Path $PgBin 'psql.exe') -X -v ON_ERROR_STOP=1 -h 127.0.0.1 -p $Port -U $AdminUser -d $DatabaseName
        if ($LASTEXITCODE -ne 0) { throw 'Não foi possível aplicar os privilégios mínimos da aplicação.' }

        $identity = & (Join-Path $PgBin 'psql.exe') -X -v ON_ERROR_STOP=1 -h 127.0.0.1 -p $Port -U $AdminUser -d $DatabaseName -Atc "SELECT current_database() || '|' || inet_server_port()::text || '|' || current_user;"
        if ($LASTEXITCODE -ne 0 -or $identity.Trim() -ne "$DatabaseName|$Port|$AdminUser") { throw 'Falha na validação da identidade da instância restaurada.' }
    } finally { Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue }

    $credentialStore = [pscustomobject]@{
        Admin = [pscredential]::new($AdminUser, $adminSecret)
        App = [pscredential]::new($AppUser, $appSecret)
        Database = $DatabaseName
        Port = $Port
        CreatedBy = [System.Security.Principal.WindowsIdentity]::GetCurrent().Name
    }
    $credentialStore | Export-Clixml -LiteralPath $credentialsPath -Force
    & icacls.exe $credentialsPath /inheritance:r /grant:r "$([System.Security.Principal.WindowsIdentity]::GetCurrent().Name):F" | Out-Null
    [pscustomobject]@{ Host = '127.0.0.1'; Port = $Port; Database = $DatabaseName; AdminUser = $AdminUser; AppUser = $AppUser; DataDirectory = $data; Backup = $BackupPath; CreatedBy = $credentialStore.CreatedBy } | ConvertTo-Json | Set-Content -LiteralPath $metadataPath -Encoding UTF8
    Write-Output "Instância independente criada e restaurada em 127.0.0.1:$Port."
    Write-Output "Credenciais protegidas para a identidade Windows atual em $credentialsPath."
} finally {
    Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue
    if (Test-Path -LiteralPath $initPasswordFile) { Remove-Item -LiteralPath $initPasswordFile -Force }
    $adminPassword = $null
    $appPassword = $null
}

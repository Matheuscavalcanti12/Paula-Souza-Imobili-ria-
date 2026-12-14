[CmdletBinding()]
param(
    [string]$Root = 'C:\PaulaSouzaInfra\Homologacao',
    [int]$Port = 5433,
    [string]$BackupPath = ''
)

$ErrorActionPreference = 'Stop'
$pgBin = 'C:\Program Files\PostgreSQL\19\bin'
$database = 'paula_souza_homologacao'
$adminUser = 'paulasouza_homolog_admin'
$appUser = 'paula_app_homolog'
$credentialPath = Join-Path $Root ("credentials.{0}.xml" -f $env:USERNAME)

if ($Port -eq 5432) { throw 'Refusing to provision credentials on the official PostgreSQL port.' }
if ([string]::IsNullOrWhiteSpace($BackupPath) -or !(Test-Path -LiteralPath $BackupPath)) {
    throw 'Provide a recent homologation backup with -BackupPath before rotating credentials.'
}

function Read-Secret([string]$Prompt) {
    $value = Read-Host -Prompt $Prompt -AsSecureString
    if ($value.Length -eq 0) { throw 'A non-empty secret is required.' }
    return $value
}

function ConvertTo-PlainText([Security.SecureString]$Value) {
    $ptr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($Value)
    try { return [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ptr) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ptr) }
}

function New-Password {
    $bytes = New-Object byte[] 32
    $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
    try {
        $rng.GetBytes($bytes)
        return ([Convert]::ToBase64String($bytes) -replace '[^A-Za-z0-9]', '').Substring(0, 40)
    } finally { $rng.Dispose() }
}

$currentAdmin = Read-Secret 'Senha atual do administrador da homologação (não será exibida)'
$newAdmin = ConvertTo-SecureString (New-Password) -AsPlainText -Force
$newApp = ConvertTo-SecureString (New-Password) -AsPlainText -Force
$currentPassword = ConvertTo-PlainText $currentAdmin
$newAdminPassword = ConvertTo-PlainText $newAdmin
$newAppPassword = ConvertTo-PlainText $newApp

$env:PGPASSWORD = $currentPassword
try {
    $identity = & (Join-Path $pgBin 'psql.exe') -X -v ON_ERROR_STOP=1 -h 127.0.0.1 -p $Port -U $adminUser -d $database -Atc "SELECT current_database()||'|'||inet_server_port()::text;"
    if ($LASTEXITCODE -ne 0 -or $identity.Trim() -ne "$database|$Port") {
        throw 'Target identity validation failed; no credential was changed.'
    }

    $sql = "ALTER ROLE $adminUser PASSWORD '$($newAdminPassword.Replace("'", "''"))'; ALTER ROLE $appUser PASSWORD '$($newAppPassword.Replace("'", "''"))';"
    $sql | & (Join-Path $pgBin 'psql.exe') -X -v ON_ERROR_STOP=1 -h 127.0.0.1 -p $Port -U $adminUser -d $database
    if ($LASTEXITCODE -ne 0) { throw 'Credential rotation failed.' }
} finally {
    Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue
}

$secureStore = [pscustomobject]@{
    Admin = [pscredential]::new($adminUser, $newAdmin)
    App = [pscredential]::new($appUser, $newApp)
    Database = $database
    Port = $Port
    CreatedBy = [System.Security.Principal.WindowsIdentity]::GetCurrent().Name
}
$secureStore | Export-Clixml -LiteralPath $credentialPath -Force
& icacls.exe $credentialPath /inheritance:r /grant:r "$([System.Security.Principal.WindowsIdentity]::GetCurrent().Name):F" | Out-Null
Write-Output "Credential store created for the current Windows identity: $credentialPath"
Write-Output 'Passwords were generated and stored without being displayed.'

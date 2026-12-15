[CmdletBinding()]
param(
    [string]$Root = 'C:\PaulaSouzaInfra\Homologacao',
    [int]$Port = 5433
)

$ErrorActionPreference = 'Stop'
$pgBin = 'C:\Program Files\PostgreSQL\19\bin'
$data = Join-Path $Root 'data'
$credentials = Join-Path $Root 'credentials.xml'
if ($Port -eq 5434) {
    $metadata = Get-Content -LiteralPath (Join-Path $Root 'instance.json') -Raw | ConvertFrom-Json
    if ($metadata.Host -ne '127.0.0.1' -or $metadata.Port -ne 5434 -or $metadata.Database -ne 'paula_souza_homologacao') { throw 'Invalid homologation identity.' }
    $credentials = Join-Path $Root "credentials.$env:USERNAME.xml"
}
$log = Join-Path $Root 'postgresql.log'
$errorLog = Join-Path $Root 'postgresql-error.log'

if ($Port -eq 5432) { throw 'Refusing to start homologation on the official port 5432.' }
if (!(Test-Path -LiteralPath $data)) { throw "Data directory not found: $data" }
if (!(Test-Path -LiteralPath $credentials)) { throw "Credential store not found: $credentials" }
if ((Test-Path -LiteralPath (Join-Path $data 'postmaster.pid'))) { throw 'A postmaster.pid already exists; inspect the instance before starting.' }

$process = Start-Process -FilePath (Join-Path $pgBin 'postgres.exe') -ArgumentList @(
    '-D', $data, '-p', $Port, '-h', '127.0.0.1',
    '-c', 'listen_addresses=127.0.0.1',
    '-c', 'password_encryption=scram-sha-256'
) -WindowStyle Hidden -RedirectStandardOutput $log -RedirectStandardError $errorLog -PassThru

Start-Sleep -Seconds 2
& (Join-Path $pgBin 'pg_isready.exe') -h 127.0.0.1 -p $Port -d postgres
if ($LASTEXITCODE -ne 0) { throw "Homologation PostgreSQL did not become ready. PID: $($process.Id)" }
Write-Output "Homologation PostgreSQL started on 127.0.0.1:$Port (PID $($process.Id))."

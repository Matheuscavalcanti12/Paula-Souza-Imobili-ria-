[CmdletBinding()]
param(
    [string]$Root = 'C:\PaulaSouzaInfra\Homologacao',
    [int]$Port = 5433
)

$ErrorActionPreference = 'Stop'
$pgBin = 'C:\Program Files\PostgreSQL\19\bin'
$data = Join-Path $Root 'data'
if ($Port -eq 5432) { throw 'Refusing to inspect homologation as port 5432.' }
& (Join-Path $pgBin 'pg_ctl.exe') -D $data status
$ctlExit = $LASTEXITCODE
& (Join-Path $pgBin 'pg_isready.exe') -h 127.0.0.1 -p $Port -d postgres
Write-Output "pg_ctl_status_exit=$ctlExit"

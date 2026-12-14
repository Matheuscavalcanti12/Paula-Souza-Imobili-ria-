[CmdletBinding()]
param(
    [string]$Root = 'C:\PaulaSouzaInfra\Homologacao'
)

$ErrorActionPreference = 'Stop'
$pgBin = 'C:\Program Files\PostgreSQL\19\bin'
$data = Join-Path $Root 'data'
if (!(Test-Path -LiteralPath $data)) { throw "Data directory not found: $data" }
& (Join-Path $pgBin 'pg_ctl.exe') -D $data -m fast stop
if ($LASTEXITCODE -ne 0) { throw 'Controlled shutdown failed.' }

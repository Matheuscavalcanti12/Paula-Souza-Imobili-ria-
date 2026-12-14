[CmdletBinding()]
param(
    [string]$Root = 'C:\PaulaSouzaInfra\Homologacao',
    [string]$OutputDirectory = 'C:\PaulaSouzaInfra\Homologacao\backups',
    [int]$Port = 5433
)

$ErrorActionPreference = 'Stop'
$pgBin = 'C:\Program Files\PostgreSQL\19\bin'
if ($Port -eq 5432) { throw 'Refusing to back up the official port from this homologation script.' }
$credentials = Import-Clixml -LiteralPath (Join-Path $Root 'credentials.xml')
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$output = Join-Path $OutputDirectory "paula_souza_homologacao-$stamp.dump"
$env:PGPASSWORD = $credentials.Admin.GetNetworkCredential().Password
try {
    & (Join-Path $pgBin 'pg_dump.exe') -h 127.0.0.1 -p $Port -U $credentials.Admin.UserName -d paula_souza_homologacao -Fc -f $output
    if ($LASTEXITCODE -ne 0) { throw "pg_dump failed with exit code $LASTEXITCODE" }
} finally { Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue }
$file = Get-Item -LiteralPath $output
Write-Output "backup=$output"
Write-Output "length=$($file.Length)"
Write-Output "sha256=$((Get-FileHash -LiteralPath $output -Algorithm SHA256).Hash.ToLowerInvariant())"

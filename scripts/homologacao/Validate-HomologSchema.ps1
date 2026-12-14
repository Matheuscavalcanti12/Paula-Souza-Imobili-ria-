[CmdletBinding()]
param(
    [string]$Root = 'C:\PaulaSouzaInfra\Homologacao',
    [int]$Port = 5433
)

$ErrorActionPreference = 'Stop'
$pgBin = 'C:\Program Files\PostgreSQL\19\bin'
if ($Port -eq 5432) { throw 'Refusing to validate the official port from this homologation script.' }
$credentials = Import-Clixml -LiteralPath (Join-Path $Root 'credentials.xml')
$env:PGPASSWORD = $credentials.Admin.GetNetworkCredential().Password
try {
    $sql = @"
SELECT CASE WHEN current_database()='paula_souza_homologacao' AND inet_server_port()=$Port THEN 'identity_ok' ELSE 'identity_invalid' END;
SELECT CASE WHEN EXISTS (SELECT 1 FROM schema_migrations WHERE version='002_operational_persistence') THEN 'migration_002_ok' ELSE 'migration_002_missing' END;
SELECT 'properties', count(*) FROM properties
UNION ALL SELECT 'property_photos', count(*) FROM property_photos
UNION ALL SELECT 'leads', count(*) FROM leads
UNION ALL SELECT 'appointments', count(*) FROM appointments
UNION ALL SELECT 'property_history', count(*) FROM property_history;
"@
    $sql | & (Join-Path $pgBin 'psql.exe') -X -v ON_ERROR_STOP=1 -h 127.0.0.1 -p $Port -U $credentials.Admin.UserName -d paula_souza_homologacao
    if ($LASTEXITCODE -ne 0) { throw 'Schema validation failed.' }
} finally { Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue }

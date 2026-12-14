[CmdletBinding()]
param(
    [string]$Root = 'C:\PaulaSouzaInfra\Homologacao-5434',
    [string]$PgBin = 'C:\Program Files\PostgreSQL\19\bin',
    [string]$BackupPath = 'C:\PaulaSouzaInfra\Homologacao-5434\backups\paula_souza_homologacao-5434-20261213-212157-122.dump',
    [string]$HashPath = '',
    [string]$ReportPath = ''
)

$ErrorActionPreference = 'Stop'
$metadataPath = Join-Path $Root 'instance.json'
$credentialsPath = Join-Path $Root ("credentials.{0}.xml" -f $env:USERNAME)
$psqlPath = Join-Path $PgBin 'psql.exe'
$pgRestorePath = Join-Path $PgBin 'pg_restore.exe'
foreach ($path in @($metadataPath, $credentialsPath, $BackupPath, $psqlPath, $pgRestorePath)) {
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Arquivo operacional não encontrado: $path" }
}

$metadata = Get-Content -LiteralPath $metadataPath -Raw | ConvertFrom-Json
if ($metadata.Host -ne '127.0.0.1' -or [int]$metadata.Port -ne 5434 -or $metadata.Database -ne 'paula_souza_homologacao') {
    throw 'Destino recusado: o script aceita exclusivamente a homologação 127.0.0.1:5434.'
}
$backupItem = Get-Item -LiteralPath $BackupPath
if ($backupItem.Length -le 0) { throw 'O backup informado está vazio.' }
if ([string]::IsNullOrWhiteSpace($HashPath)) {
    $candidate = [IO.Path]::ChangeExtension($BackupPath, '.sha256.txt')
    if (Test-Path -LiteralPath $candidate -PathType Leaf) { $HashPath = $candidate }
}
if (!(Test-Path -LiteralPath $HashPath -PathType Leaf)) { throw 'O arquivo SHA-256 correspondente não foi encontrado.' }
$expectedHash = ((Get-Content -LiteralPath $HashPath -Raw) -split '\s+')[0].Trim().ToLowerInvariant()
$actualHash = (Get-FileHash -LiteralPath $BackupPath -Algorithm SHA256).Hash.ToLowerInvariant()
if ($expectedHash -notmatch '^[0-9a-f]{64}$' -or $actualHash -ne $expectedHash) { throw 'A validação SHA-256 do backup falhou.' }

$store = Import-Clixml -LiteralPath $credentialsPath
$identity = [System.Security.Principal.WindowsIdentity]::GetCurrent().Name
if ($store.CreatedBy -ne $identity) { throw "As credenciais foram protegidas para outra identidade Windows: $($store.CreatedBy)" }
$adminPassword = $store.Admin.GetNetworkCredential().Password
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss-fff'
$temporaryDatabase = "paula_restore_check_$($stamp.Replace('-', '').Replace('.', ''))"
if ($temporaryDatabase.Length -gt 59) { $temporaryDatabase = $temporaryDatabase.Substring(0, 59) }
$reportDirectory = Join-Path $Root 'reports'
if ([string]::IsNullOrWhiteSpace($ReportPath)) { $ReportPath = Join-Path $reportDirectory "backup-restore-$stamp.json" }
New-Item -ItemType Directory -Path (Split-Path -Parent $ReportPath) -Force | Out-Null

$env:PGPASSWORD = $adminPassword
function Invoke-Psql([string]$Database, [string]$Sql) {
    $result = & $psqlPath -X -A -t -w -v ON_ERROR_STOP=1 -F '|' -h 127.0.0.1 -p 5434 -U $store.Admin.UserName -d $Database -c $Sql
    $exitCode = $LASTEXITCODE
    if ($exitCode -ne 0) { throw "Consulta PostgreSQL falhou com código $exitCode." }
    return @($result)
}
function Read-Counts([string]$Database) {
    $sql = @"
SELECT 'properties', CASE WHEN to_regclass('public.properties') IS NULL THEN 0 ELSE (SELECT count(*) FROM properties) END
UNION ALL SELECT 'property_photos', CASE WHEN to_regclass('public.property_photos') IS NULL THEN 0 ELSE (SELECT count(*) FROM property_photos) END
UNION ALL SELECT 'leads', CASE WHEN to_regclass('public.leads') IS NULL THEN 0 ELSE (SELECT count(*) FROM leads) END
UNION ALL SELECT 'appointments', CASE WHEN to_regclass('public.appointments') IS NULL THEN 0 ELSE (SELECT count(*) FROM appointments) END
UNION ALL SELECT 'property_history', CASE WHEN to_regclass('public.property_history') IS NULL THEN 0 ELSE (SELECT count(*) FROM property_history) END
UNION ALL SELECT 'orphan_property_photos', CASE WHEN to_regclass('public.property_photos') IS NULL OR to_regclass('public.properties') IS NULL THEN 0 ELSE (SELECT count(*) FROM property_photos pp LEFT JOIN properties p ON p.id = pp.property_id WHERE p.id IS NULL) END
ORDER BY 1;
"@
    $rows = Invoke-Psql $Database $sql
    $object = [ordered]@{}
    foreach ($row in $rows) { $parts = $row -split '\|', 2; $object[$parts[0]] = [int64]$parts[1] }
    return [pscustomobject]$object
}
try {
    $identityRow = (Invoke-Psql $store.Database "SELECT current_database(), current_user, host(inet_server_addr()), inet_server_port(), rolsuper FROM pg_roles WHERE rolname = current_user;") -join ''
    $identityFields = $identityRow.Trim() -split '\|' | ForEach-Object { $_.Trim() }
    $adminRoleSuper = $identityFields[4].ToLowerInvariant() -in @('t', 'true')
    if ($identityFields.Count -ne 5 -or $identityFields[0] -ne $store.Database -or $identityFields[1] -ne $store.Admin.UserName -or $identityFields[2] -ne '127.0.0.1' -or $identityFields[3] -ne '5434' -or -not $adminRoleSuper) { throw 'A identidade administrativa da instância 5434 não foi confirmada.' }
    $sourceCounts = Read-Counts $store.Database
    $createSql = "CREATE DATABASE $temporaryDatabase OWNER $($store.Admin.UserName);"
    [void](Invoke-Psql 'postgres' $createSql)
    [void](Invoke-Psql 'postgres' "REVOKE CONNECT ON DATABASE $temporaryDatabase FROM PUBLIC; GRANT CONNECT ON DATABASE $temporaryDatabase TO $($store.Admin.UserName);")
    & $pgRestorePath --exit-on-error --no-owner --no-acl -h 127.0.0.1 -p 5434 -U $store.Admin.UserName -d $temporaryDatabase $BackupPath
    $restoreExitCode = $LASTEXITCODE
    if ($restoreExitCode -ne 0) { throw "pg_restore falhou com código $restoreExitCode." }
    $targetIdentity = (Invoke-Psql $temporaryDatabase "SELECT current_database(), current_user, host(inet_server_addr()), inet_server_port();") -join ''
    $targetFields = $targetIdentity.Trim() -split '\|' | ForEach-Object { $_.Trim() }
    if ($targetFields.Count -ne 4 -or $targetFields[0] -ne $temporaryDatabase -or $targetFields[1] -ne $store.Admin.UserName -or $targetFields[2] -ne '127.0.0.1' -or $targetFields[3] -ne '5434') { throw 'A identidade do banco temporário não foi confirmada.' }
    $targetCounts = Read-Counts $temporaryDatabase
    $schema = Invoke-Psql $temporaryDatabase @"
SELECT
 (SELECT count(*) FROM pg_constraint c JOIN pg_namespace n ON n.oid=c.connamespace WHERE n.nspname='public'),
 (SELECT count(*) FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname='public' AND c.relkind='i'),
 (SELECT count(*) FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname='public' AND c.relkind='S'),
 (SELECT count(*) FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname='public' AND c.relkind IN ('r','p')),
 (SELECT count(*) FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname='public' AND c.relowner = (SELECT oid FROM pg_roles WHERE rolname=current_user)),
 (SELECT count(*) FROM information_schema.role_table_grants WHERE grantee=current_user);
"@
    $schemaFields = (($schema -join '') -split '\|') | ForEach-Object { [int64]$_.Trim() }
    [pscustomobject]@{
        endpoint = '127.0.0.1:5434'
        source_database = $store.Database
        temporary_database = $temporaryDatabase
        backup_file = [IO.Path]::GetFileName($BackupPath)
        backup_bytes = $backupItem.Length
        backup_sha256 = $actualHash
        restore_exit_code = $restoreExitCode
        source_counts = $sourceCounts
        restored_counts = $targetCounts
        count_comparison = [pscustomobject]@{ equal = ($sourceCounts.PSObject.Properties.Name | ForEach-Object { $sourceCounts.$_ -eq $targetCounts.$_ } | Where-Object { -not $_ }).Count -eq 0 }
        schema = [pscustomobject]@{ constraints = $schemaFields[0]; indexes = $schemaFields[1]; sequences = $schemaFields[2]; tables = $schemaFields[3]; objects_owned_by_admin = $schemaFields[4]; table_grants_for_admin = $schemaFields[5] }
        note = 'O banco temporário não foi removido automaticamente; valide-o e remova-o manualmente quando autorizado.'
        generated_at_utc = [DateTime]::UtcNow.ToString('O')
    } | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $ReportPath -Encoding UTF8
    Write-Output "Restauração isolada concluída. Banco temporário: $temporaryDatabase"
    Write-Output "Relatório sanitizado: $ReportPath"
} finally {
    Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue
    $adminPassword = $null
}

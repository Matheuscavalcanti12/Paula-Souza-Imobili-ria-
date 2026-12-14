[CmdletBinding(SupportsShouldProcess)]
param(
    [string]$Root = 'C:\PaulaSouzaInfra\Homologacao-5434',
    [string]$PgBin = 'C:\Program Files\PostgreSQL\19\bin',
    [string]$MigrationPath = (Join-Path (Get-Location) 'Database\Migrations\003_property_search_indexes.sql'),
    [Parameter(Mandatory)] [string]$ValidatedBackupPath,
    [string]$ValidatedRestoreReportPath = '',
    [string]$ReportPath = ''
)

$ErrorActionPreference = 'Stop'
$metadataPath = Join-Path $Root 'instance.json'
$credentialsPath = Join-Path $Root ("credentials.{0}.xml" -f $env:USERNAME)
$psqlPath = Join-Path $PgBin 'psql.exe'
if (!(Test-Path -LiteralPath $metadataPath) -or !(Test-Path -LiteralPath $credentialsPath)) { throw 'Metadados ou credenciais da homologação não encontrados.' }
if (!(Test-Path -LiteralPath $MigrationPath -PathType Leaf)) { throw "Migration não encontrada: $MigrationPath" }
if (!(Test-Path -LiteralPath $ValidatedBackupPath -PathType Leaf)) { throw 'Informe um backup validado existente fora do repositório.' }
if ((Get-Item -LiteralPath $ValidatedBackupPath).Length -le 0) { throw 'O backup informado está vazio.' }
if (!(Test-Path -LiteralPath $psqlPath)) { throw "psql.exe não encontrado em $PgBin" }
$pgRestorePath = Join-Path $PgBin 'pg_restore.exe'
if (!(Test-Path -LiteralPath $pgRestorePath)) { throw "pg_restore.exe não encontrado em $PgBin" }
$hashPath = [IO.Path]::ChangeExtension($ValidatedBackupPath, '.sha256.txt')
if (!(Test-Path -LiteralPath $hashPath -PathType Leaf)) { throw 'O SHA-256 do backup validado não foi encontrado.' }
$expectedHash = ((Get-Content -LiteralPath $hashPath -Raw) -split '\s+')[0].Trim().ToLowerInvariant()
$actualHash = (Get-FileHash -LiteralPath $ValidatedBackupPath -Algorithm SHA256).Hash.ToLowerInvariant()
if ($expectedHash -notmatch '^[0-9a-f]{64}$' -or $actualHash -ne $expectedHash) { throw 'A integridade SHA-256 do backup validado não confere.' }
& $pgRestorePath --list $ValidatedBackupPath *> $null
if ($LASTEXITCODE -ne 0) { throw 'O catálogo do backup validado não pôde ser lido por pg_restore.' }

$metadata = Get-Content -LiteralPath $metadataPath -Raw | ConvertFrom-Json
if ($metadata.Host -ne '127.0.0.1' -or [int]$metadata.Port -ne 5434 -or $metadata.Database -ne 'paula_souza_homologacao') { throw 'Destino não é a homologação 5434 autorizada.' }
$store = Import-Clixml -LiteralPath $credentialsPath
$identity = [System.Security.Principal.WindowsIdentity]::GetCurrent().Name
if ($store.CreatedBy -ne $identity) { throw "As credenciais foram protegidas para outra identidade Windows: $($store.CreatedBy)" }
$adminPassword = $store.Admin.GetNetworkCredential().Password
$reportDirectory = Join-Path $Root 'reports'
if ([string]::IsNullOrWhiteSpace($ReportPath)) { $ReportPath = Join-Path $reportDirectory ("migration-003-{0}.json" -f (Get-Date -Format 'yyyyMMdd-HHmmss')) }
New-Item -ItemType Directory -Path (Split-Path -Parent $ReportPath) -Force | Out-Null
$env:PGPASSWORD = $adminPassword
try {
    $identityProbe = & $psqlPath -X -A -t -w -v ON_ERROR_STOP=1 -F '|' -h 127.0.0.1 -p 5434 -U $store.Admin.UserName -d $store.Database -c "SELECT current_database(), current_user, host(inet_server_addr()), inet_server_port(), rolsuper FROM pg_roles WHERE rolname = current_user;"
    $identityExitCode = $LASTEXITCODE
    if ($identityExitCode -ne 0) { throw "Validação do destino falhou com código $identityExitCode." }
    $fields = (($identityProbe -join "`n").Trim() -split '\|') | ForEach-Object { $_.Trim() }
    if ($fields.Count -ne 5 -or $fields[0] -ne 'paula_souza_homologacao' -or $fields[2] -ne '127.0.0.1' -or $fields[3] -ne '5434' -or $fields[0] -eq 'paula_souza') { throw 'A identidade do destino não foi confirmada; migration não executada.' }
    function Invoke-AdminQuery([string]$Sql) {
        $result = & $psqlPath -X -A -t -w -v ON_ERROR_STOP=1 -F '|' -h 127.0.0.1 -p 5434 -U $store.Admin.UserName -d $store.Database -c $Sql
        $exitCode = $LASTEXITCODE
        if ($exitCode -ne 0) { throw "Administrative query failed with exit code $exitCode." }
        return @($result)
    }
    $indexSql = "SELECT indexname, indexdef FROM pg_indexes WHERE schemaname = 'public' AND tablename IN ('properties', 'property_photos') ORDER BY indexname;"
    $planSql = @"
BEGIN;
SET LOCAL statement_timeout = '15s';
SET LOCAL lock_timeout = '5s';
SET TRANSACTION READ ONLY;
EXPLAIN (ANALYZE, BUFFERS, FORMAT TEXT)
SELECT p.code FROM properties p
WHERE p.status = 'Publicado'
ORDER BY p.featured DESC, p.updated_at_utc DESC, p.id
LIMIT 50 OFFSET 0;
ROLLBACK;
"@
    $beforeIndexes = Invoke-AdminQuery $indexSql
    $beforePlan = Invoke-AdminQuery $planSql
    $version = & $psqlPath -X -A -t -w -v ON_ERROR_STOP=1 -h 127.0.0.1 -p 5434 -U $store.Admin.UserName -d $store.Database -c "SELECT count(*) FROM schema_migrations WHERE version = '003_property_search_indexes';"
    $versionExitCode = $LASTEXITCODE
    if ($versionExitCode -ne 0) { throw "Não foi possível consultar schema_migrations (código $versionExitCode)." }
    if (($version -join '').Trim() -eq '1') { Write-Output 'Migration 003 já está registrada; nenhuma alteração executada.'; return }
    if (!$WhatIf -and [string]::IsNullOrWhiteSpace($ValidatedRestoreReportPath)) {
        throw 'A aplicação exige -ValidatedRestoreReportPath de uma restauração integral validada.'
    }
    if (!$WhatIf -and !(Test-Path -LiteralPath $ValidatedRestoreReportPath -PathType Leaf)) {
        throw 'O relatório de restauração validada não foi encontrado.'
    }
    if (!$WhatIf) {
        $restoreReport = Get-Content -LiteralPath $ValidatedRestoreReportPath -Raw | ConvertFrom-Json
        if ([int]$restoreReport.restore_exit_code -ne 0 -or $restoreReport.count_comparison.equal -ne $true) {
            throw 'A restauração validada não comprova equivalência de contagens; migration não executada.'
        }
    }
    if ($PSCmdlet.ShouldProcess('127.0.0.1:5434/paula_souza_homologacao', 'Aplicar migration 003')) {
        & $psqlPath -X -w -v ON_ERROR_STOP=1 -h 127.0.0.1 -p 5434 -U $store.Admin.UserName -d $store.Database -f $MigrationPath
        $applyExitCode = $LASTEXITCODE
        if ($applyExitCode -ne 0) { throw "Migration 003 falhou com código $applyExitCode." }
        Write-Output 'Migration 003 aplicada exclusivamente na homologação 5434.'
    }
    $afterIndexes = if ($PSCmdlet.ShouldProcess('127.0.0.1:5434/paula_souza_homologacao', 'Consultar índices após migration')) { Invoke-AdminQuery $indexSql } else { $beforeIndexes }
    $afterPlan = if ($PSCmdlet.ShouldProcess('127.0.0.1:5434/paula_souza_homologacao', 'Executar plano após migration')) { Invoke-AdminQuery $planSql } else { @('Não executado em modo WhatIf.') }
    [pscustomobject]@{
        endpoint = '127.0.0.1:5434'
        database = $store.Database
        before_indexes = $beforeIndexes
        after_indexes = $afterIndexes
        before_plan = $beforePlan
        after_plan = $afterPlan
        generated_at_utc = [DateTime]::UtcNow.ToString('O')
    } | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $ReportPath -Encoding UTF8
    Write-Output "Relatório sanitizado: $ReportPath"
} finally {
    Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue
}

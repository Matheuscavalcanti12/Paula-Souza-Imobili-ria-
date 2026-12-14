[CmdletBinding()]
param(
    [string]$Root = 'C:\PaulaSouzaInfra\Homologacao-5434',
    [string]$PgBin = 'C:\Program Files\PostgreSQL\19\bin',
    [ValidateRange(3, 100)] [int]$Iterations = 10,
    [string]$ReportPath = ''
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'ExplainJsonParsing.ps1')
$metadataPath = Join-Path $Root 'instance.json'
$credentialsPath = Join-Path $Root ("credentials.{0}.xml" -f $env:USERNAME)
$psqlPath = Join-Path $PgBin 'psql.exe'
if (!(Test-Path -LiteralPath $metadataPath)) { throw "Metadados da homologação não encontrados: $metadataPath" }
if (!(Test-Path -LiteralPath $credentialsPath)) { throw "Credenciais da identidade atual não encontradas: $credentialsPath" }
if (!(Test-Path -LiteralPath $psqlPath)) { throw "psql.exe não encontrado em $PgBin" }

$metadata = Get-Content -LiteralPath $metadataPath -Raw | ConvertFrom-Json
if ($metadata.Host -ne '127.0.0.1' -or [int]$metadata.Port -ne 5434 -or $metadata.Database -ne 'paula_souza_homologacao') {
    throw 'A identidade da homologação não corresponde ao endpoint autorizado.'
}

$store = Import-Clixml -LiteralPath $credentialsPath
$identity = [System.Security.Principal.WindowsIdentity]::GetCurrent().Name
if ($store.CreatedBy -ne $identity) { throw "As credenciais foram protegidas para outra identidade Windows: $($store.CreatedBy)" }
$appPassword = $store.App.GetNetworkCredential().Password

function ConvertTo-NpgsqlConnectionValue([string]$Value) {
    if ($Value -notmatch '[;"''\s]') { return $Value }
    return '"' + $Value.Replace('\', '\\').Replace('"', '\"') + '"'
}

function Invoke-HomologationQuery([string]$Sql) {
    $result = & $psqlPath -X -A -t -w -v ON_ERROR_STOP=1 -F '|' -h 127.0.0.1 -p 5434 -U $store.App.UserName -d $store.Database -c $Sql
    $exitCode = $LASTEXITCODE
    if ($exitCode -ne 0) { throw "Consulta de homologação falhou com código $exitCode." }
    return @($result)
}

function Get-PercentileLegacy([double[]]$Values, [double]$Percentile) {
    $ordered = @($Values | Sort-Object)
    $index = [Math]::Max(0, [Math]::Ceiling($ordered.Count * $Percentile) - 1)
    return [double]$ordered[$index]
}

function Invoke-ExplainMeasurementLegacy([string]$Name, [string]$Sql) {
    $execution = [System.Collections.Generic.List[double]]::new()
    $planning = [System.Collections.Generic.List[double]]::new()
    $rows = [System.Collections.Generic.List[double]]::new()
    $hits = [System.Collections.Generic.List[double]]::new()
    $reads = [System.Collections.Generic.List[double]]::new()
    $lastPlan = $null
    for ($iteration = 1; $iteration -le $Iterations; $iteration++) {
        $stderrPath = Join-Path ([IO.Path]::GetTempPath()) ("paulasouza-explain-$([Guid]::NewGuid().ToString('N')).stderr")
        try {
            $explainSql = @"
BEGIN;
SET LOCAL statement_timeout = '15s';
SET LOCAL lock_timeout = '5s';
SET TRANSACTION READ ONLY;
EXPLAIN (ANALYZE, BUFFERS, FORMAT JSON)
$Sql;
ROLLBACK;
"@
            $stdout = & $psqlPath -X -q -A -t -w -v ON_ERROR_STOP=1 -F '|' -h 127.0.0.1 -p 5434 -U $store.App.UserName -d $store.Database -c $explainSql 2> $stderrPath
            $exitCode = $LASTEXITCODE
            $stderrRaw = if (Test-Path -LiteralPath $stderrPath -PathType Leaf) { Get-Content -LiteralPath $stderrPath -Raw } else { $null }
            $stderr = if ($null -eq $stderrRaw) { '' } else { ([string]$stderrRaw).Trim() }
            if ($exitCode -ne 0) { throw "EXPLAIN falhou na iteração $iteration com código $exitCode. $stderr" }
            $planDocument = ConvertFrom-ExplainJsonOutput -Lines @($stdout)
            if (@($planDocument).Count -ne 1 -or $null -eq $planDocument.Plan) { throw "A estrutura JSON do EXPLAIN é inválida na iteração $iteration." }
            if ($null -eq $planDocument.'Planning Time' -or $null -eq $planDocument.'Execution Time') { throw "O plano da iteração $iteration não contém Planning Time e Execution Time." }
            $plan = $planDocument.Plan
            if ($null -eq $plan.'Actual Rows' -or $null -eq $plan.'Shared Hit Blocks' -or $null -eq $plan.'Shared Read Blocks') { throw "O plano da iteração $iteration não contém as métricas esperadas." }
            $execution.Add([double]$planDocument.'Execution Time')
            $planning.Add([double]$planDocument.'Planning Time')
            $rows.Add([double]$plan.'Actual Rows')
            $hits.Add([double]$plan.'Shared Hit Blocks')
            $reads.Add([double]$plan.'Shared Read Blocks')
            $lastPlan = $planDocument
        } finally {
            Remove-Item -LiteralPath $stderrPath -Force -ErrorAction SilentlyContinue
        }
    }
    return [pscustomobject]@{
        name = $Name
        iterations = $Iterations
        execution_time_ms = [pscustomobject]@{ median = Get-Percentile $execution 0.50; p95 = Get-Percentile $execution 0.95; samples = @($execution) }
        planning_time_ms = [pscustomobject]@{ median = Get-Percentile $planning 0.50; p95 = Get-Percentile $planning 0.95; samples = @($planning) }
        actual_rows = [pscustomobject]@{ median = Get-Percentile $rows 0.50; p95 = Get-Percentile $rows 0.95 }
        shared_hit_blocks = [pscustomobject]@{ median = Get-Percentile $hits 0.50; p95 = Get-Percentile $hits 0.95 }
        shared_read_blocks = [pscustomobject]@{ median = Get-Percentile $reads 0.50; p95 = Get-Percentile $reads 0.95 }
        last_plan = $lastPlan
    }
}

# A implementação compartilhada abaixo substitui a versão legada acima e permite testes sem PostgreSQL.
. (Join-Path $PSScriptRoot 'ExplainMeasurement.ps1')

$reportDirectory = Join-Path $Root 'reports'
if ([string]::IsNullOrWhiteSpace($ReportPath)) { $ReportPath = Join-Path $reportDirectory ("catalog-performance-{0}.json" -f (Get-Date -Format 'yyyyMMdd-HHmmss')) }
$reportParent = Split-Path -Parent $ReportPath
New-Item -ItemType Directory -Path $reportParent -Force | Out-Null

$env:PGPASSWORD = $appPassword
$env:PAULASOUZA_HOMOLOG_CONNECTION = @(
    'Host=127.0.0.1'
    'Port=5434'
    "Database=$($store.Database)"
    "Username=$($store.App.UserName)"
    "Password=$(ConvertTo-NpgsqlConnectionValue $appPassword)"
    'SSL Mode=Prefer'
    'Pooling=true'
) -join ';'
try {
    $identityFields = ((Invoke-HomologationQuery "SELECT current_database(), current_user, host(inet_server_addr()), inet_server_port(), rolsuper FROM pg_roles WHERE rolname = current_user;") -join "`n").Trim() -split '\|' | ForEach-Object { $_.Trim() }
    if ($identityFields.Count -ne 5) { throw 'A consulta de identidade retornou quantidade inesperada de campos.' }
    $roleSuper = switch ($identityFields[4].ToLowerInvariant()) { 'f' { 'false' } 'false' { 'false' } 't' { 'true' } 'true' { 'true' } default { $identityFields[4] } }
    $expected = @($store.Database, $store.App.UserName, '127.0.0.1', '5434', 'false')
    $actual = @($identityFields[0], $identityFields[1], $identityFields[2], $identityFields[3], $roleSuper)
    $names = @('database', 'user', 'host', 'port', 'rolsuper')
    for ($i = 0; $i -lt $expected.Count; $i++) {
        if ($actual[$i] -ne $expected[$i]) { throw "Identidade inválida em $($names[$i]). Esperado '$($expected[$i])'; recebido '$($identityFields[$i])'." }
    }

    $countsRow = (Invoke-HomologationQuery @"
SELECT
 (SELECT count(*) FROM properties WHERE status = 'Publicado') AS published_count,
 (SELECT count(*) FROM properties WHERE status = 'Publicado' AND featured) AS featured_count,
 (SELECT count(*) FROM property_photos) AS photo_reference_count_total,
 (SELECT count(*) FROM property_photos pp INNER JOIN properties p ON p.id = pp.property_id WHERE p.status = 'Publicado') AS photo_reference_count_published,
 (SELECT COALESCE(sum(jsonb_array_length(metadata_json->'photos')), 0) FROM properties) AS metadata_photo_count,
 (SELECT count(*) FROM properties) AS property_count;
"@) -join ''
    $counts = $countsRow -split '\|' | ForEach-Object { [int64]$_.Trim() }
    $functionalCounts = [ordered]@{
        published_count = $counts[0]
        featured_count = $counts[1]
        photo_reference_count_total = $counts[2]
        photo_reference_count_published = $counts[3]
        metadata_photo_count = $counts[4]
        property_count = $counts[5]
    }

    $queries = [ordered]@{
        homepage = "SELECT p.code FROM properties p WHERE p.status = 'Publicado' AND p.featured ORDER BY p.updated_at_utc DESC, p.id LIMIT 12"
        listing = "SELECT p.code FROM properties p WHERE p.status = 'Publicado' ORDER BY p.featured DESC, p.updated_at_utc DESC, p.id LIMIT 50 OFFSET 0"
        city_district = "SELECT p.code FROM properties p WHERE p.status = 'Publicado' AND p.city = (SELECT city FROM properties WHERE status = 'Publicado' ORDER BY id LIMIT 1) AND p.district = (SELECT district FROM properties WHERE status = 'Publicado' ORDER BY id LIMIT 1) ORDER BY p.code LIMIT 50"
        combined_filters = "SELECT p.code FROM properties p WHERE p.status = 'Publicado' AND p.price >= 0 AND p.bedrooms >= 1 AND p.city = (SELECT city FROM properties WHERE status = 'Publicado' ORDER BY id LIMIT 1) ORDER BY p.featured DESC, p.updated_at_utc DESC, p.id LIMIT 50"
        price = "SELECT p.code FROM properties p WHERE p.status = 'Publicado' AND p.price BETWEEN 0 AND 999999999 ORDER BY p.price, p.code LIMIT 50"
        bedrooms = "SELECT p.code FROM properties p WHERE p.status = 'Publicado' AND p.bedrooms >= 2 ORDER BY p.bedrooms, p.code LIMIT 50"
        pagination = "SELECT p.code FROM properties p WHERE p.status = 'Publicado' ORDER BY p.featured DESC, p.updated_at_utc DESC, p.id LIMIT 50 OFFSET 50"
        details = "SELECT p.code,p.title,p.city FROM properties p WHERE p.status = 'Publicado' AND p.code = (SELECT code FROM properties WHERE status = 'Publicado' ORDER BY id LIMIT 1) LIMIT 1"
        photographs = "SELECT pp.storage_key FROM property_photos pp INNER JOIN properties p ON p.id = pp.property_id WHERE p.status = 'Publicado' AND p.id = (SELECT id FROM properties WHERE status = 'Publicado' ORDER BY id LIMIT 1) ORDER BY pp.sort_order, pp.id"
    }
    $psqlInvoker = {
        param([string]$ExplainSql, [string]$StderrPath)
        $stdout = & $psqlPath -X -q -A -t -w -v ON_ERROR_STOP=1 -F '|' -h 127.0.0.1 -p 5434 -U $store.App.UserName -d $store.Database -c $ExplainSql 2> $StderrPath
        $exitCode = $LASTEXITCODE
        [pscustomobject]@{ Stdout = @($stdout); ExitCode = $exitCode; StderrPath = $StderrPath }
    }
    $measurements = foreach ($query in $queries.GetEnumerator()) { Invoke-ExplainMeasurement -Name $query.Key -Sql $query.Value -Iterations $Iterations -PsqlInvoker $psqlInvoker }

    [pscustomobject]@{
        endpoint = '127.0.0.1:5434'
        database = $actual[0]
        user = $actual[1]
        rolsuper = $roleSuper
        iterations = $Iterations
        functional_counts = [pscustomobject]$functionalCounts
        measurements = @($measurements)
        note = 'As medições não desabilitam sequential scan e devem ser comparadas com os mesmos parâmetros antes e depois da migration 003.'
        generated_at_utc = [DateTime]::UtcNow.ToString('O')
    } | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $ReportPath -Encoding UTF8
    Write-Output "Validação concluída. Relatório sanitizado: $ReportPath"
} finally {
    Remove-Item Env:PAULASOUZA_HOMOLOG_CONNECTION -ErrorAction SilentlyContinue
    Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue
}

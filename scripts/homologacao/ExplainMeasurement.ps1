. (Join-Path $PSScriptRoot 'ExplainJsonParsing.ps1')

function Get-Median([double[]]$Values) {
    if ($null -eq $Values -or $Values.Count -eq 0) { throw 'Não é possível calcular mediana sem amostras.' }
    $ordered = @($Values | Sort-Object)
    if (($ordered.Count % 2) -eq 0) { return ([double]$ordered[$ordered.Count / 2 - 1] + [double]$ordered[$ordered.Count / 2]) / 2 }
    return [double]$ordered[[Math]::Floor($ordered.Count / 2)]
}

function Get-Percentile([double[]]$Values, [double]$Percentile) {
    if ($null -eq $Values -or $Values.Count -eq 0) { throw 'Não é possível calcular percentil sem amostras.' }
    $ordered = @($Values | Sort-Object)
    $index = [Math]::Max(0, [Math]::Ceiling($ordered.Count * $Percentile) - 1)
    return [double]$ordered[$index]
}

function Invoke-ExplainMeasurement {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)] [string]$Name,
        [Parameter(Mandatory)] [string]$Sql,
        [Parameter(Mandatory)] [ValidateRange(1, 100)] [int]$Iterations,
        [Parameter(Mandatory)] [scriptblock]$PsqlInvoker
    )

    $execution = [System.Collections.Generic.List[double]]::new()
    $planning = [System.Collections.Generic.List[double]]::new()
    $rows = [System.Collections.Generic.List[double]]::new()
    $hits = [System.Collections.Generic.List[double]]::new()
    $reads = [System.Collections.Generic.List[double]]::new()
    $lastPlan = $null

    for ($iteration = 1; $iteration -le $Iterations; $iteration++) {
        $stderrPath = Join-Path ([IO.Path]::GetTempPath()) ("paulasouza-explain-$([Guid]::NewGuid().ToString('N')).stderr")
        $step = 'invoking psql'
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
            $result = & $PsqlInvoker $explainSql $stderrPath
            if ($null -eq $result) { throw "[$Name][$iteration][$step] O executor psql não retornou resultado." }
            $resultItems = @($result)
            if ($resultItems.Count -ne 1) { throw "[$Name][$iteration][$step] O executor psql retornou $($resultItems.Count) resultados; esperado 1." }
            $result = $resultItems[0]
            if ($null -eq $result.PSObject.Properties['ExitCode']) { throw "[$Name][$iteration][$step] O resultado não contém ExitCode." }
            $exitCode = [int]$result.ExitCode
            $stdout = if ($null -eq $result.Stdout) { @() } else { @($result.Stdout) }
            $stderrRaw = if ($result.PSObject.Properties['StderrPath'] -and (Test-Path -LiteralPath $result.StderrPath -PathType Leaf)) { Get-Content -LiteralPath $result.StderrPath -Raw } else { $null }
            $stderr = if ($null -eq $stderrRaw) { '' } else { ([string]$stderrRaw).Trim() }
            if ($exitCode -ne 0) { throw "[$Name][$iteration][$step] psql retornou código $exitCode. stderr: $stderr" }

            $step = 'validating stdout'
            if ($stdout.Count -eq 0 -or [string]::IsNullOrWhiteSpace(($stdout -join "`n"))) { throw "[$Name][$iteration][$step] stdout vazio; nenhuma métrica foi produzida." }
            $step = 'parsing JSON'
            $planDocument = ConvertFrom-ExplainJsonOutput -Lines $stdout
            $step = 'validating plan structure'
            if ($null -eq $planDocument -or $null -eq $planDocument.Plan) { throw "[$Name][$iteration][$step] campo Plan ausente." }
            if ($null -eq $planDocument.'Planning Time') { throw "[$Name][$iteration][$step] campo Planning Time ausente." }
            if ($null -eq $planDocument.'Execution Time') { throw "[$Name][$iteration][$step] campo Execution Time ausente." }
            $plan = $planDocument.Plan
            foreach ($field in @('Actual Rows', 'Shared Hit Blocks', 'Shared Read Blocks')) {
                if ($null -eq $plan.$field) { throw "[$Name][$iteration][$step] campo Plan.$field ausente." }
            }
            $execution.Add([double]$planDocument.'Execution Time')
            $planning.Add([double]$planDocument.'Planning Time')
            $rows.Add([double]$plan.'Actual Rows')
            $hits.Add([double]$plan.'Shared Hit Blocks')
            $reads.Add([double]$plan.'Shared Read Blocks')
            $lastPlan = $planDocument
        } catch {
            if ($_.Exception.Message.StartsWith("[$Name][")) { throw }
            throw "[$Name][$iteration][$step] $($_.Exception.Message)"
        } finally {
            if (Test-Path -LiteralPath $stderrPath -PathType Leaf) { Remove-Item -LiteralPath $stderrPath -Force -ErrorAction SilentlyContinue }
        }
    }

    return [pscustomobject]@{
        name = $Name
        iterations = $Iterations
        execution_time_ms = [pscustomobject]@{ median = Get-Median $execution; p95 = Get-Percentile $execution 0.95; samples = @($execution) }
        planning_time_ms = [pscustomobject]@{ median = Get-Median $planning; p95 = Get-Percentile $planning 0.95; samples = @($planning) }
        actual_rows = [pscustomobject]@{ median = Get-Median $rows; p95 = Get-Percentile $rows 0.95 }
        shared_hit_blocks = [pscustomobject]@{ median = Get-Median $hits; p95 = Get-Percentile $hits 0.95 }
        shared_read_blocks = [pscustomobject]@{ median = Get-Median $reads; p95 = Get-Percentile $reads 0.95 }
        last_plan = $lastPlan
        percentile_method = 'p95 nearest-rank: índice ceil(n * 0.95) - 1 após ordenação crescente.'
    }
}

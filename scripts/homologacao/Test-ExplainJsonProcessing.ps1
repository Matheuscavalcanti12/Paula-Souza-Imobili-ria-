[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'ExplainJsonParsing.ps1')
. (Join-Path $PSScriptRoot 'ExplainMeasurement.ps1')

function Assert-Throws([scriptblock]$Action, [string]$Name) {
    try { & $Action; throw "Teste inválido: $Name deveria falhar." }
    catch [System.Management.Automation.RuntimeException] {
        if ($_.Exception.Message -like 'Teste inválido:*') { throw }
    }
}

$validMultiline = @(
    'SET'
    '[
  {
    "Plan": { "Node Type": "Limit", "Actual Rows": 50, "Shared Hit Blocks": 171, "Shared Read Blocks": 0 },
    "Planning Time": 6.465,
    "Execution Time": 1.994
  }
]'
    'ROLLBACK'
)
$document = ConvertFrom-ExplainJsonOutput -Lines $validMultiline
if (@($document).Count -ne 1 -or $null -eq $document.Plan -or $null -eq $document.'Planning Time' -or $null -eq $document.'Execution Time') { throw 'Teste de documento multilinha falhou.' }
if ([double]$document.'Planning Time' -ne 6.465 -or [double]$document.'Execution Time' -ne 1.994) { throw 'Teste de métricas do plano falhou.' }

$validWithMessages = @('NOTICE: explain started', ([pscustomobject]@{ Plan = [pscustomobject]@{ 'Node Type' = 'Index Scan' }; 'Planning Time' = 0.1; 'Execution Time' = 0.2 } | ConvertTo-Json -Compress -Depth 5), 'NOTICE: explain finished')
$second = ConvertFrom-ExplainJsonOutput -Lines $validWithMessages
if ($second.Plan.'Node Type' -ne 'Index Scan') { throw 'Teste com mensagens adicionais falhou.' }

Assert-Throws { ConvertFrom-ExplainJsonOutput -Lines @('SET', 'ROLLBACK') } 'ausência de JSON'
Assert-Throws { ConvertFrom-ExplainJsonOutput -Lines @('[{"Plan":') } 'JSON incompleto'

function New-SimulatedPsqlInvoker([object[]]$Responses) {
    return {
        param([string]$ExplainSql, [string]$StderrPath)
        $response = $script:SimulatedResponses[[Math]::Min($script:SimulatedIndex, $script:SimulatedResponses.Count - 1)]
        $script:SimulatedIndex++
        if ($response.StderrExists) { Set-Content -LiteralPath $StderrPath -Value $response.Stderr -Encoding UTF8 }
        [pscustomobject]@{ Stdout = $response.Stdout; ExitCode = $response.ExitCode; StderrPath = $StderrPath }
    }
}

$responses = for ($i = 1; $i -le 10; $i++) {
    $simulatedPlan = [pscustomobject]@{
        Plan = [pscustomobject]@{ 'Node Type' = 'Limit'; 'Actual Rows' = 0; 'Shared Hit Blocks' = 0; 'Shared Read Blocks' = 0 }
        'Planning Time' = $i
        'Execution Time' = $i
    }
    [pscustomobject]@{
        Stdout = @('SET', ('[' + ($simulatedPlan | ConvertTo-Json -Compress -Depth 5) + ']'), 'ROLLBACK')
        ExitCode = 0
        StderrExists = $true
        Stderr = ''
    }
}
$script:SimulatedResponses = $responses
$script:SimulatedIndex = 0
$measurement = Invoke-ExplainMeasurement -Name 'simulated-listing' -Sql 'SELECT 1' -Iterations 10 -PsqlInvoker (New-SimulatedPsqlInvoker $responses)
if ($measurement.iterations -ne 10 -or $measurement.execution_time_ms.median -ne 5.5 -or $measurement.execution_time_ms.p95 -ne 10 -or $measurement.shared_hit_blocks.median -ne 0) { throw 'Teste de fluxo completo, mediana, p95 ou buffers zero falhou.' }

$emptyStdout = [pscustomobject]@{ Stdout = @(); ExitCode = 0; StderrExists = $true; Stderr = '' }
$script:SimulatedResponses = @($emptyStdout); $script:SimulatedIndex = 0
Assert-Throws { Invoke-ExplainMeasurement -Name 'empty-stdout' -Sql 'SELECT 1' -Iterations 1 -PsqlInvoker (New-SimulatedPsqlInvoker @($emptyStdout)) } 'stdout vazio'
$nullStdout = [pscustomobject]@{ Stdout = $null; ExitCode = 0; StderrExists = $false; Stderr = $null }
$script:SimulatedResponses = @($nullStdout); $script:SimulatedIndex = 0
Assert-Throws { Invoke-ExplainMeasurement -Name 'null-stdout' -Sql 'SELECT 1' -Iterations 1 -PsqlInvoker (New-SimulatedPsqlInvoker @($nullStdout)) } 'stdout nulo'
$invalidJson = [pscustomobject]@{ Stdout = @('SET', '[{"Plan":'); ExitCode = 0; StderrExists = $true; Stderr = '' }
$script:SimulatedResponses = @($invalidJson); $script:SimulatedIndex = 0
Assert-Throws { Invoke-ExplainMeasurement -Name 'invalid-json' -Sql 'SELECT 1' -Iterations 1 -PsqlInvoker (New-SimulatedPsqlInvoker @($invalidJson)) } 'JSON inválido'
$failedPsql = [pscustomobject]@{ Stdout = @(); ExitCode = 1; StderrExists = $true; Stderr = 'ERROR: simulated SQL failure' }
$script:SimulatedResponses = @($failedPsql); $script:SimulatedIndex = 0
Assert-Throws { Invoke-ExplainMeasurement -Name 'failed-psql' -Sql 'SELECT 1' -Iterations 1 -PsqlInvoker (New-SimulatedPsqlInvoker @($failedPsql)) } 'exit code diferente de zero'
$missingField = [pscustomobject]@{ Stdout = @('[{"Plan":{"Actual Rows":1,"Shared Hit Blocks":0,"Shared Read Blocks":0},"Execution Time":1}]'); ExitCode = 0; StderrExists = $true; Stderr = '' }
$script:SimulatedResponses = @($missingField); $script:SimulatedIndex = 0
Assert-Throws { Invoke-ExplainMeasurement -Name 'missing-field' -Sql 'SELECT 1' -Iterations 1 -PsqlInvoker (New-SimulatedPsqlInvoker @($missingField)) } 'campo Planning Time ausente'

Write-Output 'Explain JSON and measurement flow tests: 10 passed, 0 failed.'

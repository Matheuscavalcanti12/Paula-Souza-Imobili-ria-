[CmdletBinding()]
param(
    [ValidateSet('one-replica','two-replicas')][string]$Scenario,
    [ValidateRange(30,120)][int]$DurationSeconds = 60,
    [ValidateRange(1,8)][int]$Concurrency = 4,
    [string]$Uri = 'http://127.0.0.1:5180/',
    [string]$ReportPath = '',
    [string[]]$ExpectedInstances = @('node-5181','node-5182'),
    [ValidateRange(1,30)][int]$SampleIntervalSeconds = 5,
    [ValidateRange(1,65535)][int]$PostgresPort = 5434,
    [ValidateRange(1,65535)][int]$RedisPort = 6384,
    [ValidateRange(1,65535)][int]$S3Port = 8333,
    [switch]$AllowUnknownInstances
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($ReportPath)) { throw 'Informe -ReportPath para não perder as evidências.' }
if ($ExpectedInstances.Count -eq 0) { throw 'Informe pelo menos uma replica esperada.' }

function Get-TcpProbe {
    param([string]$Name, [string]$HostName, [int]$Port)
    $watch = [Diagnostics.Stopwatch]::StartNew()
    $client = [Net.Sockets.TcpClient]::new()
    try {
        $task = $client.ConnectAsync($HostName, $Port)
        $completed = $task.Wait(1000)
        if (!$completed -or !$client.Connected) { throw "TCP probe failed: $Name" }
        $watch.Stop()
        return [pscustomobject]@{ name = $Name; port = $Port; available = $true; latency_ms = [math]::Round($watch.Elapsed.TotalMilliseconds,2) }
    } catch {
        $watch.Stop()
        return [pscustomobject]@{ name = $Name; port = $Port; available = $false; latency_ms = $null }
    } finally { $client.Dispose() }
}

function Get-ProcessSnapshot {
    $items = @()
    foreach ($port in 5180,5181,5182,5183,5184,5185) {
        foreach ($connection in @(Get-NetTCPConnection -State Listen -LocalPort $port -ErrorAction SilentlyContinue)) {
            try {
                $process = Get-Process -Id $connection.OwningProcess -ErrorAction Stop
                $items += [pscustomobject]@{ port = $port; pid = $process.Id; process = $process.ProcessName; working_set_mb = [math]::Round($process.WorkingSet64 / 1MB,2); cpu_seconds = [math]::Round($process.TotalProcessorTime.TotalSeconds,3) }
            } catch { }
        }
    }
    @($items | Sort-Object port,pid -Unique)
}

function Get-PostgresConnectionSnapshot {
    [pscustomobject]@{ port = $PostgresPort; tcp_connections_observed = @(Get-NetTCPConnection -RemotePort $PostgresPort -ErrorAction SilentlyContinue).Count }
}

function Invoke-ReplicaProbe {
    param([System.Net.Http.HttpClient]$Client, [string]$TargetUri)
    try {
        $response = $Client.GetAsync($TargetUri).GetAwaiter().GetResult()
        $header = $null; $instance = ''
        [void]($hasHeader = $response.Headers.TryGetValues('X-Instance', [ref]$header))
        if ($hasHeader) { $instance = [string](@($header)[0]) }
        $status = [int]$response.StatusCode; $response.Dispose()
        [pscustomobject]@{ status = $status; instance = $instance }
    } catch { [pscustomobject]@{ status = -1; instance = '' } }
}

[void][Reflection.Assembly]::LoadWithPartialName('System.Net.Http')
$started = [DateTime]::UtcNow
$clients = 1..$Concurrency | ForEach-Object { [System.Net.Http.HttpClient]::new() }
$probeClient = [System.Net.Http.HttpClient]::new()
$rows = [System.Collections.Generic.List[object]]::new()
$samples = [System.Collections.Generic.List[object]]::new()
$topology = [System.Collections.Generic.List[object]]::new()
$until = $started.AddSeconds($DurationSeconds)
$nextSample = $started
try {
    $before = Invoke-ReplicaProbe $probeClient $Uri
    $topology.Add([pscustomobject]@{ phase = 'before'; timestamp_utc = [DateTime]::UtcNow.ToString('O'); status = $before.status; instance = $before.instance })
    if (!$AllowUnknownInstances -and [string]::IsNullOrWhiteSpace($before.instance)) { throw 'Replica identity header X-Instance was not returned before the benchmark.' }
    while ([DateTime]::UtcNow -lt $until) {
        $now = [DateTime]::UtcNow
        if ($now -ge $nextSample) {
            $samples.Add([pscustomobject]@{ timestamp_utc = $now.ToString('O'); processes = @(Get-ProcessSnapshot); postgres = Get-PostgresConnectionSnapshot; dependencies = @(Get-TcpProbe 'redis' '127.0.0.1' $RedisPort; Get-TcpProbe 's3' '127.0.0.1' $S3Port) })
            $nextSample = $now.AddSeconds($SampleIntervalSeconds)
        }
        $batchStart = [Diagnostics.Stopwatch]::StartNew()
        $tasks = @($clients | ForEach-Object { $_.GetAsync($Uri) })
        try { [Threading.Tasks.Task]::WaitAll($tasks, 5000) } catch { }
        $batchStart.Stop()
        foreach ($task in $tasks) {
            if ($task.Status -eq [Threading.Tasks.TaskStatus]::RanToCompletion) {
                $response = $task.Result
                $instance = ''; $header = $null
                [void]($hasHeader = $response.Headers.TryGetValues('X-Instance', [ref]$header))
                if ($hasHeader) { $instance = [string](@($header)[0]) }
                $rows.Add([pscustomobject]@{ timestamp_utc = [DateTime]::UtcNow.ToString('O'); latency_ms = $batchStart.Elapsed.TotalMilliseconds; status = [int]$response.StatusCode; instance = $instance })
                $response.Dispose()
            } else { $rows.Add([pscustomobject]@{ timestamp_utc = [DateTime]::UtcNow.ToString('O'); latency_ms = $batchStart.Elapsed.TotalMilliseconds; status = -1; instance = '' }) }
        }
    }
    $after = Invoke-ReplicaProbe $probeClient $Uri
    $topology.Add([pscustomobject]@{ phase = 'after'; timestamp_utc = [DateTime]::UtcNow.ToString('O'); status = $after.status; instance = $after.instance })
} finally { $clients | ForEach-Object { $_.Dispose() }; $probeClient.Dispose() }
$latencies = @($rows | Where-Object { $_.status -eq 200 } | Select-Object -ExpandProperty latency_ms | Sort-Object)
$attempts = $rows.Count
$errors = @($rows | Where-Object { $_.status -ne 200 }).Count
$percentile = { param([double]$p) if ($latencies.Count -eq 0) { return $null }; [math]::Round($latencies[[math]::Max(0,[math]::Ceiling($latencies.Count*$p)-1)],2) }
$distribution = @($rows | Group-Object instance | ForEach-Object { [pscustomobject]@{ instance = $_.Name; requests = $_.Count } })
$observed = @($distribution | Where-Object { -not [string]::IsNullOrWhiteSpace($_.instance) } | Select-Object -ExpandProperty instance -Unique)
if (!$AllowUnknownInstances) {
    $missing = @($ExpectedInstances | Where-Object { $_ -notin $observed })
    if ($missing.Count -gt 0) { throw "Expected replica(s) did not serve requests: $($missing -join ', ')" }
}
$result = [pscustomobject]@{
    scenario = $Scenario; duration_seconds = $DurationSeconds; concurrency = $Concurrency
    expected_instances = $ExpectedInstances; observed_instances = $observed; topology = $topology; samples = $samples
    offered_requests = $attempts; attended_requests = $latencies.Count; errors_rejections_timeouts = $errors
    offered_throughput_rps = [math]::Round($attempts/$DurationSeconds,2)
    attended_throughput_rps = [math]::Round($latencies.Count/$DurationSeconds,2)
    p50_ms = (&$percentile 0.50); p95_ms = (&$percentile 0.95); p99_ms = (&$percentile 0.99)
    distribution = $distribution; generated_at_utc = [DateTime]::UtcNow.ToString('O')
}
$result | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath $ReportPath -Encoding UTF8
$result

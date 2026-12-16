[CmdletBinding()]
param(
    [ValidateSet(5180,5181,5182,5183,5184,5185)][int[]]$Ports = @(5181,5182,5183,5180),
    [ValidateSet('Redis','S3','Postgres')][string]$Offline,
    [ValidatePattern('^SCALE-[A-F0-9]{12}$')][string]$TrialCode,
    [ValidateRange(0,30000)][int]$TrialDelayMs = 0,
    [switch]$TrialSmtp,
    [ValidateRange(1,65535)][int]$TrialSmtpPort = 1025,
    [string]$Base = "$env:LOCALAPPDATA\PaulaSouza\Scale5434",
    [string]$Root = 'C:\PaulaSouzaInfra\Homologacao-5434',
    [string]$DllPath = ''
)
$ErrorActionPreference = 'Stop'
$project = (Resolve-Path "$PSScriptRoot\..\..").Path
$dll = if ([string]::IsNullOrWhiteSpace($DllPath)) { Join-Path $project 'bin\Debug\net10.0\PaulaSouza.dll' } else { (Resolve-Path -LiteralPath $DllPath).Path }
if (!(Test-Path $dll)) { throw 'Build PaulaSouza.csproj first.' }
foreach ($dir in 'logs','keys','uploads','data') { [void][IO.Directory]::CreateDirectory("$base\$dir") }
foreach ($port in $Ports) {
    if ($Offline -and $port -ne 5185) { throw 'Fault tests require 5185' }
    if ($TrialCode -and $port -notin 5183,5184) { throw 'Trial requires worker port' }
    if ($port -eq 5184 -and !$TrialCode) { throw 'Second worker requires trial' }
    if (Get-NetTCPConnection -State Listen -LocalPort $port -ErrorAction SilentlyContinue) { throw "Port $port in use" }
    $start = New-Object System.Diagnostics.ProcessStartInfo
    $start.FileName = (Get-Command dotnet.exe).Source
    $start.WorkingDirectory = $project
    $start.Arguments = '"' + $dll + '"'
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.WindowStyle = 'Hidden'
    $vars = $start.EnvironmentVariables
    $vars['ASPNETCORE_URLS'] = "http://127.0.0.1:$port"
    $vars['DOTNET_ENVIRONMENT'] = $vars['ASPNETCORE_ENVIRONMENT'] = 'Development'
    $vars['InstanceId'] = "node-$port"
    $vars['Telemetry__DiagnosticsEndpointEnabled'] = 'true'
    $vars['AllowedHosts'] = 'localhost;127.0.0.1'
    if ($port -eq 5180) {
        $vars['DOTNET_ENVIRONMENT'] = $vars['ASPNETCORE_ENVIRONMENT'] = 'Proxy'
    } else {
        $metadata = Get-Content "$root\instance.json" -Raw | ConvertFrom-Json
        $store = Import-Clixml -LiteralPath "$root\credentials.$env:USERNAME.xml"
        if ($metadata.Host -ne '127.0.0.1' -or $metadata.Port -ne 5434 -or $store.Database -ne 'paula_souza_homologacao' -or $store.Database -ne $metadata.Database -or $store.CreatedBy -ne [Security.Principal.WindowsIdentity]::GetCurrent().Name) { throw 'Invalid homologation identity' }
        $cs = New-Object System.Data.Common.DbConnectionStringBuilder
        $cs['Host']='127.0.0.1'
        $cs['Port']='5434'
        $cs['Database']=$store.Database
        $cs['Username']=$store.App.UserName
        $cs['Password']=$store.App.GetNetworkCredential().Password
        $cs['Application Name']="ps-scale-$port"
        $vars['ConnectionStrings__Default']=$cs.ConnectionString
        $redis = (Get-Content "$base\secrets\redis.conf" | Where-Object { $_ -match '^requirepass ' }) -replace '^requirepass ',''
        if (!$redis) { throw 'Redis password missing' }
        $vars['ConnectionStrings__Redis']="127.0.0.1:6384,password=$redis,abortConnect=false,asyncTimeout=1500"
        $c=(Get-Content "$base\secrets\s3.json" -Raw | ConvertFrom-Json).identities[0].credentials[0]
        $vars['ObjectStorage__Provider']='S3'
        $vars['ObjectStorage__Endpoint']='http://127.0.0.1:8333'
        $vars['ObjectStorage__Bucket']='ps-synthetic'
        $vars['ObjectStorage__AccessKey']=$c.accessKey
        $vars['ObjectStorage__SecretKey']=$c.secretKey
        $vars['Storage__Root']=$base
        $vars['Storage__Shared']='true'
        $vars['DataProtection__ApplicationName']='PaulaSouza.Scale5434'
        $vars['ObjectStorage__TimeoutSeconds']='5'
        $vars['Database__MaximumPoolSize']='8'
        $vars['Concurrency__PermitLimit']='6'
        $vars['Concurrency__QueueLimit']='2'
        $vars['Backups__Mode']='disabled'
        $vars['Smtp__Host']=''
        $vars['TrustedProxies__0']='127.0.0.1'
        $vars['ProcessRole']=if ($port -in 5183,5184) { 'Worker' } else { 'Web' }
        $captureDiagnostics = ($port -eq 5185 -or $TrialCode)
        if ($captureDiagnostics) {
            $vars['Reports__TrialCode']=$TrialCode
            $vars['Reports__TrialDelayMs']=[string]$TrialDelayMs
            if ($TrialSmtp) {
                $vars['Reports__TrialSmtp']='true'
                $vars['Smtp__Host']='127.0.0.1'
                $vars['Smtp__Port']=[string]$TrialSmtpPort
                $vars['Smtp__EnableSsl']='false'
                $vars['Smtp__From']='trial@example.invalid'
            }
            $start.RedirectStandardOutput=$true
            $start.RedirectStandardError=$true
            $vars['Logging__LogLevel__Default']='Warning'
            $vars['Logging__LogLevel__PaulaSouza.Services.MonthlyOwnerReportWorker']='Information'
        }
        switch ($Offline) {
            'Redis' { $vars['ConnectionStrings__Redis']='127.0.0.1:1,abortConnect=false,connectTimeout=500,connectRetry=0,asyncTimeout=1000' }
            'S3' { $vars['ObjectStorage__Endpoint']='http://127.0.0.1:1' }
            'Postgres' { $cs['Port']='1'; $vars['ConnectionStrings__Default']=$cs.ConnectionString }
        }
    }
    $process = [Diagnostics.Process]::Start($start)
    $process.Id | Set-Content "$base\logs\$port.pid"
    $stdoutTask = if ($captureDiagnostics) { $process.StandardOutput.ReadToEndAsync() } else { $null }
    $stderrTask = if ($captureDiagnostics) { $process.StandardError.ReadToEndAsync() } else { $null }
    Write-Output "Port $port PID $($process.Id)"
    if ($TrialCode) {
        if (!$process.WaitForExit(90000)) { $process.Kill(); throw 'Trial timeout' }
        $stdout = $stdoutTask.GetAwaiter().GetResult()
        $stderr = $stderrTask.GetAwaiter().GetResult()
        $stdout | Set-Content "$base\logs\$port.stdout.log" -Encoding UTF8
        $stderr | Set-Content "$base\logs\$port.stderr.log" -Encoding UTF8
        $stdout -split "`n" | Where-Object { $_ -match 'lock|mensal|confirmados|Falha' }
        continue
    }
    if ($Offline) { continue }
    $deadline = [DateTime]::UtcNow.AddSeconds(30)
    do {
        if ($process.HasExited) {
            if ($captureDiagnostics) {
                $stdoutTask.GetAwaiter().GetResult() | Set-Content "$base\logs\$port.stdout.log" -Encoding UTF8
                $stderrTask.GetAwaiter().GetResult() | Set-Content "$base\logs\$port.stderr.log" -Encoding UTF8
            }
            throw "Process on $port exited with code $($process.ExitCode). Diagnostics: $base\logs\$port.stdout.log and $base\logs\$port.stderr.log"
        }
        try {
            $health = Invoke-WebRequest -UseBasicParsing -TimeoutSec 3 -Uri "http://127.0.0.1:$port/health/ready"
            if ($health.StatusCode -eq 200 -and $health.Content -eq 'Healthy') { break }
        } catch { Start-Sleep -Milliseconds 500 }
        if ([DateTime]::UtcNow -ge $deadline) { throw "Readiness timeout on $port" }
    } while ($true)
    Write-Output "Healthy on $port"
}

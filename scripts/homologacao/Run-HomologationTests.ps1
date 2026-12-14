[CmdletBinding()]
param(
    [string]$Root = 'C:\PaulaSouzaInfra\Homologacao-5434',
    [string]$PgBin = 'C:\Program Files\PostgreSQL\19\bin',
    [string]$TestsRoot = (Join-Path (Get-Location) 'tests'),
    [string]$ArtifactsRoot = '',
    [switch]$NoRestore
)

$ErrorActionPreference = 'Stop'
$credentialsPath = Join-Path $Root ("credentials.{0}.xml" -f $env:USERNAME)
$metadataPath = Join-Path $Root 'instance.json'
if (!(Test-Path -LiteralPath $credentialsPath)) { throw "Credenciais da identidade atual não encontradas: $credentialsPath" }
if (!(Test-Path -LiteralPath $metadataPath)) { throw "Metadados da instância não encontrados: $metadataPath" }
if (!(Test-Path -LiteralPath (Join-Path $PgBin 'psql.exe'))) { throw "psql.exe não encontrado em $PgBin" }

$metadata = Get-Content -LiteralPath $metadataPath -Raw | ConvertFrom-Json
if ($metadata.Host -ne '127.0.0.1' -or [int]$metadata.Port -ne 5434 -or $metadata.Database -ne 'paula_souza_homologacao') { throw 'Invalid homologation identity or official database target.' }
if ($metadata.Host -ne '127.0.0.1' -or [int]$metadata.Port -ne 5434 -or $metadata.Database -eq 'paula_souza') { throw 'Identidade de homologação inválida ou apontando para o banco oficial.' }
$store = Import-Clixml -LiteralPath $credentialsPath
$identity = [System.Security.Principal.WindowsIdentity]::GetCurrent().Name
if ($store.CreatedBy -ne $identity) { throw "As credenciais foram protegidas para outra identidade Windows: $($store.CreatedBy)" }

$appPassword = $store.App.GetNetworkCredential().Password

function ConvertTo-NpgsqlConnectionValue([string]$Value) {
    if ($Value -notmatch '[;"''\s]') { return $Value }
    return '"' + $Value.Replace('\', '\\').Replace('"', '\"') + '"'
}

$connection = @(
    "Host=$(ConvertTo-NpgsqlConnectionValue '127.0.0.1')"
    'Port=5434'
    "Database=$(ConvertTo-NpgsqlConnectionValue $store.Database)"
    "Username=$(ConvertTo-NpgsqlConnectionValue $store.App.UserName)"
    "Password=$(ConvertTo-NpgsqlConnectionValue $appPassword)"
    'SSL Mode=Prefer'
    'Pooling=true'
) -join ';'

$env:PAULASOUZA_HOMOLOG_CONNECTION = $connection
$env:PGPASSWORD = $appPassword
try {
    $identityProbe = & (Join-Path $PgBin 'psql.exe') -X -A -t -w -v ON_ERROR_STOP=1 -F '|' -h 127.0.0.1 -p 5434 -U $store.App.UserName -d $store.Database -c "SELECT current_database(), current_user, host(inet_server_addr()), inet_server_port(), rolsuper FROM pg_roles WHERE rolname = current_user;"
    $identityExitCode = $LASTEXITCODE
    if ($identityExitCode -ne 0) { throw "psql identity query failed with exit code $identityExitCode." }
    $identityFields = (($identityProbe -join "`n").Trim() -split '\|', -1 | ForEach-Object { $_.Trim() })
    if ($identityFields.Count -ne 5) { throw "PostgreSQL identity query returned $($identityFields.Count) fields; expected 5." }
    $fieldNames = @('current_database', 'current_user', 'host', 'inet_server_port', 'rolsuper')
    $expectedFields = @($store.Database, $store.App.UserName, '127.0.0.1', '5434', 'false')
    $actualBool = switch ($identityFields[4].ToLowerInvariant()) { 'f' { 'false' } 'false' { 'false' } 't' { 'true' } 'true' { 'true' } default { $identityFields[4] } }
    $actualFields = @($identityFields[0], $identityFields[1], $identityFields[2], $identityFields[3], $actualBool)
    for ($index = 0; $index -lt $expectedFields.Count; $index++) {
        if ($actualFields[$index] -ne $expectedFields[$index]) { throw "PostgreSQL identity mismatch for $($fieldNames[$index]). Expected '$($expectedFields[$index])'; received '$($identityFields[$index])'." }
    }
    if ([string]::IsNullOrWhiteSpace($ArtifactsRoot)) {
        $ArtifactsRoot = Join-Path $Root ("test-artifacts\{0}" -f (Get-Date -Format 'yyyyMMdd-HHmmss'))
    }
    New-Item -ItemType Directory -Path $ArtifactsRoot -Force | Out-Null
    $projects = @(Get-ChildItem -LiteralPath $TestsRoot -Filter '*.csproj' -File -Recurse | Sort-Object FullName)
    if ($projects.Count -eq 0) { throw "Nenhum projeto de testes foi encontrado em $TestsRoot" }
    $failed = [System.Collections.Generic.List[string]]::new()
    $total = 0
    foreach ($project in $projects) {
        if ([string]::IsNullOrWhiteSpace($env:PAULASOUZA_HOMOLOG_CONNECTION)) { throw "PAULASOUZA_HOMOLOG_CONNECTION is missing before $($project.Name)." }
        $projectArtifacts = Join-Path $ArtifactsRoot $project.BaseName
        $projectOutput = Join-Path $projectArtifacts 'bin'
        $projectResults = Join-Path $projectArtifacts 'test-results'
        New-Item -ItemType Directory -Path $projectArtifacts, $projectOutput, $projectResults -Force | Out-Null
        $msbuildProperties = @('Configuration=Homologation', "OutputPath=$projectOutput\", 'UseAppHost=false')
        $dotnetProperties = @($msbuildProperties | ForEach-Object { "-p:$($_)" })
        if (-not $NoRestore) {
            $restoreArguments = @('restore', $project.FullName, '--verbosity', 'minimal') + $dotnetProperties
            & dotnet @restoreArguments
            $restoreExitCode = $LASTEXITCODE
            if ($restoreExitCode -ne 0) { throw "Restore falhou para $($project.Name) com código $restoreExitCode." }
        }
        $arguments = @('test', $project.FullName, '--verbosity', 'minimal', '--results-directory', $projectResults) + $dotnetProperties
        if ($NoRestore) { $arguments += '--no-restore' }
        & dotnet @arguments
        if ($LASTEXITCODE -ne 0) { $failed.Add($project.Name) }
        $total++
    }
    if ($failed.Count -gt 0) { throw "Projetos de teste reprovados: $($failed -join ', ')" }
    Write-Output "Projetos de teste executados: $total"
    Write-Output "Endpoint validado: 127.0.0.1:5434/$($store.Database)"
} finally {
    Remove-Item Env:PAULASOUZA_HOMOLOG_CONNECTION -ErrorAction SilentlyContinue
    Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue
}

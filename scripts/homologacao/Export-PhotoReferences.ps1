[CmdletBinding()]
param(
    [string]$Root = 'C:\PaulaSouzaInfra\Homologacao-5434',
    [string]$PgBin = 'C:\Program Files\PostgreSQL\19\bin',
    [string]$OutputPath = ''
)

$ErrorActionPreference = 'Stop'
$metadataPath = Join-Path $Root 'instance.json'
$credentialsPath = Join-Path $Root ("credentials.{0}.xml" -f $env:USERNAME)
$psqlPath = Join-Path $PgBin 'psql.exe'
foreach ($path in @($metadataPath, $credentialsPath, $psqlPath)) { if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Arquivo operacional não encontrado: $path" } }
$metadata = Get-Content -LiteralPath $metadataPath -Raw | ConvertFrom-Json
if ($metadata.Host -ne '127.0.0.1' -or [int]$metadata.Port -ne 5434 -or $metadata.Database -ne 'paula_souza_homologacao') { throw 'Destino recusado: somente a homologação 127.0.0.1:5434 é permitida.' }
$store = Import-Clixml -LiteralPath $credentialsPath
if ($store.CreatedBy -ne [System.Security.Principal.WindowsIdentity]::GetCurrent().Name) { throw 'As credenciais DPAPI pertencem a outra identidade Windows.' }
$password = $store.App.GetNetworkCredential().Password
if ([string]::IsNullOrWhiteSpace($OutputPath)) { $OutputPath = Join-Path $Root 'reports\photo-references.json' }
New-Item -ItemType Directory -Path (Split-Path -Parent $OutputPath) -Force | Out-Null
$env:PGPASSWORD = $password
try {
    $probe = & $psqlPath -X -A -t -w -v ON_ERROR_STOP=1 -F '|' -h 127.0.0.1 -p 5434 -U $store.App.UserName -d $store.Database -c "SELECT current_database(), current_user, host(inet_server_addr()), inet_server_port();"
    $probeExit = $LASTEXITCODE
    if ($probeExit -ne 0) { throw "Validação PostgreSQL falhou com código $probeExit." }
    $fields = (($probe -join '') -split '\|') | ForEach-Object Trim
    if ($fields.Count -ne 4 -or $fields[0] -ne $store.Database -or $fields[1] -ne $store.App.UserName -or $fields[2] -ne '127.0.0.1' -or $fields[3] -ne '5434') { throw 'A identidade da homologação não foi confirmada.' }
    $query = "SELECT json_build_object('PropertyId',p.id::text,'PropertyCode',p.code,'PhotoId',pp.id::text,'StorageKey',pp.storage_key,'SortOrder',pp.sort_order,'Published',p.status='Publicado','IsPrimary',pp.sort_order=0)::text FROM property_photos pp INNER JOIN properties p ON p.id=pp.property_id ORDER BY p.code,pp.sort_order,pp.id;"
    $lines = @(& $psqlPath -X -A -t -w -v ON_ERROR_STOP=1 -F '|' -h 127.0.0.1 -p 5434 -U $store.App.UserName -d $store.Database -c $query)
    $exitCode = $LASTEXITCODE
    if ($exitCode -ne 0) { throw "Exportação de referências falhou com código $exitCode." }
    $references = foreach ($line in $lines) { if (![string]::IsNullOrWhiteSpace([string]$line)) { [string]$line | ConvertFrom-Json } }
    $references | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $OutputPath -Encoding UTF8
    Write-Output "Referências exportadas: $(@($references).Count)"
    Write-Output "Arquivo: $OutputPath"
} finally { Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue; $password = $null }

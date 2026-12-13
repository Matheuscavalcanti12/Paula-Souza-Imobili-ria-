[CmdletBinding()]
param(
    [string]$BaseUrl = "http://localhost:5080",
    [string]$PublicCode
)

$ErrorActionPreference = "Stop"

function Invoke-CheckedGet([string]$Uri) {
    try {
        return Invoke-WebRequest -Uri $Uri -Method Get -UseBasicParsing
    } catch {
        throw "GET $Uri falhou: $($_.Exception.Message)"
    }
}

function Assert-NoPrivateFields([object]$Json, [string]$Context) {
    $forbidden = @("ownerName", "ownerPhone", "ownerEmail", "exactAddress", "status", "sourceUrl", "sourceUpdatedAt", "viewCount", "uniqueViewerCount")
    $names = @($Json.PSObject.Properties.Name)
    $found = $names | Where-Object { $_ -in $forbidden }
    if ($found) { throw "$Context expôs campos privados/internos: $($found -join ', ')" }
}

$list = Invoke-CheckedGet "$BaseUrl/api/properties?Page=1&PageSize=1"
if ($list.StatusCode -ne 200) { throw "A listagem pública retornou HTTP $($list.StatusCode)." }
$payload = $list.Content | ConvertFrom-Json
Assert-NoPrivateFields $payload "Lista pública"
foreach ($item in @($payload.items)) { Assert-NoPrivateFields $item "Item público" }

try {
    Invoke-WebRequest -Uri "$BaseUrl/api/properties" -Method Post -ContentType "application/json" -Body "{}" -UseBasicParsing | Out-Null
    throw "Endpoint administrativo aceitou POST sem autenticação."
} catch {
    if ($_.Exception.Response.StatusCode.value__ -notin @(401, 403, 400)) { throw }
}

if ($PublicCode) {
    $detail = Invoke-CheckedGet "$BaseUrl/api/properties/$([uri]::EscapeDataString($PublicCode))"
    if ($detail.StatusCode -ne 200) { throw "Detalhe público retornou HTTP $($detail.StatusCode)." }
    Assert-NoPrivateFields ($detail.Content | ConvertFrom-Json) "Detalhe público"
}

Write-Output "OK: contratos públicos sem campos privados e escrita administrativa sem autenticação bloqueada."

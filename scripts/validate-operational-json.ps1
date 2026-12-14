[CmdletBinding()]
param(
    [string]$Root = ''
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($Root)) { $Root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path }
$files = @('runtime-data/leads.json', 'runtime-data/appointments.json', 'runtime-data/property-history.json')
$summary = @()

foreach ($relative in $files) {
    $path = Join-Path $Root $relative
    if (-not (Test-Path -LiteralPath $path)) {
        $summary += [pscustomobject]@{ File = $relative; Exists = $false; Records = 0; DuplicateIds = 0; InvalidIds = 0 }
        continue
    }

    $records = @((ConvertFrom-Json (Get-Content -LiteralPath $path -Raw)))
    $ids = @($records | ForEach-Object { $_.id } | Where-Object { $_ })
    $duplicateIds = @($ids | Group-Object | Where-Object Count -gt 1).Count
    $invalidIds = @($ids | Where-Object { -not [Guid]::TryParse($_, [ref]([Guid]::Empty)) }).Count
    $summary += [pscustomobject]@{ File = $relative; Exists = $true; Records = $records.Count; DuplicateIds = $duplicateIds; InvalidIds = $invalidIds }
}

$summary | Format-Table -AutoSize
if (@($summary | Where-Object { $_.DuplicateIds -gt 0 -or $_.InvalidIds -gt 0 }).Count -gt 0) {
    throw 'Validação falhou: existem IDs duplicados ou inválidos.'
}
Write-Output 'OK: JSONs operacionais válidos para preparação de importação.'

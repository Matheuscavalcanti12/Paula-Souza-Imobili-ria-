[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory)] [string]$ManifestPath,
    [Parameter(Mandatory)] [string]$SourceRoot,
    [Parameter(Mandatory)] [string]$DestinationRoot,
    [ValidateRange(1, 1)] [int]$MaxConcurrent = 1,
    [switch]$Apply
)

$ErrorActionPreference = 'Stop'
if (!(Test-Path -LiteralPath $ManifestPath -PathType Leaf)) { throw "Manifesto não encontrado: $ManifestPath" }
if (!(Test-Path -LiteralPath $SourceRoot -PathType Container)) { throw "Origem não encontrada: $SourceRoot" }
New-Item -ItemType Directory -Path $DestinationRoot -Force | Out-Null
$document = Get-Content -LiteralPath $ManifestPath -Raw | ConvertFrom-Json
$items = @($document.Items | Where-Object { $_.Exists -eq $true -and -not [string]::IsNullOrWhiteSpace([string]$_.StorageKey) })
$report = [System.Collections.Generic.List[object]]::new()
foreach ($item in $items) {
    $key = ([string]$item.StorageKey).TrimStart('/').Replace('/', [IO.Path]::DirectorySeparatorChar)
    if ($key -match '(^|[\\/])\.\.([\\/]|$)' -or [IO.Path]::IsPathRooted($key) -or $key.Contains(':')) { $report.Add([pscustomobject]@{ StorageKey=$item.StorageKey; Status='rejected'; Reason='path-traversal' }); continue }
    $source = Join-Path $SourceRoot $key
    $destination = Join-Path $DestinationRoot $key
    if (!(Test-Path -LiteralPath $source -PathType Leaf)) { $report.Add([pscustomobject]@{ StorageKey=$item.StorageKey; Status='missing'; Reason='source-file-not-found' }); continue }
    $sourceHash = (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash.ToLowerInvariant()
    if (![string]::IsNullOrWhiteSpace([string]$item.Sha256) -and $sourceHash -ne ([string]$item.Sha256).ToLowerInvariant()) { $report.Add([pscustomobject]@{ StorageKey=$item.StorageKey; Status='rejected'; Reason='source-hash-mismatch' }); continue }
    if (Test-Path -LiteralPath $destination -PathType Leaf) {
        $destinationHash = (Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash.ToLowerInvariant()
        $status = if ($destinationHash -eq $sourceHash) { 'already-present' } else { 'conflict' }
        $report.Add([pscustomobject]@{ StorageKey=$item.StorageKey; Status=$status; SourceSha256=$sourceHash; DestinationSha256=$destinationHash })
        continue
    }
    if ($Apply -and $PSCmdlet.ShouldProcess($item.StorageKey, 'Copiar objeto sem excluir o original')) {
        New-Item -ItemType Directory -Path (Split-Path -Parent $destination) -Force | Out-Null
        Copy-Item -LiteralPath $source -Destination $destination
        $copiedHash = (Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($copiedHash -ne $sourceHash) { throw "Falha de verificação após cópia: $($item.StorageKey)" }
        $report.Add([pscustomobject]@{ StorageKey=$item.StorageKey; Status='copied'; Sha256=$copiedHash })
    } else { $report.Add([pscustomobject]@{ StorageKey=$item.StorageKey; Status='planned'; Sha256=$sourceHash }) }
}
$reportPath = Join-Path ([IO.Path]::GetDirectoryName($ManifestPath)) 'object-migration-report.json'
[pscustomobject]@{ GeneratedAtUtc=[DateTime]::UtcNow.ToString('O'); DryRun=(-not $Apply); Items=@($report) } | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $reportPath -Encoding UTF8
Write-Output "Relatório de migração: $reportPath"

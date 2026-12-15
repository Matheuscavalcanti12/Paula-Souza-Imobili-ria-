[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string]$ManifestPath,
    [Parameter(Mandatory)] [string]$OutputPath,
    [string[]]$SearchRoot = @()
)

$ErrorActionPreference = 'Stop'
if (!(Test-Path -LiteralPath $ManifestPath -PathType Leaf)) { throw "Manifesto não encontrado: $ManifestPath" }
$document = Get-Content -LiteralPath $ManifestPath -Raw | ConvertFrom-Json
$missing = @($document.Items | Where-Object { $_.Exists -eq $false -and -not [string]::IsNullOrWhiteSpace([string]$_.StorageKey) })
$roots = @($SearchRoot | Where-Object { Test-Path -LiteralPath $_ -PathType Container })

function Get-NormalizedKey([string]$Key) {
    $value = $Key.Trim().Replace('\', '/').TrimStart('/')
    if ($value -match '(^|/)\.\.?(/|$)|^[A-Za-z]:|^/') { throw "Storage key inválida no manifesto." }
    while ($value.StartsWith('uploads/')) { $value = $value.Substring(8) }
    return $value.ToLowerInvariant()
}

$files = foreach ($root in $roots) {
    foreach ($file in Get-ChildItem -LiteralPath $root -File -Recurse) {
        $rootUri = [Uri]::new(([IO.Path]::GetFullPath($root).TrimEnd('\') + '\'))
        $fileUri = [Uri]::new([IO.Path]::GetFullPath($file.FullName))
        $relative = [Uri]::UnescapeDataString($rootUri.MakeRelativeUri($fileUri).ToString()).Replace('\', '/')
        $key = Get-NormalizedKey $relative
        [pscustomobject]@{ Root = $root; Path = $file.FullName; Key = $key; Sha256 = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant(); Length = $file.Length }
    }
}

$results = foreach ($item in $missing) {
    $key = Get-NormalizedKey ([string]$item.StorageKey)
    $matches = @($files | Where-Object Key -eq $key)
    [pscustomobject]@{
        PropertyId = $item.PropertyId
        PropertyCode = $item.PropertyCode
        PhotoId = $item.PhotoId
        StorageKey = $item.StorageKey
        Published = $item.Published
        IsPrimary = $item.IsPrimary
        MatchCount = $matches.Count
        Matches = @($matches | Select-Object Root, Path, Length, Sha256)
        Status = if ($matches.Count -eq 0) { 'not-found' } elseif ($matches.Count -eq 1) { 'exact-path-match' } elseif (@($matches.Sha256 | Select-Object -Unique).Count -eq 1) { 'duplicate-identical-content' } else { 'content-conflict' }
    }
}

$parent = Split-Path -Parent $OutputPath
if ($parent) { New-Item -ItemType Directory -Path $parent -Force | Out-Null }
[pscustomobject]@{
    GeneratedAtUtc = [DateTime]::UtcNow.ToString('O')
    ManifestPath = $ManifestPath
    SearchRoots = $roots
    MissingReferenceCount = $results.Count
    AffectedPropertyCount = @($results.PropertyId | Select-Object -Unique).Count
    ExactMatches = @($results | Where-Object Status -eq 'exact-path-match').Count
    NotFound = @($results | Where-Object Status -eq 'not-found').Count
    ContentConflicts = @($results | Where-Object Status -eq 'content-conflict').Count
    Items = @($results)
} | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $OutputPath -Encoding UTF8
Write-Output "Relatório de referências ausentes: $OutputPath"

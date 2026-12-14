[CmdletBinding()]
param(
    [string]$Root,
    [string]$OutputPath,
    [string]$PhotoReferencesPath = ''
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($Root)) { $Root = (Get-Location).Path }
if ([string]::IsNullOrWhiteSpace($OutputPath)) { $OutputPath = Join-Path ([System.IO.Path]::GetTempPath()) 'paulasouza-photo-manifest.json' }

$catalogCandidates = @(
    (Join-Path $Root 'Data\properties.json'),
    (Join-Path $Root 'runtime-data\properties.json'),
    (Join-Path $Root 'data\properties.json')
)
$catalogPath = $catalogCandidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
$uploadRoots = @(
    (Join-Path $Root 'wwwroot\uploads'),
    (Join-Path $Root 'runtime-data\uploads')
) | Where-Object { Test-Path -LiteralPath $_ }

if ($uploadRoots.Count -eq 0) { throw 'Nenhuma raiz de fotografias foi encontrada.' }

$references = @{}
$referenceRecords = [System.Collections.Generic.List[object]]::new()
$referenceStorageKeys = @{}

function Get-JsonPropertyValue([object]$Object, [string]$Name) {
    if ($null -eq $Object -or $null -eq $Object.PSObject) { return $null }
    $property = @($Object.PSObject.Properties | Where-Object { $_.Name -ieq $Name } | Select-Object -First 1)
    if ($property.Count -eq 0) { return $null }
    return $property[0].Value
}

function Get-ComparisonKey([string]$StorageKey) {
    if ([string]::IsNullOrWhiteSpace($StorageKey)) { throw 'StorageKey vazio.' }
    $value = $StorageKey.Trim().Replace('\', '/')
    if ($value -match '^[A-Za-z]:|^\\|(^|/)\.\.?(/|$)') { throw "StorageKey inseguro ou absoluto: $StorageKey" }
    while ($value.StartsWith('/')) { $value = $value.Substring(1) }
    return $value.ToLowerInvariant()
}

function Get-ComparisonVariants([string]$StorageKey) {
    $key = Get-ComparisonKey $StorageKey
    $variants = New-Object System.Collections.Generic.List[string]
    $null = $variants.Add($key)
    if ($key.StartsWith('wwwroot/uploads/')) { $null = $variants.Add($key.Substring(16)) }
    if ($key.StartsWith('runtime-data/uploads/')) { $null = $variants.Add($key.Substring(21)) }
    if ($key.StartsWith('uploads/')) { $null = $variants.Add($key.Substring(8)) }
    $null = $variants.Add("uploads/$key")
    $null = $variants.Add("wwwroot/uploads/$key")
    return @($variants | Select-Object -Unique)
}

function Add-Reference([object]$Reference) {
    $null = $referenceRecords.Add($Reference)
    foreach ($key in @(Get-ComparisonVariants $Reference.StorageKey)) {
        if (!$references.ContainsKey($key)) { $references[$key] = New-Object System.Collections.Generic.List[object] }
        $null = $references[$key].Add($Reference)
    }
    $canonical = Get-ComparisonKey $Reference.StorageKey
    if (!$referenceStorageKeys.ContainsKey($canonical)) { $referenceStorageKeys[$canonical] = New-Object System.Collections.Generic.List[object] }
    $null = $referenceStorageKeys[$canonical].Add($Reference)
}
if ($false -and $catalogPath) {
    $catalog = Get-Content -LiteralPath $catalogPath -Raw | ConvertFrom-Json
    foreach ($property in @($catalog)) {
        $order = 0
        foreach ($photo in @($property.Photos)) {
            if ([string]::IsNullOrWhiteSpace([string]$photo)) { continue }
            $key = ([string]$photo).TrimStart('/') -replace '/', '\'
            Add-Reference ([pscustomobject]@{
                ReferenceId = [Guid]::NewGuid().ToString('N')
                PropertyId = $null
                PropertyCode = [string]$property.Code
                StorageKey = ([string]$photo).TrimStart('/')
                SortOrder = $order
                Reference = [string]$photo
                IsPrimary = ($order -eq 0)
                Matched = $false
            })
            $order++
        }
    }
}
if ([string]::IsNullOrWhiteSpace($PhotoReferencesPath)) { throw 'PhotoReferencesPath is required.' }
if (![string]::IsNullOrWhiteSpace($PhotoReferencesPath)) {
    if (!(Test-Path -LiteralPath $PhotoReferencesPath -PathType Leaf)) { throw "Referências de fotografias não encontradas: $PhotoReferencesPath" }
    $referenceRaw = Get-Content -LiteralPath $PhotoReferencesPath -Raw
    if ([string]::IsNullOrWhiteSpace($referenceRaw)) { throw 'The photo reference file is empty.' }
    try { $referenceDocument = $referenceRaw | ConvertFrom-Json } catch { throw "Invalid photo reference JSON: $($_.Exception.Message)" }
    if ($null -eq $referenceDocument) { throw 'The photo reference document is null.' }
    $itemsProperty = @($referenceDocument.PSObject.Properties | Where-Object { $_.Name -ieq 'Items' -or $_.Name -ieq 'References' } | Select-Object -First 1)
    if ($referenceDocument -is [System.Array]) { $referenceItems = @($referenceDocument) }
    elseif ($itemsProperty.Count -gt 0) { $referenceItems = @($itemsProperty[0].Value) }
    else { $referenceItems = @($referenceDocument) }
    if ($referenceItems.Count -eq 0) { throw 'The photo reference document has no items.' }
    $referenceIndex = 0
    foreach ($item in $referenceItems) {
        $propertyId = $item.PropertyId
        $photoId = $item.PhotoId
        $storageKey = [string]$item.StorageKey
        if ([string]::IsNullOrWhiteSpace($storageKey) -or $null -eq $propertyId -or $null -eq $photoId -or $null -eq $item.SortOrder) {
            throw "Invalid photo reference at item $referenceIndex. Required fields: PropertyId, PhotoId, StorageKey and SortOrder."
        }
        if ($storageKey.Replace('\', '/') -match '(^|/)\.\.?(/|$)|^[A-Za-z]:|^\\') { throw "Unsafe photo StorageKey at item $referenceIndex." }
        Add-Reference ([pscustomobject]@{
            ReferenceId = [Guid]::NewGuid().ToString('N')
            PropertyId = [string]$propertyId
            PropertyCode = if ($item.PropertyCode) { [string]$item.PropertyCode } else { $null }
            PhotoId = [string]$photoId
            StorageKey = $storageKey
            SortOrder = [int]$item.SortOrder
            Reference = $storageKey
            Published = [bool]$item.Published
            IsPrimary = [bool]$item.IsPrimary
            Matched = $false
        })
        $referenceIndex++
    }
}

$manifest = [System.Collections.Generic.List[object]]::new()
foreach ($rootPath in $uploadRoots) {
    foreach ($file in Get-ChildItem -LiteralPath $rootPath -File -Recurse) {
        $rootUri = [Uri]::new(([System.IO.Path]::GetFullPath($Root).TrimEnd('\') + '\'))
        $fileUri = [Uri]::new([System.IO.Path]::GetFullPath($file.FullName))
        $relative = [Uri]::UnescapeDataString($rootUri.MakeRelativeUri($fileUri).ToString()).Replace('\', '/')
        $uploadRelative = [Uri]::UnescapeDataString(([Uri]::new(([System.IO.Path]::GetFullPath($rootPath).TrimEnd('\') + '\'))).MakeRelativeUri($fileUri).ToString()).Replace('\', '/')
        $hash = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
        $candidateKeys = @()
        $candidateKeys += @(Get-ComparisonVariants $relative)
        $candidateKeys += @(Get-ComparisonVariants $uploadRelative)
        $candidateKeys = @($candidateKeys | Select-Object -Unique)
        $matchedReferences = @($candidateKeys | ForEach-Object { if ($references.ContainsKey($_)) { @($references[$_]) } } | Where-Object { $_ -and $_.PSObject.Properties['StorageKey'] } | Group-Object ReferenceId | ForEach-Object { $_.Group[0] })
        $reference = $matchedReferences | Select-Object -First 1
        foreach ($matchedReference in @($matchedReferences)) {
            $matchedReference.Matched = $true
            if ($matchedReference.PSObject.Properties['MatchedFiles']) { $matchedReference.MatchedFiles.Add($file.FullName) }
        }
        $manifest.Add([pscustomobject]@{
            PropertyId = if ($reference) { $reference.PropertyId } else { $null }
            PropertyCode = if ($reference) { $reference.PropertyCode } else { $null }
            PhotoId = if ($reference) { $reference.PhotoId } else { $null }
            StorageKey = if ($reference) { $reference.StorageKey } else { $null }
            PhotoReference = if ($reference) { $reference.Reference } else { $null }
            StoragePath = $relative
            FileName = $file.Name
            Length = $file.Length
            Sha256 = $hash
            SortOrder = if ($reference) { $reference.SortOrder } else { $null }
            Published = if ($reference) { $reference.Published } else { $null }
            IsPrimary = if ($reference) { $reference.IsPrimary } else { $null }
            Exists = $true
        })
    }
}
$missingReferences = @($referenceRecords | Where-Object { -not $_.Matched } | Sort-Object ReferenceId -Unique)
foreach ($reference in $missingReferences) {
    $manifest.Add([pscustomobject]@{
        PropertyId = $reference.PropertyId
        PropertyCode = $reference.PropertyCode
        PhotoId = $reference.PhotoId
        StorageKey = $reference.StorageKey
        PhotoReference = $reference.Reference
        StoragePath = $null
        FileName = [IO.Path]::GetFileName($reference.StorageKey)
        Length = $null
        Sha256 = $null
        SortOrder = $reference.SortOrder
        Published = $reference.Published
        Exists = $false
        IsPrimary = $reference.IsPrimary
    })
}

$physicalItems = @($manifest | Where-Object { $_.Exists })
$orphanCount = @($physicalItems | Where-Object { -not $_.PhotoReference }).Count
$missingCount = @($manifest | Where-Object { -not $_.Exists }).Count
$duplicateStorageKeyCount = @($referenceStorageKeys.GetEnumerator() | Where-Object { $_.Value.Count -gt 1 } | ForEach-Object { $_.Value.Count - 1 } | Measure-Object -Sum).Sum
if ($null -eq $duplicateStorageKeyCount) { $duplicateStorageKeyCount = 0 }
$conflictingContentCount = @($physicalItems | Where-Object { $_.PhotoReference } | Group-Object StorageKey | Where-Object { (@($_.Group | Select-Object -ExpandProperty Sha256 -Unique)).Count -gt 1 }).Count
$publishedReferenceCount = @($referenceRecords | Where-Object Published).Count
$unpublishedReferenceCount = $referenceRecords.Count - $publishedReferenceCount
$manifestDocument = [pscustomobject]@{
    GeneratedAtUtc = [DateTime]::UtcNow.ToString('O')
    CatalogPath = $catalogPath
    UploadRoots = $uploadRoots
    CatalogReferenceCount = $referenceRecords.Count
    UniqueStorageKeyCount = @($referenceStorageKeys.Keys).Count
    DuplicateStorageKeyCount = [int]$duplicateStorageKeyCount
    PublishedReferenceCount = $publishedReferenceCount
    UnpublishedReferenceCount = $unpublishedReferenceCount
    PhysicalFileCount = $physicalItems.Count
    MatchedReferenceCount = @($referenceRecords | Where-Object Matched).Count
    MissingReferenceCount = $missingCount
    PhysicalOrphanCount = $orphanCount
    ConflictingContentCount = $conflictingContentCount
    Items = $manifest
}

$parent = Split-Path -Parent $OutputPath
if ($parent) { New-Item -ItemType Directory -Path $parent -Force | Out-Null }
$manifestDocument | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $OutputPath -Encoding utf8
Write-Output "Manifesto gerado em $OutputPath"
Write-Output "Arquivos físicos: $($manifestDocument.PhysicalFileCount); referências: $($referenceRecords.Count); ausentes: $missingCount; órfãos locais: $orphanCount"

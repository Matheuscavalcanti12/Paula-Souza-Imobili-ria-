[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$scriptPath = Join-Path $PSScriptRoot 'build-photo-manifest.ps1'
$root = Join-Path ([IO.Path]::GetTempPath()) ('photo-manifest-test-' + [Guid]::NewGuid().ToString('N'))
$upload = Join-Path $root 'wwwroot\uploads\folder'
$out = Join-Path $root 'manifest.json'
$refs = Join-Path $root 'references.json'
New-Item -ItemType Directory -Path $upload -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $root 'runtime-data\uploads\folder') -Force | Out-Null
Set-Content -LiteralPath (Join-Path $upload 'one.jpg') -Value 'one' -Encoding ASCII
Set-Content -LiteralPath (Join-Path $root 'runtime-data\uploads\folder\one.jpg') -Value 'different-content' -Encoding ASCII
Set-Content -LiteralPath (Join-Path $upload 'orphan.jpg') -Value 'orphan' -Encoding ASCII
@(
    [pscustomobject]@{PropertyId='p1';PropertyCode='P1';PhotoId='f1';StorageKey='/uploads/folder/one.jpg';SortOrder=0;Published=$true;IsPrimary=$true},
    [pscustomobject]@{PropertyId='p2';PropertyCode='P2';PhotoId='f2';StorageKey='/uploads/folder/missing.jpg';SortOrder=1;Published=$false;IsPrimary=$false},
    [pscustomobject]@{PropertyId='p3';PropertyCode='P3';PhotoId='f3';StorageKey='/uploads/folder/one.jpg';SortOrder=2;Published=$true;IsPrimary=$false}
) | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $refs -Encoding UTF8
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $scriptPath -Root $root -PhotoReferencesPath $refs -OutputPath $out | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Manifest command failed.' }
$d = Get-Content -LiteralPath $out -Raw | ConvertFrom-Json
if ($d.CatalogReferenceCount -ne 3) { throw "Expected 3 references, got $($d.CatalogReferenceCount)." }
if ($d.PhysicalFileCount -ne 3) { throw "Expected 3 physical files, got $($d.PhysicalFileCount)." }
if ($d.MissingReferenceCount -ne 1) { throw "Expected 1 missing reference, got $($d.MissingReferenceCount)." }
if ($d.PhysicalOrphanCount -ne 1) { throw "Expected 1 physical orphan, got $($d.PhysicalOrphanCount)." }
if ($d.DuplicateStorageKeyCount -ne 1) { throw "Expected 1 duplicate key, got $($d.DuplicateStorageKeyCount)." }
if ($d.ConflictingContentCount -ne 1) { throw "Expected 1 content conflict, got $($d.ConflictingContentCount)." }
if ($d.PublishedReferenceCount -ne 2 -or $d.UnpublishedReferenceCount -ne 1) { throw 'Published/unpublished counts are incorrect.' }

foreach ($bad in @('', '{invalid', '[{"PropertyId":"p"}]')) {
    $badPath = Join-Path $root ('bad-' + [Guid]::NewGuid().ToString('N') + '.json')
    Set-Content -LiteralPath $badPath -Value $bad -Encoding UTF8
    try { & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $scriptPath -Root $root -PhotoReferencesPath $badPath -OutputPath (Join-Path $root 'bad-output.json') 2>&1 | Out-Null } catch { }
    if ($LASTEXITCODE -eq 0) { throw 'Invalid reference input was accepted.' }
}
$traversal = Join-Path $root 'traversal.json'
@([pscustomobject]@{PropertyId='p';PhotoId='f';StorageKey='../one.jpg';SortOrder=0}) | ConvertTo-Json | Set-Content -LiteralPath $traversal -Encoding UTF8
try { & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $scriptPath -Root $root -PhotoReferencesPath $traversal -OutputPath (Join-Path $root 'traversal-output.json') 2>&1 | Out-Null } catch { }
if ($LASTEXITCODE -eq 0) { throw 'Path traversal input was accepted.' }
Write-Output 'Photo manifest synthetic tests: 7 passed.'

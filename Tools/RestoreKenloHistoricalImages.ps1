$ErrorActionPreference = 'Stop'

$projectRoot = Split-Path -Parent $PSScriptRoot
$uploadsRoot = Join-Path $projectRoot 'wwwroot\uploads\migracao-kenlo'
$rawRecords = $env:PAULA_SOUZA_KENLO_RECORDS
if ([string]::IsNullOrWhiteSpace($rawRecords)) { throw "Configure PAULA_SOUZA_KENLO_RECORDS." }
$psql = if ($env:PAULA_SOUZA_PG_BIN) { Join-Path $env:PAULA_SOUZA_PG_BIN "psql.exe" } else { (Get-Command psql.exe -ErrorAction Stop).Source }
if ([string]::IsNullOrWhiteSpace($env:PGPASSWORD) -and [string]::IsNullOrWhiteSpace($env:PGPASSFILE)) { throw "Configure PGPASSFILE ou PGPASSWORD externamente." }

if (-not (Test-Path -LiteralPath $rawRecords)) { throw "Backup histórico não encontrado: $rawRecords" }
New-Item -ItemType Directory -Force -Path $uploadsRoot | Out-Null

$dbCodes = @(& $psql -h 127.0.0.1 -p 5432 -U paula_app -d paula_souza -Atc "SELECT code FROM properties;") | Where-Object { $_ }
$dbCodeSet = @{}; foreach ($code in $dbCodes) { $dbCodeSet[$code] = $true }
$jsonText = Get-Content -Raw -LiteralPath $rawRecords
$records = @(ConvertFrom-Json -InputObject $jsonText | ForEach-Object { $_ })
$map = [System.Collections.Generic.List[object]]::new()
$complete = 0
$failed = 0
$downloaded = 0
$skipped = 0
$processed = 0

foreach ($record in $records) {
    $code = [string]$record.property_full_reference
    if ([string]::IsNullOrWhiteSpace($code) -or -not $dbCodeSet.ContainsKey($code)) { continue }
    $processed++
    $photos = @($record.photos | Where-Object { $_.picture_full } | Select-Object -ExpandProperty picture_full -Unique)
    if ($photos.Count -eq 0) { continue }
    $local = [System.Collections.Generic.List[object]]::new()
    $recordComplete = $true
    $order = 0
    foreach ($url in $photos) {
        $digest = [Security.Cryptography.SHA256]::Create().ComputeHash([Text.Encoding]::UTF8.GetBytes([string]$url))
        $fileName = ((-join ($digest | ForEach-Object { $_.ToString('x2') })) + '.jpg')
        $target = Join-Path $uploadsRoot $fileName
        if (-not (Test-Path -LiteralPath $target)) {
            try {
                Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $target -TimeoutSec 45 -Headers @{ 'User-Agent' = 'Mozilla/5.0 PaulaSouzaHistoricalRestore/1.0' }
                if ((Get-Item -LiteralPath $target).Length -le 0) { Remove-Item -LiteralPath $target -Force; throw 'arquivo vazio' }
                $downloaded++
            } catch {
                if (Test-Path -LiteralPath $target) { Remove-Item -LiteralPath $target -Force -ErrorAction SilentlyContinue }
                $recordComplete = $false
            }
        } else { $skipped++ }
        if (Test-Path -LiteralPath $target) { $local.Add([pscustomobject]@{ Code=$code; StorageKey="/uploads/migracao-kenlo/$fileName"; SortOrder=$order }) } else { $recordComplete = $false }
        $order++
    }
    if ($recordComplete -and $local.Count -eq $photos.Count) { foreach ($row in $local) { $map.Add($row) }; $complete++ } else { $failed++ }
    if (($processed % 25) -eq 0) { Write-Output "records=$processed/$($records.Count) complete=$complete failed=$failed downloaded=$downloaded skipped=$skipped" }
}

$mapPath = Join-Path $env:TEMP 'paula-kenlo-historical-photo-map.tsv'
$sqlPath = Join-Path $env:TEMP 'paula-kenlo-historical-restore.sql'
$lines = $map | ForEach-Object { "$($_.Code)`t$($_.StorageKey)`t$($_.SortOrder)" }
[IO.File]::WriteAllLines($mapPath, [string[]]$lines, (New-Object Text.UTF8Encoding($false)))
$mapForSql = $mapPath.Replace('\','/')
$sql = @"
BEGIN;
CREATE TEMP TABLE restore_photos(code text NOT NULL, storage_key text NOT NULL, sort_order int NOT NULL);
\copy restore_photos(code, storage_key, sort_order) FROM '$mapForSql' WITH (FORMAT text, DELIMITER E'\t');
DELETE FROM property_photos pp USING properties p WHERE pp.property_id=p.id AND p.code IN (SELECT DISTINCT code FROM restore_photos);
INSERT INTO property_photos(id, property_id, storage_key, sort_order, created_at_utc)
SELECT gen_random_uuid(), p.id, r.storage_key, r.sort_order, CURRENT_TIMESTAMP
FROM restore_photos r JOIN properties p ON p.code=r.code;
WITH grouped AS (
  SELECT code, jsonb_agg(to_jsonb(storage_key) ORDER BY sort_order) AS photos
  FROM restore_photos GROUP BY code
)
UPDATE properties p SET metadata_json=jsonb_set(COALESCE(p.metadata_json,'{}'::jsonb), '{photos}', g.photos), updated_at_utc=CURRENT_TIMESTAMP
FROM grouped g WHERE g.code=p.code;
COMMIT;
"@
[IO.File]::WriteAllText($sqlPath, $sql, (New-Object Text.UTF8Encoding($false)))
& $psql -h 127.0.0.1 -p 5432 -U paula_app -d paula_souza -v ON_ERROR_STOP=1 -f $sqlPath
$present = (Get-ChildItem -LiteralPath $uploadsRoot -File | Measure-Object).Count
Write-Output "DONE records=$processed complete=$complete failed=$failed downloaded=$downloaded skipped=$skipped present=$present mapped=$($map.Count)"

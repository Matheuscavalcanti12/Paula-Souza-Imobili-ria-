$ErrorActionPreference = 'Stop'

$projectRoot = Split-Path -Parent $PSScriptRoot
$uploadsRoot = Join-Path $projectRoot 'wwwroot\uploads\migracao-kenlo'
$psql = if ($env:PAULA_SOUZA_PG_BIN) { Join-Path $env:PAULA_SOUZA_PG_BIN "psql.exe" } else { (Get-Command psql.exe -ErrorAction Stop).Source }
if ([string]::IsNullOrWhiteSpace($env:PGPASSWORD) -and [string]::IsNullOrWhiteSpace($env:PGPASSFILE)) { throw "Configure PGPASSFILE ou PGPASSWORD externamente." }

New-Item -ItemType Directory -Force -Path $uploadsRoot | Out-Null

$expected = @{}
(& $psql -h 127.0.0.1 -p 5432 -U paula_app -d paula_souza -Atc "SELECT regexp_replace(storage_key,'.*/','') FROM property_photos;") |
    ForEach-Object { if ($_ -and -not $expected.ContainsKey($_)) { $expected[$_] = $true } }

$rows = @(& $psql -h 127.0.0.1 -p 5432 -U paula_app -d paula_souza -Atc "SELECT code || '|' || source_url FROM properties WHERE source_url IS NOT NULL ORDER BY code;") |
    Where-Object { $_ -match '\|' }

$downloaded = 0
$skipped = 0
$missing = 0
$pages = 0
$failedPages = 0
$seenUrls = @{}

foreach ($row in $rows) {
    $parts = $row -split '\|', 2
    $code = $parts[0]
    $pageUrl = $parts[1]
    $pages++
    try {
        $page = Invoke-WebRequest -UseBasicParsing -Uri $pageUrl -TimeoutSec 30 -Headers @{ 'User-Agent' = 'Mozilla/5.0 PaulaSouzaImageRestore/1.0' }
        $start = $page.Content.IndexOf('gallery-digital photos')
        $end = if ($start -ge 0) { $page.Content.IndexOf('</section>', $start) } else { -1 }
        $gallery = if ($start -ge 0 -and $end -gt $start) { $page.Content.Substring($start, $end - $start) } else { $page.Content }
        $urls = [regex]::Matches($gallery, 'https://img\.kenlo\.io/[^"''\s<>]+\.(?:jpg|jpeg|png|webp)(?:\?[^"''\s<>]*)?', 'IgnoreCase') |
            ForEach-Object Value | Select-Object -Unique

        foreach ($url in $urls) {
            if ($seenUrls.ContainsKey($url)) { continue }
            $seenUrls[$url] = $true
            $bytes = [Text.Encoding]::UTF8.GetBytes($url)
            $digest = [Security.Cryptography.SHA256]::Create().ComputeHash($bytes)
            $fileName = ((-join ($digest | ForEach-Object { $_.ToString('x2') })) + '.jpg')
            if (-not $expected.ContainsKey($fileName)) { $missing++; continue }
            $target = Join-Path $uploadsRoot $fileName
            if (Test-Path -LiteralPath $target) { $skipped++; continue }
            try {
                Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $target -TimeoutSec 45 -Headers @{ 'User-Agent' = 'Mozilla/5.0 PaulaSouzaImageRestore/1.0' }
                if ((Get-Item -LiteralPath $target).Length -gt 0) { $downloaded++ } else { Remove-Item -LiteralPath $target -Force }
            } catch {
                if (Test-Path -LiteralPath $target) { Remove-Item -LiteralPath $target -Force -ErrorAction SilentlyContinue }
            }
        }
    } catch {
        $failedPages++
    }
    if (($pages % 25) -eq 0) { Write-Output "pages=$pages/$($rows.Count) downloaded=$downloaded skipped=$skipped missing=$missing failedPages=$failedPages" }
}

$present = (Get-ChildItem -LiteralPath $uploadsRoot -File -ErrorAction SilentlyContinue | Measure-Object).Count
Write-Output "DONE pages=$pages downloaded=$downloaded skipped=$skipped missing=$missing failedPages=$failedPages present=$present expected=$($expected.Count)"

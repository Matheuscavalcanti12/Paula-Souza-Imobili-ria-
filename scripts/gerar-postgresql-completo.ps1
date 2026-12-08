param([string]$Root = (Split-Path -Parent $PSScriptRoot))
$schema = Join-Path $Root 'Database\001_postgresql_schema.sql'
$data = Join-Path $Root 'Database\002_postgresql_data.sql'
$output = Join-Path $Root 'Database\PaulaSouza_PostgreSQL.sql'
$content = "-- Paula Souza PostgreSQL: schema + carga completa`r`n-- Execute conectado ao banco paula_souza.`r`n`r`n" + [IO.File]::ReadAllText($schema) + "`r`n`r`n" + [IO.File]::ReadAllText($data)
[IO.File]::WriteAllText($output, $content, [Text.UTF8Encoding]::new($false))
Write-Output "Gerado: $output"

# Guarda páginas públicas da migração para conferência; não altera o catálogo.
param([int]$MaxPages = 100, [string]$Folder = 'kenlo-importacao')
$ErrorActionPreference = 'Stop'
$directory = Join-Path (Join-Path (Get-Location) 'Data') $Folder
New-Item -ItemType Directory -Path $directory -Force | Out-Null
for($page = 1; $page -le $MaxPages; $page++) {
 $path = Join-Path $directory ("pagina-{0:D3}.html" -f $page)
 if (!(Test-Path $path)) {
  $url = "https://www.imobiliariabauru.com.br/imoveis?pagina=$page"
  $success = $false
  for($attempt = 1; $attempt -le 3; $attempt++) {
   try { Invoke-WebRequest -Uri $url -UseBasicParsing -TimeoutSec 45 -OutFile $path; $success = $true; break }
   catch { if($attempt -eq 3){throw}; Start-Sleep -Seconds (2 * $attempt) }
  }
  if(!$success){throw "Falha ao obter a página $page"}
  Start-Sleep -Milliseconds 500
 }
 $html = [System.IO.File]::ReadAllText($path)
 if($html -notmatch '"listings":\{"data":\[') { throw "Página $page não contém a lista esperada." }
 Write-Output "Página $page obtida."
 if($html -notmatch 'class="btn btn-md btn-primary btn-next"') { Write-Output "Última página alcançada."; break }
}

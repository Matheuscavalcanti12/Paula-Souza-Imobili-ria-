param(
    [Parameter(Mandatory=$true)][string]$DatabaseHost,
    [Parameter(Mandatory=$true)][string]$DatabaseName,
    [Parameter(Mandatory=$true)][string]$DatabaseUser,
    [Parameter(Mandatory=$true)][string]$OutputFile
)

$ErrorActionPreference = 'Stop'
if ([System.IO.Path]::GetExtension($OutputFile) -ne '.sql') { throw 'O arquivo de backup deve terminar em .sql.' }
$directory = [System.IO.Path]::GetDirectoryName([System.IO.Path]::GetFullPath($OutputFile))
if (-not (Test-Path -LiteralPath $directory)) { New-Item -ItemType Directory -Path $directory -Force | Out-Null }

Write-Host 'Informe a senha do usuário de backup quando solicitado pelo mysqldump.'
& mysqldump --single-transaction --routines --triggers --events --set-gtid-purged=OFF --host=$DatabaseHost --user=$DatabaseUser --databases $DatabaseName --result-file=$OutputFile
if ($LASTEXITCODE -ne 0) { throw "mysqldump falhou com código $LASTEXITCODE." }
Write-Host "Backup criado em $OutputFile. Criptografe-o e teste a restauração antes de considerá-lo válido."

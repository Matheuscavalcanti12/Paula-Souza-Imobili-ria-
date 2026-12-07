param(
    [Parameter(Mandatory=$true)][string]$BackupFile,
    [Parameter(Mandatory=$true)][string]$DatabaseHost,
    [Parameter(Mandatory=$true)][string]$DatabaseName,
    [Parameter(Mandatory=$true)][string]$DatabaseUser
)

$ErrorActionPreference = 'Stop'
$resolved = (Resolve-Path -LiteralPath $BackupFile -ErrorAction Stop).Path
if ([System.IO.Path]::GetExtension($resolved) -ne '.sql') { throw 'Aceite somente arquivos .sql.' }
Write-Host 'Este procedimento deve ser executado somente em uma instância isolada de validação.'
& mysql --host=$DatabaseHost --user=$DatabaseUser $DatabaseName < $resolved
if ($LASTEXITCODE -ne 0) { throw "A restauração falhou com código $LASTEXITCODE." }
Write-Host 'Restauração concluída. Valide manualmente contagens, usuários, imóveis, fotos e índices.'

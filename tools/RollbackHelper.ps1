param(
    [string]$AppPath = $PSScriptRoot
)

$ErrorActionPreference = 'Stop'
$scheduleBook = 'Banco Horario.xlsx'

function Exit-Helper([string]$Message, [string]$Color, [int]$Code) {
    Write-Host "`n$Message" -ForegroundColor $Color
    Read-Host "`nPressione Enter para sair" | Out-Null
    exit $Code
}

$executable = Join-Path $AppPath 'ValidadorJornada.exe'
if (-not (Test-Path -LiteralPath $executable -PathType Leaf)) {
    Exit-Helper "Validador de Jornada nao encontrado em: $AppPath" Red 1
}

$app = Get-Item -LiteralPath $AppPath
$running = Get-Process -Name 'ValidadorJornada' -ErrorAction SilentlyContinue
if ($running) {
    Exit-Helper 'Feche o Validador de Jornada e tente novamente.' Yellow 1
}

# Somente os backups que o patch criou para esta instalacao.
$backups = @(Get-ChildItem -LiteralPath $app.Parent.FullName -Directory |
    Where-Object { $_.Name -match ('^' + [regex]::Escape($app.Name) + '\.backup(-\d+)?$') -and
        (Test-Path -LiteralPath (Join-Path $_.FullName 'ValidadorJornada.exe') -PathType Leaf) } |
    Sort-Object LastWriteTime -Descending)
if ($backups.Count -eq 0) {
    Exit-Helper "Nenhum backup encontrado em: $($app.Parent.FullName)" Yellow 1
}

Write-Host '=== ROLLBACK HELPER ===' -ForegroundColor Cyan
Write-Host "`nBackups disponiveis:"
for ($i = 0; $i -lt $backups.Count; $i++) {
    Write-Host "  [$i] $($backups[$i].Name) - $($backups[$i].LastWriteTime)" -ForegroundColor Yellow
}

$index = 0
$choice = Read-Host "`nEscolha o numero do backup"
if (-not [int]::TryParse($choice, [ref]$index) -or $index -lt 0 -or $index -ge $backups.Count) {
    Exit-Helper 'Opcao invalida.' Red 1
}

$backup = $backups[$index]
$safety = '{0}.antes-rollback-{1}' -f $app.FullName, (Get-Date -Format 'yyyyMMdd-HHmmss')
try {
    Write-Host "`nPreservando a instalacao atual em: $safety"
    Copy-Item -LiteralPath $app.FullName -Destination $safety -Recurse

    Write-Host "Restaurando de: $($backup.Name)..." -ForegroundColor Cyan
    Get-ChildItem -LiteralPath $backup.FullName -Force |
        Where-Object { $_.Name -ne $scheduleBook } |
        Copy-Item -Destination $app.FullName -Recurse -Force
}
catch {
    Exit-Helper "ERRO: $($_.Exception.Message)`nCopia da instalacao anterior: $safety" Red 1
}

Exit-Helper 'Concluido. Aplicacao restaurada.' Green 0

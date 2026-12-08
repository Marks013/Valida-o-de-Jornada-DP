param(
    [Parameter(Mandatory = $true)]
    [string]$BaseVersion,
    [Parameter(Mandatory = $true)]
    [string]$NewVersion,
    [Parameter(Mandatory = $true)]
    [string]$BasePath,
    [Parameter(Mandatory = $true)]
    [string]$NewPathX64,
    [Parameter(Mandatory = $true)]
    [string]$NewPathX86,
    [Parameter(Mandatory = $true)]
    [string]$OutputPath
)

$ErrorActionPreference = 'Stop'

function Get-PublishedFramework([string]$PublishPath) {
    $configPath = Join-Path $PublishPath 'ValidadorJornada.runtimeconfig.json'
    if (-not (Test-Path -LiteralPath $configPath -PathType Leaf)) {
        throw "Publicacao sem ValidadorJornada.runtimeconfig.json: $PublishPath"
    }
    $config = Get-Content -LiteralPath $configPath -Raw | ConvertFrom-Json
    $framework = $config.runtimeOptions.tfm
    if ($framework -notmatch '^net[0-9]+\.[0-9]+$') {
        throw "Framework invalido na publicacao: $PublishPath"
    }
    return $framework
}

function Copy-PublishedChanges([string]$NewPath, [string]$BaseArch, [string]$Destination) {
    $newFiles = [System.Collections.Generic.List[string]]::new()
    $modifiedFiles = [System.Collections.Generic.List[string]]::new()
    $checksums = [System.Collections.Generic.List[string]]::new()
    foreach ($file in Get-ChildItem -LiteralPath $NewPath -Recurse -File) {
        $relativePath = $file.FullName.Substring($NewPath.Length + 1)
        if ($relativePath -eq 'checksums.sha256') {
            continue
        }
        $baseFile = Get-Item -LiteralPath (Join-Path $BaseArch $relativePath) -ErrorAction SilentlyContinue
        $hash = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash
        if ($baseFile -and $file.Length -eq $baseFile.Length -and
            $hash -eq (Get-FileHash -LiteralPath $baseFile.FullName -Algorithm SHA256).Hash) {
            continue
        }

        $target = Join-Path $Destination $relativePath
        [IO.Directory]::CreateDirectory((Split-Path -Parent $target)) | Out-Null
        Copy-Item -LiteralPath $file.FullName -Destination $target
        $checksums.Add("$hash  $relativePath")
        if ($baseFile) {
            $modifiedFiles.Add($relativePath)
        } else {
            $newFiles.Add($relativePath)
        }
    }

    if ($checksums.Count -gt 0) {
        $checksums | Set-Content -LiteralPath (Join-Path $Destination 'checksums.sha256') -Encoding UTF8
    }
    return @{
        totalFiles = $checksums.Count
        newFiles = $newFiles.ToArray()
        modifiedFiles = $modifiedFiles.ToArray()
    }
}

$baseRoot = (Resolve-Path -LiteralPath $BasePath).ProviderPath.TrimEnd('\')
$baseX64 = (Resolve-Path -LiteralPath (Join-Path $baseRoot 'x64')).ProviderPath.TrimEnd('\')
$baseX86 = (Resolve-Path -LiteralPath (Join-Path $baseRoot 'x86')).ProviderPath.TrimEnd('\')
$newX64 = (Resolve-Path -LiteralPath $NewPathX64).ProviderPath.TrimEnd('\')
$newX86 = (Resolve-Path -LiteralPath $NewPathX86).ProviderPath.TrimEnd('\')
$output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputPath).TrimEnd('\')
$outputPrefix = "$output\"
foreach ($source in @($baseRoot, $newX64, $newX86)) {
    $sourcePrefix = "$source\"
    if ($sourcePrefix.StartsWith($outputPrefix, [StringComparison]::OrdinalIgnoreCase) -or
        $outputPrefix.StartsWith($sourcePrefix, [StringComparison]::OrdinalIgnoreCase)) {
        throw 'A pasta do patch deve ser separada das publicacoes comparadas.'
    }
}

$framework = Get-PublishedFramework $newX64
if ((Get-PublishedFramework $newX86) -ne $framework -or
    (Get-PublishedFramework $baseX64) -ne $framework -or
    (Get-PublishedFramework $baseX86) -ne $framework) {
    throw 'O framework .NET mudou. Use o instalador completo para atualizar esta versao.'
}

if (Test-Path -LiteralPath $output) {
    $oldManifestPath = Join-Path $output 'manifest.json'
    if (-not (Test-Path -LiteralPath $oldManifestPath -PathType Leaf)) {
        throw "A pasta de saida ja existe e nao contem manifesto de patch: $output"
    }
    $oldManifest = Get-Content -LiteralPath $oldManifestPath -Raw | ConvertFrom-Json
    if ($oldManifest.version -ne $NewVersion -or $oldManifest.patchType -notin @('application-only', 'same-framework')) {
        throw "A pasta de saida pertence a outro pacote: $output"
    }
    Remove-Item -LiteralPath $output -Recurse -Force
}

Write-Host "Criando patch $BaseVersion -> $NewVersion ($framework)..."
$x64 = Copy-PublishedChanges $newX64 $baseX64 (Join-Path $output 'x64')
$x86 = Copy-PublishedChanges $newX86 $baseX86 (Join-Path $output 'x86')
$total = $x64.totalFiles + $x86.totalFiles
if ($total -eq 0) {
    Write-Host 'Nenhum arquivo modificado.'
    exit 0
}

$manifest = [ordered]@{
    version = $NewVersion
    baseVersion = $BaseVersion
    targetFramework = $framework
    buildDate = Get-Date -Format 'yyyy-MM-dd HH:mm:ss'
    patchType = 'same-framework'
    x64 = $x64
    x86 = $x86
    totalFiles = $total
}
$manifest | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $output 'manifest.json') -Encoding UTF8
Write-Host "Patch criado em $output. x64: $($x64.totalFiles) arquivo(s), x86: $($x86.totalFiles) arquivo(s)."

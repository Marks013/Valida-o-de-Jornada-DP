[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$InputFile,
    [Parameter(Mandatory)]
    [string]$OutputFile,
    [string]$ObfuscarPath
)

$ErrorActionPreference = 'Stop'
$assembly = Get-Item -LiteralPath $InputFile
$destination = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputFile)
if (-not $ObfuscarPath) {
    $ObfuscarPath = Join-Path $PSScriptRoot '.tools\obfuscar\obfuscar.console.exe'
}
if (-not (Test-Path -LiteralPath $ObfuscarPath -PathType Leaf)) {
    throw "Obfuscar local nao encontrado em: $ObfuscarPath"
}

$tempRoot = Get-Item -LiteralPath ([IO.Path]::GetTempPath())
$workName = 'ValidadorJornada-Obfuscar-' + [guid]::NewGuid().ToString('N')
$work = [IO.Directory]::CreateDirectory((Join-Path $tempRoot.FullName $workName))
try {
    $configFile = Join-Path $work.FullName 'obfuscar.xml'
    $assemblyDirectory = [Security.SecurityElement]::Escape($assembly.DirectoryName)
    $assemblyPath = [Security.SecurityElement]::Escape($assembly.FullName)
    $outputDirectory = [Security.SecurityElement]::Escape($work.FullName)

    @"
<Obfuscator>
  <Var name="InPath" value="$assemblyDirectory" />
  <Var name="OutPath" value="$outputDirectory" />
  <Var name="AnalyzeXaml" value="true" />
  <Var name="SkipGenerated" value="true" />
  <Var name="KeepPublicApi" value="true" />
  <Var name="HidePrivateApi" value="true" />
  <Var name="RenameProperties" value="false" />
  <Var name="RenameFields" value="false" />
  <Var name="RenameEvents" value="false" />
  <Var name="HideStrings" value="true" />
  <AssemblySearchPath path="$assemblyDirectory" />
  <Module file="$assemblyPath">
    <SkipType name="ValidadorJornada.App" skipMethods="true" />
    <SkipType rx="^ValidadorJornada\.(Views|ViewModels|Converters)\." skipMethods="true" />
    <SkipType name="XamlGeneratedNamespace.GeneratedInternalTypeHelper" skipMethods="true" />
  </Module>
</Obfuscator>
"@ | Set-Content -LiteralPath $configFile -Encoding UTF8

    Write-Host "Ofuscando: $($assembly.FullName)"
    & $ObfuscarPath $configFile
    if ($LASTEXITCODE -ne 0) {
        throw "Obfuscar encerrou com codigo $LASTEXITCODE."
    }

    $protectedFile = Join-Path $work.FullName $assembly.Name
    if (-not (Test-Path -LiteralPath $protectedFile -PathType Leaf)) {
        throw 'Obfuscar nao gerou a DLL protegida.'
    }
    Copy-Item -LiteralPath $protectedFile -Destination $destination -Force
    Write-Host "DLL protegida: $destination"
}
finally {
    $currentWork = Get-Item -LiteralPath $work.FullName -ErrorAction SilentlyContinue
    if ($currentWork -and $currentWork.Parent.FullName -eq $tempRoot.FullName -and
        $currentWork.Name -eq $workName -and -not ($currentWork.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        Remove-Item -LiteralPath $currentWork.FullName -Recurse -Force
    }
}

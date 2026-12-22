[CmdletBinding()]
param(
    [ValidateSet('Full', 'Patch', 'Test')]
    [string]$Mode = 'Full',
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string]$BaseVersion,
    [ValidateSet('x64', 'x86')]
    [string]$TestArchitecture,
    [switch]$SkipInstaller,
    [switch]$SemSenha,
    [switch]$RequireInstaller,
    [switch]$Interactive,
    [string]$InstallerCompiler,
    [switch]$Sign,
    [switch]$Obfuscate = $true
)

$ErrorActionPreference = 'Stop'

function Invoke-CheckedCommand {
    param([string]$Executable, [string[]]$CommandArguments)

    if ($transcribing) {
        $ErrorActionPreference = 'Continue'
        $consoleEncoding = [Console]::OutputEncoding
        try {
            [Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
            & $Executable @CommandArguments 2>&1 | ForEach-Object { Write-Host $_.ToString() }
        }
        finally {
            [Console]::OutputEncoding = $consoleEncoding
        }
    }
    else {
        & $Executable @CommandArguments
    }
    if ($LASTEXITCODE -ne 0) {
        throw "$(Split-Path -Leaf $Executable) encerrou com codigo $LASTEXITCODE."
    }
}

function Get-InstallerCompiler {
    if ($InstallerCompiler) {
        return (Get-Item -LiteralPath $InstallerCompiler).FullName
    }

    $compilerCommand = Get-Command ISCC.exe -CommandType Application -ErrorAction SilentlyContinue |
        Select-Object -First 1
    if ($compilerCommand) {
        return $compilerCommand.Source
    }

    $programFilesX86 = [Environment]::GetEnvironmentVariable('ProgramFiles(x86)')
    $installRoots = @($env:ProgramFiles, $programFilesX86)
    if ($env:LOCALAPPDATA) {
        $installRoots += Join-Path $env:LOCALAPPDATA 'Programs'
    }

    foreach ($innoMajor in 7, 6) {
        foreach ($installRoot in ($installRoots | Where-Object { $_ } | Select-Object -Unique)) {
            $candidate = Join-Path $installRoot "Inno Setup $innoMajor\ISCC.exe"
            if (Test-Path -LiteralPath $candidate -PathType Leaf) {
                return $candidate
            }
        }
    }
}

function Test-DesktopRuntime {
    param([string]$Directory, [int]$Major)

    $configPath = Join-Path $Directory 'ValidadorJornada.runtimeconfig.json'
    if (-not (Test-Path -LiteralPath $configPath -PathType Leaf)) {
        return $false
    }

    $config = Get-Content -LiteralPath $configPath -Raw | ConvertFrom-Json
    $frameworks = @($config.runtimeOptions.includedFrameworks)
    foreach ($framework in @('Microsoft.NETCore.App', 'Microsoft.WindowsDesktop.App')) {
        $entry = $frameworks | Where-Object { $_.name -eq $framework } | Select-Object -First 1
        if (-not $entry -or ([version]$entry.version).Major -ne $Major) {
            return $false
        }
    }

    return $true
}

function Assert-PeMachine {
    param([string]$Path, [int]$ExpectedMachine)

    $stream = [IO.File]::OpenRead($Path)
    try {
        $reader = New-Object IO.BinaryReader($stream)
        if ($stream.Length -lt 64 -or $reader.ReadUInt16() -ne 0x5A4D) {
            throw "Assinatura MZ invalida em '$Path'."
        }

        $stream.Position = 60
        $headerOffset = $reader.ReadInt32()
        if ($headerOffset -lt 64 -or $headerOffset -gt ($stream.Length - 6)) {
            throw "Cabecalho PE invalido em '$Path'."
        }

        $stream.Position = $headerOffset
        if ($reader.ReadUInt32() -ne 0x00004550 -or $reader.ReadUInt16() -ne $ExpectedMachine) {
            throw "Arquitetura PE incorreta em '$Path' (esperado 0x$('{0:X4}' -f $ExpectedMachine))."
        }
    }
    finally {
        $stream.Dispose()
    }
}

function Promote-ReleaseDirectory {
    param([string]$Source, [string]$Destination)

    $sourceDirectory = Get-Item -LiteralPath $Source
    $stagePrefix = $stage.FullName + [IO.Path]::DirectorySeparatorChar
    $destinationParent = [IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($Destination))
    if (-not $sourceDirectory.FullName.StartsWith($stagePrefix, [StringComparison]::OrdinalIgnoreCase) -or
        $destinationParent -ne $releaseRoot -or
        ($sourceDirectory.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw 'Diretorio de publicacao fora do local esperado.'
    }

    $previous = $null
    if (Test-Path -LiteralPath $Destination) {
        $currentDirectory = Get-Item -LiteralPath $Destination
        if (-not $currentDirectory.PSIsContainer -or
            ($currentDirectory.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "O destino '$Destination' precisa ser um diretorio local."
        }

        $previous = "$Destination.previous-$buildId"
        [IO.Directory]::Move($Destination, $previous)
    }

    try {
        [IO.Directory]::Move($Source, $Destination)
    }
    catch {
        if ($previous -and -not (Test-Path -LiteralPath $Destination)) {
            [IO.Directory]::Move($previous, $Destination)
        }
        throw
    }

    if ($previous) {
        Write-Host "Build anterior preservado em '$previous'."
    }
}

$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$stage = $null
$transcribing = $false
$installerPassword = $null
Push-Location -LiteralPath $root
try {
    if ($Interactive -or $Mode -eq 'Full') {
        $logDirectory = [IO.Directory]::CreateDirectory((Join-Path $root 'releases\Logs'))
        $logName = 'build-{0}.log' -f (Get-Date -Format 'yyyyMMdd-HHmmss-fff')
        $logPath = Join-Path $logDirectory.FullName $logName
        Start-Transcript -LiteralPath $logPath | Out-Null
        $transcribing = $true
        Write-Host "Log: $logPath"
    }

    $projectPath = Join-Path $root 'src\ValidadorJornada\ValidadorJornada.csproj'
    [xml]$project = Get-Content -LiteralPath $projectPath -Raw
    $targetFramework = ($project.SelectSingleNode('/Project/PropertyGroup/TargetFramework')).InnerText
    if ($targetFramework -notmatch '^net(\d+)\.\d+-windows') {
        throw "TargetFramework Windows invalido: '$targetFramework'."
    }

    $targetMajor = [int]$Matches[1]
    $dotnet = (Get-Command dotnet -CommandType Application | Select-Object -First 1).Source
    $sdkVersion = & $dotnet --version
    if ($LASTEXITCODE -ne 0 -or $sdkVersion -notmatch "^$targetMajor\.") {
        throw "O SDK .NET $targetMajor exigido pelo global.json nao esta disponivel."
    }

    if ($Mode -eq 'Test') {
        $testPath = Join-Path $root 'tests\ValidadorJornada.Tests\ValidadorJornada.Tests.csproj'
        $arguments = @('test', $testPath, '-c', 'Release', '--nologo', '--logger', 'console;verbosity=normal')
        if ($TestArchitecture) {
            $arguments += @('--arch', $TestArchitecture)
        }
        Invoke-CheckedCommand $dotnet $arguments
        return
    }

    if ($RequireInstaller -and $SkipInstaller) {
        throw 'Escolha -RequireInstaller ou -SkipInstaller.'
    }

    if ($SemSenha -and $Mode -ne 'Full') {
        throw '-SemSenha vale somente para o instalador completo.'
    }

    $compiler = $null
    if (-not $SkipInstaller) {
        $compiler = Get-InstallerCompiler
        $hasPassword = $SemSenha -or -not [string]::IsNullOrWhiteSpace($env:VALIDADOR_JORNADA_INSTALL_PASSWORD)
        if ($compiler) {
            Write-Host "Compilador do Inno Setup: $compiler"
            if ($Interactive -and -not $hasPassword) {
                $prompt = if ($RequireInstaller) {
                    'Senha do instalador'
                }
                else {
                    'Senha do instalador (Enter para gerar somente o aplicativo)'
                }
                $installerPassword = Read-Host $prompt -AsSecureString
                $hasPassword = $installerPassword -and $installerPassword.Length -gt 0
            }
        }
        if (-not $compiler -or -not $hasPassword) {
            $notice = if (-not $compiler) {
                'Inno Setup nao encontrado. A etapa de empacotamento esta indisponivel.'
            }
            else {
                'Senha do instalador ausente. O instalador nao sera gerado. Em automacao, defina VALIDADOR_JORNADA_INSTALL_PASSWORD.'
            }
            if ($RequireInstaller) {
                throw $notice
            }
            Write-Warning $notice
            $compiler = $null
        }

    }

    $version = ($project.SelectSingleNode('/Project/PropertyGroup/Version')).InnerText
    if ($version -notmatch '^\d+\.\d+\.\d+$') {
        throw "Versao do projeto invalida: '$version'."
    }

    $releaseRoot = Join-Path $root 'releases'
    $releaseDirectory = [IO.Directory]::CreateDirectory($releaseRoot)
    if ($releaseDirectory.Attributes -band [IO.FileAttributes]::ReparsePoint) {
        throw "O destino '$releaseRoot' precisa ser um diretorio local."
    }
    $machines = [ordered]@{ x64 = 0x8664; x86 = 0x014C }

    if ($Mode -eq 'Patch') {
        if (-not $BaseVersion) {
            $candidates = Get-ChildItem -LiteralPath $releaseDirectory.FullName -Directory |
                Where-Object { $_.Name -match '^\d+\.\d+\.\d+$' -and [version]$_.Name -lt [version]$version } |
                Sort-Object { [version]$_.Name } -Descending

            foreach ($candidate in $candidates) {
                if ((Test-DesktopRuntime (Join-Path $candidate.FullName 'x64') $targetMajor) -and
                    (Test-DesktopRuntime (Join-Path $candidate.FullName 'x86') $targetMajor)) {
                    $BaseVersion = $candidate.Name
                    break
                }
            }
        }

        if (-not $BaseVersion -or [version]$BaseVersion -ge [version]$version) {
            throw "Nenhuma versao anterior compativel encontrada. Para migrar para o .NET $targetMajor, use build_full.bat."
        }

        $base = Join-Path $releaseRoot $BaseVersion
        foreach ($architecture in $machines.Keys) {
            if (-not (Test-DesktopRuntime (Join-Path $base $architecture) $targetMajor)) {
                throw "A base $BaseVersion/$architecture nao inclui o .NET Desktop $targetMajor. Use build_full.bat para migrar."
            }
        }
    }

    if ($Obfuscate) {
        $obfuscar = Join-Path $PSScriptRoot '.tools\obfuscar\obfuscar.console.exe'
        if (-not (Test-Path -LiteralPath $obfuscar -PathType Leaf)) {
            throw 'Obfuscar local ausente. Na pasta do projeto, execute: dotnet tool install Obfuscar.GlobalTool --tool-path build/.tools/obfuscar --version 3.0.2'
        }
    }

    $buildId = [guid]::NewGuid().ToString('N')
    $stage = [IO.Directory]::CreateDirectory((Join-Path $releaseRoot ".build-$buildId"))
    $publishDirectory = Join-Path $stage.FullName 'publish'
    $windowsPowerShell = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'

    Write-Host "Restaurando dependencias x64 e x86 para $version..."
    Invoke-CheckedCommand $dotnet @('restore', $projectPath, '--nologo', '-p:SelfContained=true', '-p:TargetLatestRuntimePatch=true')

    foreach ($architecture in $machines.Keys) {
        $output = Join-Path $publishDirectory $architecture
        $runtimeIdentifier = "win-$architecture"
        Write-Host "Publicando $runtimeIdentifier..."
        Invoke-CheckedCommand $dotnet @(
            'publish', $projectPath, '-c', 'Release', '--runtime', $runtimeIdentifier,
            '--self-contained', 'true', '--no-restore', '--output', $output, '--nologo',
            '-p:TargetLatestRuntimePatch=true', '-p:CopyOutputSymbolsToPublishDirectory=false',
            '-p:PublishReferencesSymbols=false', '-p:PublishDocumentationFiles=false'
        )

        # Ferramenta opcional de diagnostico de falhas, sem uso pelo aplicativo.
        $dumpTool = Join-Path $output 'createdump.exe'
        if (Test-Path -LiteralPath $dumpTool -PathType Leaf) {
            Remove-Item -LiteralPath $dumpTool -Force
        }

        if (-not (Test-DesktopRuntime $output $targetMajor)) {
            throw "O build $architecture nao inclui o .NET Desktop $targetMajor."
        }

        $exe = Join-Path $output 'ValidadorJornada.exe'
        Assert-PeMachine $exe $machines[$architecture]
        Assert-PeMachine (Join-Path $output 'QuestPdfSkia.dll') $machines[$architecture]
        foreach ($runtimeFile in @('hostfxr.dll', 'hostpolicy.dll', 'coreclr.dll')) {
            Assert-PeMachine (Join-Path $output $runtimeFile) $machines[$architecture]
        }

        foreach ($file in @('ValidadorJornada.dll', 'PresentationFramework.dll', 'Resources\config.json')) {
            if (-not (Test-Path -LiteralPath (Join-Path $output $file) -PathType Leaf)) {
                throw "Arquivo necessario ausente no build $architecture : $file."
            }
        }

        $allowedFolders = @('Resources', 'pt-BR')
        $unexpectedFolders = @(Get-ChildItem -LiteralPath $output -Directory | Where-Object { $_.Name -notin $allowedFolders })
        if ($unexpectedFolders.Count -gt 0) {
            throw "O build $architecture contem pastas sem uso: $($unexpectedFolders.Name -join ', ')."
        }

        if ($Obfuscate) {
            $assembly = Join-Path $output 'ValidadorJornada.dll'
            $protectedAssembly = Join-Path $output 'ValidadorJornada_protected.dll'
            Invoke-CheckedCommand $windowsPowerShell @(
                '-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-File',
                (Join-Path $PSScriptRoot 'obfuscar_protect.ps1'), '-InputFile', $assembly,
                '-OutputFile', $protectedAssembly, '-ObfuscarPath', $obfuscar
            )
            [IO.File]::Replace($protectedAssembly, $assembly, [NullString]::Value)
        }

        if ($Sign) {
            Invoke-CheckedCommand $windowsPowerShell @(
                '-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-File',
                (Join-Path $PSScriptRoot 'sign.ps1'), '-ExePath', $exe
            )
        }

        if ($Mode -eq 'Full') {
            $checksumFile = Join-Path $output 'checksums.sha256'
            $sha256 = [Security.Cryptography.SHA256]::Create()
            try {
                Get-ChildItem -LiteralPath $output -File -Recurse | Sort-Object FullName | ForEach-Object {
                    $fileStream = [IO.File]::OpenRead($_.FullName)
                    try {
                        $hash = [BitConverter]::ToString($sha256.ComputeHash($fileStream)).Replace('-', '')
                        "$hash  $($_.FullName.Substring($output.Length + 1))"
                    }
                    finally {
                        $fileStream.Dispose()
                    }
                } | Set-Content -LiteralPath $checksumFile -Encoding ASCII
            }
            finally {
                $sha256.Dispose()
            }
        }
    }

    if ($Mode -eq 'Patch') {
        $patchName = "patch_$version"
        $patchStage = Join-Path $stage.FullName $patchName
        Invoke-CheckedCommand $windowsPowerShell @(
            '-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-File',
            (Join-Path $PSScriptRoot 'create_patch.ps1'), '-BaseVersion', $BaseVersion, '-NewVersion', $version,
            '-BasePath', $base, '-NewPathX64', (Join-Path $publishDirectory 'x64'),
            '-NewPathX86', (Join-Path $publishDirectory 'x86'), '-OutputPath', $patchStage
        )
        if (-not (Test-Path -LiteralPath (Join-Path $patchStage 'manifest.json') -PathType Leaf)) {
            Write-Host 'Nenhum arquivo mudou desde a versao base.'
            return
        }

        Promote-ReleaseDirectory $patchStage (Join-Path $releaseRoot $patchName)
        $installerScript = 'installer_patch.iss'
        $installerName = "ValidadorJornada_Patch_$version.exe"
    }
    else {
        $publishedDirectory = Join-Path $releaseRoot $version
        Promote-ReleaseDirectory $publishDirectory $publishedDirectory
        Write-Host "Aplicativo publicado em: $publishedDirectory"
        $installerScript = 'installer_full.iss'
        $installerName = "ValidadorJornada_Setup_$version.exe"
    }

    if ($compiler) {
        Write-Host "Gerando $installerName. A compactacao pode levar alguns minutos."
        $installerStage = [IO.Directory]::CreateDirectory((Join-Path $stage.FullName 'setup'))
        $previousPassword = $env:VALIDADOR_JORNADA_INSTALL_PASSWORD
        try {
            if ($installerPassword) {
                $credential = [pscredential]::new('Inno Setup', $installerPassword)
                $env:VALIDADOR_JORNADA_INSTALL_PASSWORD = $credential.GetNetworkCredential().Password
            }
            $compilerArguments = @('/Qp', "/DMyAppVersion=$version", "/O$($installerStage.FullName)")
            if ($SemSenha) {
                $compilerArguments += '/DSemSenha'
            }
            $compilerArguments += Join-Path $PSScriptRoot $installerScript
            Invoke-CheckedCommand $compiler $compilerArguments
        }
        finally {
            $env:VALIDADOR_JORNADA_INSTALL_PASSWORD = $previousPassword
        }
        $installer = Join-Path $installerStage.FullName $installerName
        if (-not (Test-Path -LiteralPath $installer -PathType Leaf)) {
            throw "Instalador nao encontrado: '$installer'."
        }

        $outputDirectory = [IO.Directory]::CreateDirectory((Join-Path $releaseRoot 'Output'))
        $installerDestination = Join-Path $outputDirectory.FullName $installerName
        Move-Item -LiteralPath $installer -Destination $installerDestination -Force
        Write-Host "Instalador: $installerDestination"
    }
    elseif ($Mode -eq 'Full') {
        Write-Host 'Somente os executaveis foram publicados.'
    }
}
catch {
    if ($transcribing) {
        Write-Host "Erro: $($_.Exception.Message)" -ForegroundColor Red
    }
    else {
        [Console]::Error.WriteLine($_.Exception.Message)
    }
    exit 1
}
finally {
    try {
        if ($stage -and (Test-Path -LiteralPath $stage.FullName -PathType Container)) {
            $actualStage = Get-Item -LiteralPath $stage.FullName
            if ($actualStage.Parent.FullName -eq $releaseDirectory.FullName -and
                $actualStage.Name -eq ".build-$buildId" -and
                -not ($actualStage.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
                Remove-Item -LiteralPath $actualStage.FullName -Recurse -Force
            }
        }
    }
    finally {
        if ($installerPassword) {
            $installerPassword.Dispose()
        }
        if ($transcribing) {
            Stop-Transcript | Out-Null
        }
        Pop-Location
    }
}

@echo off
setlocal
if not "%~1"=="" goto terminal

echo Iniciando a geracao do instalador do Validador de Jornada...
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0build_release.ps1" -Mode Full -Interactive -RequireInstaller
set "buildExitCode=%errorlevel%"

echo.
if "%buildExitCode%"=="0" (
    echo Instalador gerado. Confira a pasta releases\Output.
) else (
    echo Instalador nao gerado. Confira a mensagem acima e o log em releases\Logs.
)
pause
exit /b %buildExitCode%

:terminal
powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "%~dp0build_release.ps1" -Mode Full %*
exit /b %errorlevel%

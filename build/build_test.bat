@echo off
setlocal
powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "%~dp0build_release.ps1" -Mode Test %*
exit /b %errorlevel%

@echo off
call "%~dp0build\build_full.bat" %*
exit /b %errorlevel%

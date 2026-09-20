@echo off
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Build.ps1" %*
set "buildResult=%ERRORLEVEL%"
if not "%buildResult%"=="0" echo BUILD FAILED. See the error above.
pause
exit /b %buildResult%
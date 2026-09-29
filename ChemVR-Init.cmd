@echo off
setlocal
cd /d "%~dp0"
powershell.exe -ExecutionPolicy Bypass -File "%~dp0ChemVR-Init.ps1" %*
if errorlevel 1 pause
endlocal

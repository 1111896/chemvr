@echo off
setlocal
cd /d "%~dp0"
title ChemVR Full Stack

powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\start-all.ps1" %*
if errorlevel 1 (
  echo.
  echo Startup failed. Check the logs directory for details.
)
pause

@echo off
setlocal
if exist "%~dp0app\RS2Monitor.exe" (
  start "" "%~dp0app\RS2Monitor.exe"
  exit /b 0
)
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\Run.ps1"
if errorlevel 1 pause

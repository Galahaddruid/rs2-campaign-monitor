@echo off
setlocal

pwsh.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0Sync-UE4SSMod.ps1" %*

set "rc=%errorlevel%"

if "%~1"=="" pause

exit /b %rc%

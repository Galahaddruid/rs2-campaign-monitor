@echo off
setlocal DisableDelayedExpansion
set "NoDefaultCurrentDirectoryInExePath=1"
set "ERRORLEVEL="
if not exist "%~dp0app\RS2Monitor.exe" goto :source
start "" "%~dp0app\RS2Monitor.exe"
exit /b %errorlevel%

:source
for %%I in (pwsh.exe) do set "monitorShell=%%~$PATH:I"
if not defined monitorShell set "monitorShell=%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"
"%monitorShell%" -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\Run.ps1"
set "launchExitCode=%errorlevel%"
if not "%launchExitCode%"=="0" pause
exit /b %launchExitCode%

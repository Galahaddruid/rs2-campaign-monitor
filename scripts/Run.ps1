$ErrorActionPreference = 'Stop'
$buildScript = Join-Path $PSScriptRoot 'Build.ps1'
. $buildScript -LoadHelpers
Write-PowerShellSupportWarning

if ([Environment]::OSVersion.Platform -ne [PlatformID]::Win32NT) { throw 'The monitor requires Windows.' }
Assert-DirectoryChain $PSScriptRoot
$root = [IO.Directory]::GetParent($PSScriptRoot).FullName
$dist = Join-Path $root 'dist'
$exe = Join-Path $dist 'RS2Monitor.exe'
$artifacts = Join-Path $root 'artifacts'
$marker = Join-Path $artifacts 'build.pending'
[void](Test-PlainPath $artifacts $true)
Assert-NoPendingBuild $marker

$gate = Enter-MonitorGate $root
try {
    Assert-DirectoryChain $root
    [void](Test-PlainPath $artifacts $true)
    Assert-NoPendingBuild $marker
    if (-not (Test-PlainPath $dist $true) -or -not (Test-PlainPath $exe $false)) {
        # A synchronous script call on this thread can re-enter the repository mutex.
        & $buildScript -PowerShellSupportChecked
        if (-not $?) { throw 'Build did not complete. The monitor was not started.' }
    }
    [void](Test-PlainPath $artifacts $true)
    Assert-NoPendingBuild $marker
    Assert-Distribution $dist -AllowLegacy
    Start-Process -FilePath $exe -WorkingDirectory $dist -WindowStyle Normal
} finally {
    $gate.ReleaseMutex()
    $gate.Dispose()
}

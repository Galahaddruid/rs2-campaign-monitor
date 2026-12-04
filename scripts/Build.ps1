$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$project = Join-Path $root 'src/RS2Monitor/RS2Monitor.csproj'
$output = Join-Path $root 'dist'
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw 'Install the .NET 9 or .NET 10 SDK to build from source.'
}
$workingTreeState = 'unknown'

if ((Test-Path -LiteralPath (Join-Path $root '.git')) -and
    (Get-Command git -ErrorAction SilentlyContinue)) {
    $gitStatus = & git -C $root status --porcelain --untracked-files=normal

    if ($LASTEXITCODE -eq 0) {
        $workingTreeState = if ($gitStatus) { 'dirty' } else { 'clean' }
    }
}

& dotnet publish $project -c Release -r win-x64 --self-contained true -o $output "-p:BuildWorkingTreeState=$workingTreeState"
if ($LASTEXITCODE -ne 0) { throw 'Build failed. The monitor was not started.' }
$config = Join-Path $output 'config.json'
if (-not (Test-Path -LiteralPath $config)) {
    Copy-Item -LiteralPath (Join-Path $root 'src/RS2Monitor/config.example.json') -Destination $config
}
$test = Start-Process -FilePath (Join-Path $output 'RS2Monitor.exe') -ArgumentList '--self-test' -WindowStyle Hidden -Wait -PassThru
if ($test.ExitCode -ne 0) { throw 'Monitor self-test failed. The monitor was not started.' }
Write-Host "Ready: $output"

#Requires -Version 7.0

function Assert-PlainItem {
    param(
        [string]$Path,
        [bool]$Directory
    )

    $item = Get-Item -LiteralPath $Path -Force -ErrorAction Stop

    if ($item.PSProvider.Name -ne 'FileSystem') {
        throw "File system item required: $Path"
    }

    if ($item.PSIsContainer -ne $Directory) {
        throw "Unexpected item type: $Path"
    }

    if ($item.Attributes -band
        [System.IO.FileAttributes]::ReparsePoint) {
        throw "Reparse point is not allowed: $Path"
    }
}

function Assert-PlainDirectoryChain {
    param([string]$Path)

    $directory = [System.IO.DirectoryInfo]::new($Path)

    while ($null -ne $directory) {
        Assert-PlainItem $directory.FullName $true
        $directory = $directory.Parent
    }
}

function Get-ValidatedDirectory {
    param(
        [string]$Path,
        [string]$Name
    )

    if ([string]::IsNullOrWhiteSpace($Path) -or
        $Path -notmatch '^[A-Za-z]:[\\/]') {
        throw "Absolute drive path required: $Name"
    }

    $fullPath = [System.IO.Path]::GetFullPath($Path)
    $fullPath = [System.IO.Path]::TrimEndingDirectorySeparator($fullPath)

    if ($fullPath -eq [System.IO.Path]::GetPathRoot($fullPath)) {
        throw "Drive root is not allowed: $Name"
    }

    Assert-PlainDirectoryChain $fullPath

    return $fullPath
}

function Test-DirectoryOverlap {
    param(
        [string]$First,
        [string]$Second
    )

    $firstPrefix = $First.TrimEnd('\', '/') + '\'
    $secondPrefix = $Second.TrimEnd('\', '/') + '\'

    return (
        $firstPrefix.StartsWith(
            $secondPrefix,
            [System.StringComparison]::OrdinalIgnoreCase
        ) -or
        $secondPrefix.StartsWith(
            $firstPrefix,
            [System.StringComparison]::OrdinalIgnoreCase
        )
    )
}

function Get-UE4SSContext {
    param(
        [Parameter(Mandatory)]
        [string]$ConfigPath
    )

    Assert-PlainItem $ConfigPath $false

    $configFile = Get-Item -LiteralPath $ConfigPath -Force

    Assert-PlainDirectoryChain $configFile.DirectoryName

    $config = Get-Content -LiteralPath $configFile.FullName -Raw |
        ConvertFrom-Json -AsHashtable -NoEnumerate -ErrorAction Stop

    if ($config -isnot [System.Collections.IDictionary]) {
        throw 'Development configuration must be a JSON object.'
    }

    $schemaVersion = $config['schemaVersion']

    if (($schemaVersion -isnot [int] -and
        $schemaVersion -isnot [long]) -or
        $schemaVersion -ne 1) {
        throw 'Unsupported development configuration schema.'
    }

    foreach ($name in @(
        'gameDirectory'
        'validationDirectory'
        'logDirectory'
    )) {
        if ($config[$name] -isnot [string] -or
            [string]::IsNullOrWhiteSpace($config[$name])) {
            throw "Missing or invalid configuration value: $name"
        }
    }

    $gameDirectory = Get-ValidatedDirectory `
        $config['gameDirectory'] 'gameDirectory'

    $validation = Get-ValidatedDirectory `
        $config['validationDirectory'] 'validationDirectory'

    $logDirectory = Get-ValidatedDirectory `
        $config['logDirectory'] 'logDirectory'

    if (Test-DirectoryOverlap $gameDirectory $validation) {
        throw 'Game and validation directories must not overlap.'
    }

    if (Test-DirectoryOverlap $gameDirectory $logDirectory) {
        throw 'Game and development log directories must not overlap.'
    }

    $win64 = Join-Path $gameDirectory 'Game\Binaries\Win64'

    Assert-PlainDirectoryChain $win64

    if ([System.IO.Path]::GetPathRoot($win64) -ne
        [System.IO.Path]::GetPathRoot($validation)) {
        throw 'Cross-drive UE4SS switching is not supported.'
    }

    return [PSCustomObject]@{
        ConfigPath        = $configFile.FullName
        GameDirectory     = $gameDirectory
        Win64             = $win64
        Validation        = $validation
        Profiles          = Join-Path $validation 'profiles'
        Logs              = Join-Path $validation 'logs'
        Pending           = Join-Path $validation 'switch.pending'
        Backups           = Join-Path $validation 'backups'
        SharedMods        = Join-Path $validation 'shared-mods'
        LogDirectory      = $logDirectory
    }
}

function Assert-SameFile {
    param(
        [string]$Path,
        [string]$Reference
    )

    Assert-PlainItem $Path $false
    Assert-PlainItem $Reference $false

    $actual = (Get-FileHash -LiteralPath $Path `
        -Algorithm SHA256).Hash

    $expected = (Get-FileHash -LiteralPath $Reference `
        -Algorithm SHA256).Hash

    if ($actual -ne $expected) {
        throw "Binary hash mismatch: $Path"
    }
}

function Assert-Stopped {
    $names = @(
        'Romancing SaGa 2 RotS-Win64'
        'Romancing SaGa 2 RotS'
        'RS2Monitor'
        'RS2CampaignMonitor'
    )

    $running = @(
        Get-Process -Name $names `
            -ErrorAction SilentlyContinue
    )

    if ($running.Count -gt 0) {
        $running |
            Select-Object ProcessName, Id |
            Format-Table -AutoSize |
            Out-Host

        throw 'Close the game and monitor before modifying the UE4SS environment.'
    }
}

function Get-ManagedEntries {
    param(
        [string]$Root,
        [switch]$Profile
    )

    $entries = Get-ChildItem -LiteralPath $Root -Force

    if ($Profile) {
        $entries
    } else {
        $entries | Where-Object {
            $_.Name -match '^(UE4SS([._-]|$)|Mods$|dwmapi\.dll$)'
        }
    }
}

function Get-CurrentVersion {
    param([string]$Win64)

    $legacy = Test-Path -LiteralPath `
        (Join-Path $Win64 'UE4SS.dll')

    $modern = Test-Path -LiteralPath `
        (Join-Path $Win64 'ue4ss')

    if ($legacy -and -not $modern) {
        return '3.0.1'
    }

    if ($modern -and -not $legacy) {
        return '4.0.0'
    }

    throw 'Missing or mixed UE4SS installation.'
}

function Assert-Layout {
    param(
        [string]$Root,
        [string]$Version,
        [string]$Validation,
        [switch]$Profile
    )

    Assert-PlainItem $Root $true

    $legacyRequired = @(
        'dwmapi.dll'
        'UE4SS.dll'
        'UE4SS-settings.ini'
        'Mods'
    )

    $legacyOptional = @(
        'UE4SS.log'
        'UE4SS_ObjectDump.txt'
    )

    $modernRequired = @(
        'dwmapi.dll'
        'ue4ss'
    )

    if ($Version -eq '3.0.1') {
        $required = $legacyRequired
        $allowed = $legacyRequired + $legacyOptional
    } elseif ($Version -eq '4.0.0') {
        $required = $modernRequired
        $allowed = $modernRequired
    } else {
        throw "Unsupported version: $Version"
    }

    foreach ($entry in @(Get-ManagedEntries $Root -Profile:$Profile)) {
        if ($entry.Name -notin $allowed) {
            throw "Unexpected managed item: $($entry.FullName)"
        }

        $directory = $entry.Name -in @('Mods', 'ue4ss')

        Assert-PlainItem $entry.FullName $directory
    }

    foreach ($name in $required) {
        $path = Join-Path $Root $name
        $directory = $name -in @('Mods', 'ue4ss')

        Assert-PlainItem $path $directory
    }

    if ($Version -eq '3.0.1') {
        $reference = Join-Path $Validation '3.0.1-extracted'

        Assert-PlainItem $reference $true

        Assert-SameFile `
            (Join-Path $Root 'dwmapi.dll') `
            (Join-Path $reference 'dwmapi.dll')

        Assert-SameFile `
            (Join-Path $Root 'UE4SS.dll') `
            (Join-Path $reference 'UE4SS.dll')

        Assert-PlainItem `
            (Join-Path $Root 'Mods\mods.txt') $false
    } else {
        $reference = Join-Path $Validation '4.0.0-backup'

        Assert-PlainItem $reference $true
        Assert-PlainItem `
            (Join-Path $reference 'ue4ss') $true

        Assert-SameFile `
            (Join-Path $Root 'dwmapi.dll') `
            (Join-Path $reference 'dwmapi.dll')

        Assert-SameFile `
            (Join-Path $Root 'ue4ss\UE4SS.dll') `
            (Join-Path $reference 'ue4ss\UE4SS.dll')

        Assert-PlainItem `
            (Join-Path $Root 'ue4ss\UE4SS-settings.ini') $false

        Assert-PlainItem `
            (Join-Path $Root 'ue4ss\Mods') $true

        Assert-PlainItem `
            (Join-Path $Root 'ue4ss\Mods\mods.txt') $false
    }
}

function Assert-State {
    param(
        [Parameter(Mandatory)]
        [PSCustomObject]$Context
    )

    Assert-PlainDirectoryChain $Context.Win64
    Assert-PlainDirectoryChain $Context.Profiles

    Assert-PlainItem `
        (Join-Path $Context.Win64 'Romancing SaGa 2 RotS-Win64.exe') `
        $false

    $current = Get-CurrentVersion $Context.Win64

    Assert-Layout $Context.Win64 $current $Context.Validation

    foreach ($version in @('3.0.1', '4.0.0')) {
        $profile = Join-Path $Context.Profiles $version

        Assert-PlainItem $profile $true

        if ($version -eq $current) {
            if (@(Get-ChildItem -LiteralPath $profile -Force).Count -ne 0) {
                throw "Active version profile must be empty: $profile"
            }
        } else {
            Assert-Layout $profile $version $Context.Validation -Profile
        }
    }

    return $current
}

function Assert-NoPendingOperation {
    param([string]$Pending)

    if (Test-Path -LiteralPath $Pending) {
        throw "Unfinished transaction detected: $Pending"
    }
}

function Enter-UE4SSOperation {
    param([string]$Pending)

    Assert-PlainDirectoryChain (Split-Path -Parent $Pending)

    $guard = [System.IO.File]::Open(
        $Pending,
        [System.IO.FileMode]::CreateNew,
        [System.IO.FileAccess]::Write,
        [System.IO.FileShare]::None
    )

    $guard.Dispose()
}

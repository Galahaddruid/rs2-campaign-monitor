#Requires -Version 7.0

param(
    [Parameter(Mandatory)]
    [ValidateSet('RS2ConsoleProbe', 'RS2ClockProbe')]
    [string]$Mod,

    [ValidateSet('Both', '3.0.1', '4.0.0')]
    [string]$Target = 'Both',

    [string]$Repository = (
        Join-Path $PSScriptRoot '..\..'
    ),

    [switch]$Apply,

    [string]$ConfigPath = (
        Join-Path $PSScriptRoot 'dev-config.local.json'
    )
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Get-ModRoot {
    param(
        [string]$Version,
        [string]$Current
    )

    if ($Version -eq $Current) {
        $root = $Context.Win64
    } else {
        $root = Join-Path $Context.Profiles $Version
    }

    if ($Version -eq '4.0.0') {
        $root = Join-Path $root 'ue4ss'
    }

    return (Join-Path $root 'Mods')
}

function Get-SyncPlan {
    param([string]$Current)

    $obsoleteFiles = @()

    if ($Mod -eq 'RS2ConsoleProbe') {
        $sourceRoot = Join-Path $Repository "mod\$Mod"
    } else {
        $sourceRoot = Join-Path $Context.SharedMods $Mod
    }

    Assert-PlainDirectoryChain $sourceRoot

    $sourceScripts = Join-Path $sourceRoot 'scripts'

    Assert-PlainDirectoryChain $sourceScripts

    if ($Mod -eq 'RS2ConsoleProbe') {
        $legacyFiles = @(
            'export-investigation.lua'
            'export-quests.lua'
            'rs2_paths.lua'
        )

        $currentFiles = @(
            'rs2_common_paths.lua'
            'rs2_console_probe.lua'
            'rs2_export_investigation.lua'
            'rs2_export_quests.lua'
        )

        $legacyPresent = @(
            $legacyFiles | Where-Object {
                Test-Path -LiteralPath (Join-Path $sourceScripts $_)
            }
        )

        $currentPresent = @(
            $currentFiles | Where-Object {
                Test-Path -LiteralPath (Join-Path $sourceScripts $_)
            }
        )

        if ($legacyPresent.Count -eq $legacyFiles.Count -and
            $currentPresent.Count -eq 0) {
            $files = @('main.lua') + $legacyFiles
            $obsoleteFiles = $currentFiles
        } elseif ($currentPresent.Count -eq $currentFiles.Count -and
            $legacyPresent.Count -eq 0) {
            $files = @('main.lua') + $currentFiles
            $obsoleteFiles = $legacyFiles
        } else {
            throw "Missing or mixed Lua module layout: $sourceScripts"
        }
    } else {
        $files = @(
            'main.lua'
        )
    }

    $versions = if ($Target -eq 'Both') {
        @('3.0.1', '4.0.0')
    } else {
        @($Target)
    }

    foreach ($version in $versions) {
        $modsRoot = Get-ModRoot $version $Current
        $modRoot = Join-Path $modsRoot $Mod
        $scriptsRoot = Join-Path $modRoot 'scripts'

        Assert-PlainDirectoryChain $modsRoot

        foreach ($directory in @($modRoot, $scriptsRoot)) {
            if (Test-Path -LiteralPath $directory) {
                Assert-PlainDirectoryChain $directory
            }
        }

        foreach ($file in $files) {
            $source = Join-Path $sourceScripts $file
            $destination = Join-Path $scriptsRoot $file

            Assert-PlainItem $source $false

            $sourceHash = (
                Get-FileHash -LiteralPath $source `
                    -Algorithm SHA256
            ).Hash

            $destinationHash = $null
            $action = 'Create'

            if (Test-Path -LiteralPath $destination) {
                Assert-PlainItem $destination $false

                $destinationHash = (
                    Get-FileHash -LiteralPath $destination `
                        -Algorithm SHA256
                ).Hash

                if ($sourceHash -eq $destinationHash) {
                    $action = 'Unchanged'
                } else {
                    $action = 'Update'
                }
            }

            [PSCustomObject]@{
                Version = $version
                File = $file
                Action = $action
                Source = $source
                Destination = $destination
                SourceHash = $sourceHash
                DestinationHash = $destinationHash
            }
        }

        foreach ($file in $obsoleteFiles) {
            $destination = Join-Path $scriptsRoot $file

            if (-not (Test-Path -LiteralPath $destination)) {
                continue
            }

            Assert-PlainItem $destination $false

            $destinationHash = (
                Get-FileHash -LiteralPath $destination `
                    -Algorithm SHA256
            ).Hash

            [PSCustomObject]@{
                Version = $version
                File = $file
                Action = 'Remove'
                Source = $null
                Destination = $destination
                SourceHash = $null
                DestinationHash = $destinationHash
            }
        }
    }
}

function Assert-DestinationUnchanged {
    param([PSCustomObject]$Entry)

    if ($Entry.Action -eq 'Create') {
        if (Test-Path -LiteralPath $Entry.Destination) {
            throw "Destination appeared: $($Entry.Destination)"
        }

        return
    }

    Assert-PlainDirectoryChain (
        Split-Path -Parent $Entry.Destination
    )

    Assert-PlainItem $Entry.Destination $false

    $currentHash = (
        Get-FileHash -LiteralPath $Entry.Destination `
            -Algorithm SHA256
    ).Hash

    if ($currentHash -ne $Entry.DestinationHash) {
        throw "Destination changed: $($Entry.Destination)"
    }
}

function Write-SyncTransaction {
    param([string]$Message)

    $line = '{0} {1}' -f `
        (Get-Date -Format 'yyyy-MM-dd HH:mm:ss.fff'), `
        $Message

    Add-Content -LiteralPath $Context.Pending `
        -Value $line -Encoding utf8NoBOM
}

function Invoke-Sync {
    param(
        [string]$Current,
        [ref]$MutationStarted
    )

    $plan = @(Get-SyncPlan $Current)

    Write-Host ''
    Write-Host "Current UE4SS: $Current"
    Write-Host "Mod: $Mod"
    Write-Host "Target: $Target"

    if ($Mod -eq 'RS2ConsoleProbe') {
        Write-Host "Repository: $Repository"
    }

    Write-Host ''

    $plan |
        Select-Object Version, File, Action |
        Format-Table -AutoSize |
        Out-Host

    $changes = @(
        $plan | Where-Object {
            $_.Action -ne 'Unchanged'
        }
    )

    if ($changes.Count -eq 0) {
        Write-Host 'All files are already synchronized.'
        return
    }

    if (-not $Apply) {
        Write-Host 'Preview only. No files changed.'
        Write-Host 'Use -Apply to synchronize.'
        return
    }

    Assert-Stopped

    $backupId = '{0}-{1}' -f `
        (Get-Date -Format 'yyyyMMdd-HHmmss-fff'), `
        ([guid]::NewGuid().ToString('N'))

    Assert-PlainDirectoryChain $Context.Backups

    $backupParent = Join-Path $Context.Backups 'mod-sync'

    if (-not (Test-Path -LiteralPath $backupParent)) {
        New-Item -ItemType Directory `
            -Path $backupParent | Out-Null
    }

    Assert-PlainDirectoryChain $backupParent

    $backupRoot = Join-Path $backupParent $backupId

    if (Test-Path -LiteralPath $backupRoot) {
        throw "Backup directory already exists: $backupRoot"
    }

    New-Item -ItemType Directory `
        -Path $backupRoot | Out-Null

    Assert-PlainDirectoryChain $backupRoot

    Write-Host "Backup directory: $backupRoot"

    Write-SyncTransaction "BACKUP: $backupRoot"

    # Record the complete synchronization plan.
    ConvertTo-Json -InputObject $plan -Depth 4 |
        Set-Content -LiteralPath "$backupRoot\plan.json" `
            -Encoding utf8NoBOM

    # Back up all existing files before updating or removing any of them.
    foreach ($entry in $changes) {
        if ($entry.Action -notin @('Update', 'Remove')) {
            continue
        }

        Assert-DestinationUnchanged $entry

        $backupDirectory = Join-Path $backupRoot `
            "$($entry.Version)\$Mod\scripts"

        New-Item -ItemType Directory `
            -Path $backupDirectory -Force | Out-Null

        Assert-PlainDirectoryChain $backupDirectory

        $backup = Join-Path $backupDirectory $entry.File

        Copy-Item -LiteralPath $entry.Destination `
            -Destination $backup

        $backupHash = (
            Get-FileHash -LiteralPath $backup `
                -Algorithm SHA256
        ).Hash

        if ($backupHash -ne $entry.DestinationHash) {
            throw "Backup verification failed: $backup"
        }
    }

    Assert-Stopped

    # Revalidate all planned destinations and required sources.
    foreach ($entry in $changes) {
        Assert-DestinationUnchanged $entry

        if ($entry.Action -ne 'Remove') {
            Assert-PlainDirectoryChain (
                Split-Path -Parent $entry.Source
            )

            Assert-PlainItem $entry.Source $false

            $sourceHash = (
                Get-FileHash -LiteralPath $entry.Source `
                    -Algorithm SHA256
            ).Hash

            if ($sourceHash -ne $entry.SourceHash) {
                throw "Source changed: $($entry.Source)"
            }
        }
    }

    # Install and verify required files before removing obsolete files.
    $orderedChanges = @(
        $changes | Where-Object { $_.Action -ne 'Remove' }
    ) + @(
        $changes | Where-Object { $_.Action -eq 'Remove' }
    )

    Write-SyncTransaction 'MUTATION STARTED'

    # Retain the transaction marker if any subsequent operation fails.
    $MutationStarted.Value = $true

    foreach ($entry in $orderedChanges) {
        $modsRoot = Get-ModRoot $entry.Version $Current
        $modRoot = Join-Path $modsRoot $Mod
        $directory = Join-Path $modRoot 'scripts'

        Assert-PlainDirectoryChain $modsRoot

        foreach ($path in @($modRoot, $directory)) {
            if (-not (Test-Path -LiteralPath $path)) {
                New-Item -ItemType Directory `
                    -Path $path | Out-Null
            }

            Assert-PlainDirectoryChain $path
        }

        Assert-DestinationUnchanged $entry

        Write-SyncTransaction (
            '{0}: {1}' -f $entry.Action, $entry.Destination
        )

        if ($entry.Action -eq 'Remove') {
            Remove-Item -LiteralPath $entry.Destination -Force

            if (Test-Path -LiteralPath $entry.Destination) {
                throw "Removal verification failed: $($entry.Destination)"
            }

            Write-SyncTransaction 'REMOVE COMPLETED'

            Write-Host (
                '[PASS] {0}: {1} removed' -f `
                    $entry.Version, $entry.File
            )

            continue
        }

        $temporary = Join-Path $directory `
            ('.sync-' + [guid]::NewGuid().ToString('N') + '.tmp')

        try {
            Assert-PlainDirectoryChain (
                Split-Path -Parent $entry.Source
            )

            Assert-PlainItem $entry.Source $false

            Copy-Item -LiteralPath $entry.Source `
                -Destination $temporary

            $temporaryHash = (
                Get-FileHash -LiteralPath $temporary `
                    -Algorithm SHA256
            ).Hash

            if ($temporaryHash -ne $entry.SourceHash) {
                throw "Source changed: $($entry.Source)"
            }

            Assert-PlainDirectoryChain $directory
            Assert-DestinationUnchanged $entry

            Move-Item -LiteralPath $temporary `
                -Destination $entry.Destination -Force

            $actual = (
                Get-FileHash -LiteralPath $entry.Destination `
                    -Algorithm SHA256
            ).Hash

            if ($actual -ne $entry.SourceHash) {
                throw "Verification failed: $($entry.Destination)"
            }

            Write-SyncTransaction 'COPY COMPLETED'

            Write-Host (
                '[PASS] {0}: {1}' -f `
                    $entry.Version, $entry.File
            )
        } finally {
            if (Test-Path -LiteralPath $temporary) {
                Remove-Item -LiteralPath $temporary -Force
            }
        }
    }

    $verified = Assert-State $Context

    if ($verified -ne $Current) {
        throw 'Active UE4SS version changed during synchronization.'
    }

    $remaining = @(
        Get-SyncPlan $Current | Where-Object {
            $_.Action -ne 'Unchanged'
        }
    )

    if ($remaining.Count -ne 0) {
        throw 'Final synchronization verification failed.'
    }

    Write-SyncTransaction 'RESULT: SUCCESS'

    Write-Host ''
    Write-Host 'Synchronization completed.' `
        -ForegroundColor Green

    Write-Host 'All destination hashes verified.'
    Write-Host 'mods.txt was not modified.'
}

$mutationStarted = $false
$ownsMarker = $false

try {
    . (Join-Path $PSScriptRoot 'UE4SS.Common.ps1')

    $Context = Get-UE4SSContext -ConfigPath $ConfigPath

    if ($Mod -eq 'RS2ConsoleProbe') {
        $repositoryItem = Get-Item -LiteralPath $Repository -Force

        $Repository = Get-ValidatedDirectory `
            $repositoryItem.FullName 'Repository'

        if ((Test-DirectoryOverlap $Repository $Context.GameDirectory) -or
            (Test-DirectoryOverlap $Repository $Context.Validation)) {
            throw 'Repository must not overlap the game or validation directory.'
        }
    }

    Assert-NoPendingOperation $Context.Pending

    if ($Apply) {
        Assert-Stopped

        # Acquire the shared marker before verifying the environment.
        Enter-UE4SSOperation $Context.Pending
        $ownsMarker = $true

        try {
            Write-SyncTransaction "MOD SYNC: $Mod -> $Target"

            Assert-Stopped

            $current = Assert-State $Context

            Invoke-Sync $current ([ref]$mutationStarted)
        } catch {
            if (-not $mutationStarted) {
                Remove-Item -LiteralPath $Context.Pending
                $ownsMarker = $false
            }

            throw
        }

        Remove-Item -LiteralPath $Context.Pending
        $ownsMarker = $false
    } else {
        $current = Assert-State $Context

        Assert-NoPendingOperation $Context.Pending

        Invoke-Sync $current ([ref]$mutationStarted)

        Assert-NoPendingOperation $Context.Pending
    }

    exit 0
} catch {
    Write-Host ''
    Write-Host "ERROR: $($_.Exception.Message)" `
        -ForegroundColor Red

    if ($ownsMarker) {
        Write-Warning "Recovery required: $($Context.Pending)"
        Write-Warning 'Do not start the game.'
        Write-Warning 'Review the transaction marker, backup and synchronization plan.'
    }

    exit 1
}

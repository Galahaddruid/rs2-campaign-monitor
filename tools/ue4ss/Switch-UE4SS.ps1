#Requires -Version 7.0

param(
    [ValidateSet('Menu', 'Verify', '3.0.1', '4.0.0')]
    [string]$Target = 'Menu',

    [string]$ConfigPath = (
        Join-Path $PSScriptRoot 'dev-config.local.json'
    )
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Write-Transaction {
    param([string]$Message)

    $line = '{0} {1}' -f `
        (Get-Date -Format 'yyyy-MM-dd HH:mm:ss.fff'), `
        $Message

    Add-Content -LiteralPath $Context.Pending `
        -Value $line -Encoding utf8NoBOM
}

function Complete-Transaction {
    param([string]$Result)

    Write-Transaction "RESULT: $Result"

    $name = 'switch-{0}-{1}.log' -f `
        (Get-Date -Format 'yyyyMMdd-HHmmss-fff'), `
        ([guid]::NewGuid().ToString('N'))

    Assert-PlainDirectoryChain $Context.Logs

    Move-Item -LiteralPath $Context.Pending `
        -Destination (Join-Path $Context.Logs $name)
}

function Move-Tracked {
    param(
        [string]$Source,
        [string]$Destination
    )

    Assert-PlainDirectoryChain (Split-Path -Parent $Source)
    Assert-PlainDirectoryChain (Split-Path -Parent $Destination)

    if (Test-Path -LiteralPath $Destination) {
        throw "Destination already exists: $Destination"
    }

    Write-Transaction "MOVE: $Source -> $Destination"

    Move-Item -LiteralPath $Source `
        -Destination $Destination

    $moves.Add([PSCustomObject]@{
        Source = $Source
        Destination = $Destination
    })

    Write-Transaction 'MOVE COMPLETED'
}

function Invoke-Switch {
    param([string]$Version)

    Assert-PlainDirectoryChain $Context.Logs

    $moves = [System.Collections.Generic.List[object]]::new()
    $mutationStarted = $false

    # Acquire the shared transaction marker before modifying files.
    Enter-UE4SSOperation $Context.Pending

    try {
        Assert-Stopped

        $current = Assert-State $Context

        Write-Transaction "CURRENT: $current"
        Write-Transaction "TARGET: $Version"

        if ($current -eq $Version) {
            Complete-Transaction 'NO CHANGE'
            Write-Host "UE4SS $Version is already active."
            return
        }

        $currentProfile = Join-Path $Context.Profiles $current
        $targetProfile = Join-Path $Context.Profiles $Version

        $currentEntries = @(
            Get-ManagedEntries $Context.Win64
        )

        $targetEntries = @(
            Get-ManagedEntries $targetProfile -Profile
        )

        Assert-Stopped

        # Disable automatic capture before changing the loader.
        $control = Join-Path $Context.Win64 'RS2-auto-capture.txt'

        if (Test-Path -LiteralPath $control) {
            Assert-PlainItem $control $false
        }

        [System.IO.File]::WriteAllText(
            $control,
            "off`n",
            [System.Text.Encoding]::ASCII
        )

        $mutationStarted = $true

        foreach ($entry in $currentEntries) {
            Move-Tracked `
                $entry.FullName `
                (Join-Path $currentProfile $entry.Name)
        }

        foreach ($entry in $targetEntries) {
            Move-Tracked `
                $entry.FullName `
                (Join-Path $Context.Win64 $entry.Name)
        }

        $verified = Assert-State $Context

        if ($verified -ne $Version) {
            throw 'Post-switch version verification failed.'
        }
    } catch {
        $reason = $_.Exception.Message
        $rollbackOk = $true

        if ($mutationStarted) {
            Write-Warning 'Switch failed. Attempting rollback.'

            for ($i = $moves.Count - 1; $i -ge 0; $i--) {
                $move = $moves[$i]

                try {
                    Assert-PlainDirectoryChain (
                        Split-Path -Parent $move.Source
                    )

                    Assert-PlainDirectoryChain (
                        Split-Path -Parent $move.Destination
                    )

                    if (Test-Path -LiteralPath $move.Source) {
                        throw "Rollback destination exists: $($move.Source)"
                    }

                    Move-Item -LiteralPath $move.Destination `
                        -Destination $move.Source
                } catch {
                    $rollbackOk = $false
                    Write-Warning $_.Exception.Message
                }
            }

            try {
                if ((Assert-State $Context) -ne $current) {
                    $rollbackOk = $false
                }
            } catch {
                $rollbackOk = $false
                Write-Warning $_.Exception.Message
            }
        }

        if ($rollbackOk) {
            Complete-Transaction "FAILED: $reason"
        } else {
            Write-Warning "Recovery required: $($Context.Pending)"
            Write-Warning 'Do not start the game.'
        }

        throw $reason
    }

    Complete-Transaction 'SUCCESS'

    Write-Host ''
    Write-Host "Switch completed: $current -> $Version" `
        -ForegroundColor Green

    Write-Host 'Binary hashes and profile layout verified.'
    Write-Host 'Automatic capture disabled.'
}

try {
    . (Join-Path $PSScriptRoot 'UE4SS.Common.ps1')

    $Context = Get-UE4SSContext -ConfigPath $ConfigPath

    Assert-NoPendingOperation $Context.Pending

    if ($Target -eq 'Menu') {
        $current = Assert-State $Context

        Write-Host ''
        Write-Host 'RS2 UE4SS Environment Switcher'
        Write-Host '=============================='
        Write-Host "Current version: $current"
        Write-Host ''
        Write-Host '[1] Switch to UE4SS 3.0.1'
        Write-Host '[2] Switch to UE4SS 4.0.0'
        Write-Host '[3] Verify environment'
        Write-Host '[0] Exit'
        Write-Host ''

        switch (Read-Host 'Select') {
            '1' { $Target = '3.0.1' }
            '2' { $Target = '4.0.0' }
            '3' { $Target = 'Verify' }
            '0' { exit 0 }
            default { throw 'Invalid selection.' }
        }
    }

    if ($Target -eq 'Verify') {
        Assert-NoPendingOperation $Context.Pending

        $current = Assert-State $Context

        Assert-NoPendingOperation $Context.Pending

        Write-Host ''
        Write-Host "Current version: $current"
        Write-Host 'Binary hashes: PASS'
        Write-Host 'Installation layout: PASS'
        Write-Host 'Profile consistency: PASS'
        Write-Host 'No files changed.'
    } else {
        Invoke-Switch $Target
    }

    exit 0
} catch {
    Write-Host ''
    Write-Host "ERROR: $($_.Exception.Message)" `
        -ForegroundColor Red

    exit 1
}

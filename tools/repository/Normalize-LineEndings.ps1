#Requires -Version 7.0

[CmdletBinding()]
param(
    [switch]$Apply,

    [switch]$Check,

    [ValidateNotNullOrEmpty()]
    [string[]]$Path
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$PSApplicationOutputEncoding = [System.Text.UTF8Encoding]::new($false)

function Invoke-Git {
    param([string[]]$Arguments)

    $output = @(& git @Arguments)

    if ($LASTEXITCODE -ne 0) {
        throw "Git command failed: git $($Arguments -join ' ')"
    }

    return ($output -join "`n")
}

function Assert-PlainDirectoryChain {
    param([string]$Directory)

    $current = [System.IO.DirectoryInfo]::new($Directory)

    while ($null -ne $current) {
        $item = Get-Item -LiteralPath $current.FullName -Force

        if (-not $item.PSIsContainer -or
            ($item.Attributes -band
                [System.IO.FileAttributes]::ReparsePoint)) {
            throw "Unsafe directory: $($current.FullName)"
        }

        $current = $current.Parent
    }
}

function Get-RepositoryPath {
    param(
        [string]$Root,
        [string]$InputPath
    )

    $fullPath = [System.IO.Path]::GetFullPath($InputPath, $Root)

    $relativePath = [System.IO.Path]::GetRelativePath(
        $Root,
        $fullPath
    ).Replace('\', '/')

    if ($relativePath -eq '.' -or
        $relativePath -eq '..' -or
        $relativePath.StartsWith('../') -or
        [System.IO.Path]::IsPathRooted($relativePath) -or
        ($relativePath.Split('/') -contains '.git') -or
        $relativePath.Contains(':')) {
        throw "Path is outside the allowed repository scope: $InputPath"
    }

    return $relativePath
}

function Get-FileAttributes {
    param(
        [string]$Root,
        [string]$RelativePath
    )

    $raw = Invoke-Git -Arguments @(
        '-C', $Root,
        'check-attr', '-z',
        'text', 'eol', 'working-tree-encoding',
        '--', $RelativePath
    )

    $fields = $raw.Split([char]0)

    if ($fields.Count -ne 10 -or $fields[-1] -ne '') {
        throw "Unexpected Git attribute output: $RelativePath"
    }

    $attributes = @{}

    for ($i = 0; $i -lt 9; $i += 3) {
        $attributes[$fields[$i + 1]] = $fields[$i + 2]
    }

    return $attributes
}

function Assert-SafeFile {
    param(
        [string]$Root,
        [string]$File
    )

    $item = Get-Item -LiteralPath $File -Force

    if ($item.PSIsContainer -or
        ($item.Attributes -band
            [System.IO.FileAttributes]::ReparsePoint)) {
        throw "Unsafe file: $File"
    }

    Assert-PlainDirectoryChain $item.DirectoryName

    $directory = $item.Directory

    while ($null -ne $directory -and
        -not [string]::Equals(
            $directory.FullName,
            $Root,
            [System.StringComparison]::OrdinalIgnoreCase
        )) {

        if (Test-Path -LiteralPath (
            Join-Path $directory.FullName '.git'
        )) {
            throw "Nested repository is not supported: $File"
        }

        $directory = $directory.Parent
    }
}

function Get-BytesHash {
    param([byte[]]$Bytes)

    $sha256 = [System.Security.Cryptography.SHA256]::Create()

    try {
        return [System.BitConverter]::ToString(
            $sha256.ComputeHash($Bytes)
        ).Replace('-', '')
    } finally {
        $sha256.Dispose()
    }
}

try {
    if ($Apply -and $Check) {
        throw 'Specify either -Apply or -Check, not both.'
    }

    if (-not (Get-Command git -ErrorAction SilentlyContinue)) {
        throw 'Git is required.'
    }

    $root = Invoke-Git -Arguments @(
        '-C', $PSScriptRoot,
        'rev-parse', '--show-toplevel'
    )

    $root = [System.IO.Path]::TrimEndingDirectorySeparator(
        [System.IO.Path]::GetFullPath($root)
    )

    Assert-PlainDirectoryChain $root

    $mode = if ($Apply) {
        'Apply'
    } elseif ($Check) {
        'Check'
    } else {
        'Preview'
    }

    $explicitPaths = $PSBoundParameters.ContainsKey('Path')

    $utf8 = [System.Text.UTF8Encoding]::new($false, $true)

    $plan = [System.Collections.Generic.List[object]]::new()

    $compliant = 0
    $skipped = 0
    $blocked = 0
    $updated = 0

    if ($explicitPaths) {
        $candidates = @($Path)
    } else {
        $rawPaths = Invoke-Git -Arguments @(
            '-C', $root,
            'ls-files', '-z',
            '--cached',
            '--others',
            '--exclude-standard'
        )

        $candidates = @(
            $rawPaths.Split([char]0) |
                Where-Object { $_ -ne '' }
        )
    }

    $files = @(
        $candidates |
            ForEach-Object {
                Get-RepositoryPath $root $_
            } |
            Sort-Object -CaseSensitive -Unique
    )

    Write-Host ''
    Write-Host 'Repository line ending normalization'
    Write-Host '===================================='
    Write-Host "Repository: $root"
    Write-Host "Mode: $mode"
    Write-Host ''

    foreach ($relativePath in $files) {
        if ($explicitPaths -and -not (Test-Path -LiteralPath (
            Join-Path $root $relativePath
        ) -PathType Leaf)) {
            throw "Explicit file path does not exist or is not a file: $relativePath"
        }

        $attributes = Get-FileAttributes $root $relativePath
        $eol = $attributes['eol']

        if ($attributes['text'] -eq 'unset') {
            Write-Host "[SKIP] $relativePath (binary attribute)" `
                -ForegroundColor DarkGray

            $skipped++
            continue
        }

        if ($eol -notin @('lf', 'crlf')) {
            Write-Host "[SKIP] $relativePath (no explicit EOL rule)" `
                -ForegroundColor DarkGray

            $skipped++
            continue
        }

        if ($attributes['working-tree-encoding'] -notin
            @('unspecified', 'unset')) {
            Write-Host "[BLOCK] $relativePath (custom encoding attribute)" `
                -ForegroundColor Red

            $blocked++
            continue
        }

        $fullPath = Join-Path $root $relativePath

        if (-not (Test-Path -LiteralPath $fullPath)) {
            if ($explicitPaths) {
                throw "File not found: $fullPath"
            }

            Write-Host "[SKIP] $relativePath (not present)" `
                -ForegroundColor DarkGray

            $skipped++
            continue
        }

        Assert-SafeFile $root $fullPath

        $bytes = [System.IO.File]::ReadAllBytes($fullPath)

        $hasBom = (
            $bytes.Length -ge 3 -and
            $bytes[0] -eq 0xEF -and
            $bytes[1] -eq 0xBB -and
            $bytes[2] -eq 0xBF
        )

        if ($hasBom) {
            Write-Host "[BLOCK] $relativePath (UTF-8 BOM detected)" `
                -ForegroundColor Red

            $blocked++
            continue
        }

        try {
            $text = $utf8.GetString($bytes)
        } catch [System.Text.DecoderFallbackException] {
            Write-Host "[BLOCK] $relativePath (invalid UTF-8)" `
                -ForegroundColor Red

            $blocked++
            continue
        }

        if ([regex]::IsMatch(
            $text,
            '[\x00-\x08\x0B\x0C\x0E-\x1F]'
        )) {
            Write-Host "[BLOCK] $relativePath (binary or control data)" `
                -ForegroundColor Red

            $blocked++
            continue
        }

        if ($text.Length -gt 0 -and
            -not ($text.EndsWith("`n") -or
                $text.EndsWith("`r"))) {
            Write-Host "[BLOCK] $relativePath (missing final newline)" `
                -ForegroundColor Red

            $blocked++
            continue
        }

        $normalized = $text -replace '\r\n|\r|\n', "`n"

        if ($eol -eq 'crlf') {
            $normalized = $normalized.Replace("`n", "`r`n")
        }

        if ([string]::Equals(
            $text,
            $normalized,
            [System.StringComparison]::Ordinal
        )) {
            Write-Host "[PASS] $relativePath ($($eol.ToUpperInvariant()))" `
                -ForegroundColor Green

            $compliant++
            continue
        }

        $plan.Add([PSCustomObject]@{
            RelativePath = $relativePath
            FullPath     = $fullPath
            Eol          = $eol
            OriginalHash = Get-BytesHash $bytes
            ExpectedHash = Get-BytesHash ($utf8.GetBytes($normalized))
            Content      = $normalized
        })

        Write-Host "[CONVERT] $relativePath -> $($eol.ToUpperInvariant())" `
            -ForegroundColor Yellow
    }

    Write-Host ''
    Write-Host "Compliant: $compliant"
    Write-Host "Require conversion: $($plan.Count)"
    Write-Host "Skipped: $skipped"
    Write-Host "Blocked: $blocked"
    Write-Host ''

    if ($blocked -gt 0) {
        Write-Host 'Resolve blocked files before normalization.' `
            -ForegroundColor Red

        Write-Host 'No files modified.'

        exit 1
    }

    if ($Check) {
        if ($plan.Count -gt 0) {
            Write-Host 'Line ending check: FAIL' `
                -ForegroundColor Red

            exit 1
        }

        Write-Host 'Line ending check: PASS' `
            -ForegroundColor Green

        exit 0
    }

    if (-not $Apply) {
        Write-Host 'Preview only. No files modified.'
        Write-Host 'Use -Apply to normalize line endings.'

        exit 0
    }

    if ($plan.Count -eq 0) {
        Write-Host 'All applicable files are already normalized.' `
            -ForegroundColor Green

        exit 0
    }

    # Revalidate all source files before the first write.
    foreach ($entry in $plan) {
        Assert-SafeFile $root $entry.FullPath

        $actualHash = (
            Get-FileHash -LiteralPath $entry.FullPath `
                -Algorithm SHA256
        ).Hash

        if ($actualHash -ne $entry.OriginalHash) {
            throw "File changed during planning: $($entry.RelativePath)"
        }
    }

    foreach ($entry in $plan) {
        Assert-SafeFile $root $entry.FullPath

        $directory = Split-Path -Parent $entry.FullPath

        $temporary = Join-Path $directory (
            '.normalize-' + [guid]::NewGuid().ToString('N') + '.tmp'
        )

        try {
            Set-Content -LiteralPath $temporary `
                -Value $entry.Content `
                -Encoding utf8NoBOM `
                -NoNewline

            $temporaryHash = (
                Get-FileHash -LiteralPath $temporary `
                    -Algorithm SHA256
            ).Hash

            if ($temporaryHash -ne $entry.ExpectedHash) {
                throw "Temporary file verification failed: $temporary"
            }

            $actualHash = (
                Get-FileHash -LiteralPath $entry.FullPath `
                    -Algorithm SHA256
            ).Hash

            if ($actualHash -ne $entry.OriginalHash) {
                throw "File changed before replacement: $($entry.RelativePath)"
            }

            [System.IO.File]::Move(
                $temporary,
                $entry.FullPath,
                $true
            )

            $finalHash = (
                Get-FileHash -LiteralPath $entry.FullPath `
                    -Algorithm SHA256
            ).Hash

            if ($finalHash -ne $entry.ExpectedHash) {
                throw "Final verification failed: $($entry.RelativePath)"
            }

            $updated++

            Write-Host "[PASS] Normalized: $($entry.RelativePath)" `
                -ForegroundColor Green
        } finally {
            if (Test-Path -LiteralPath $temporary) {
                Remove-Item -LiteralPath $temporary -Force
            }
        }
    }

    Write-Host ''
    Write-Host "Normalized files: $updated"
    Write-Host 'Normalization completed.' `
        -ForegroundColor Green

    exit 0
} catch {
    Write-Host ''
    Write-Host "ERROR: $($_.Exception.Message)" `
        -ForegroundColor Red

    Write-Host 'Normalization stopped.'

    exit 2
}

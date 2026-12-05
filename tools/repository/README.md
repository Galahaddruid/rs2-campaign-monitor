# Repository Maintenance Tools

[日本語](README_ja.md)

## Line ending normalization

`Normalize-LineEndings.ps1` checks and normalizes working-tree line
endings according to explicit `eol` attributes in `.gitattributes`.

### Requirements

- PowerShell 7.0 or later
- Git

### Usage

Run the following commands from the repository root.

Preview normalization:

```powershell
.\tools\repository\Normalize-LineEndings.ps1
```

Check for violations without modifying files:

```powershell
.\tools\repository\Normalize-LineEndings.ps1 -Check
```

Apply normalization:

```powershell
.\tools\repository\Normalize-LineEndings.ps1 -Apply
```

Check selected files:

```powershell
.\tools\repository\Normalize-LineEndings.ps1 -Check -Path @(
    'tools/ue4ss/UE4SS.Common.ps1'
    'tools/ue4ss/dev-config.example.json'
)
```

Normalize a specific file:

```powershell
.\tools\repository\Normalize-LineEndings.ps1 -Apply -Path 'tools/ue4ss/dev-config.example.json'
```

Explicit paths should be specified relative to the repository root.

### File selection

By default, the tool considers tracked files and untracked files that
are not excluded by Git ignore rules.

Files without an explicit line ending rule are skipped. Files marked
as binary are also skipped.

Ignored files can be checked or normalized by explicitly specifying
their paths. This does not add them to the Git index.

### File format requirements

Files selected for normalization must use UTF-8 without a BOM.

Non-empty files must end with a newline.

The tool rejects invalid UTF-8, disallowed control characters, and
unsupported working-tree encoding attributes.

It does not convert character encodings, add missing final newlines,
or modify `.gitattributes`.

### Operation modes

| Mode | Behavior |
| --- | --- |
| Preview | Reports planned changes without modifying files. |
| Check | Reports violations without modifying files. |
| Apply | Normalizes eligible files after preflight validation. |

### Result classifications

| Status | Meaning |
| --- | --- |
| `PASS` | File already conforms to the applicable rule. |
| `CONVERT` | Line ending normalization is required. |
| `SKIP` | File is outside the applicable normalization scope. |
| `BLOCK` | File requires manual investigation or correction. |

### Exit codes

| Code | Meaning |
| --- | --- |
| `0` | Operation completed successfully. |
| `1` | Blocking condition or Check-mode violation detected. |
| `2` | Invalid input or execution error. |

Preview can return exit code `0` even when normalization is required.
Use Check mode when violations must result in a nonzero exit code.

### Safety

The tool prepares and validates the normalization plan before
writing files.

Files outside the repository and unsafe filesystem paths are rejected.
An explicitly selected file must exist.

Files already conforming to the rules are not rewritten.

Normalization preserves text content other than line endings and does
not stage files or modify the Git index.

The operation is not a repository-wide atomic transaction. If an error
occurs during file replacement, some files may already have been
normalized.

Avoid concurrent editing and review the working-tree changes before
committing.

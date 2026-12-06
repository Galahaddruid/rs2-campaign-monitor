# UE4SS Development Tools

[日本語](README_ja.md)

These tools manage an existing UE4SS development environment for RS2
Campaign Monitor. They support switching between UE4SS 3.0.1 and 4.0.0
and synchronizing the associated Lua scripts.

They are intended for development and compatibility testing, not for
ordinary users installing RS2 Campaign Monitor.

## Requirements

- Windows
- PowerShell 7.0 or later
- An existing game installation
- A prepared UE4SS validation environment
- Reference binaries for UE4SS 3.0.1 and 4.0.0

Close the game and RS2 Campaign Monitor before switching UE4SS versions
or applying Mod synchronization.

## Local configuration

Copy `dev-config.example.json` to `dev-config.local.json` in this
directory and configure the following properties:

| Property | Description |
| --- | --- |
| `schemaVersion` | Configuration schema version. Must be `1`. |
| `gameDirectory` | Absolute path to the game installation directory. |
| `validationDirectory` | Absolute path to the external UE4SS validation directory. |
| `logDirectory` | Absolute path to the development log directory. |

All configured directories must exist.

The validation directory must not overlap the game installation.
The development log directory must not overlap the game installation.
The game binary directory and validation directory must be on the same
drive.

The local configuration is excluded from Git. Do not commit
machine-specific paths or local configuration files.

Use `-ConfigPath` to select a different configuration file explicitly.

## Validation environment

The tools expect an existing validation environment with the following
structure:

```text
validation/
  3.0.1-extracted/
    dwmapi.dll
    UE4SS.dll
  4.0.0-backup/
    dwmapi.dll
    ue4ss/
      UE4SS.dll
  profiles/
    3.0.1/
    4.0.0/
  shared-mods/
    RS2ClockProbe/
      scripts/
        main.lua
  backups/
  logs/
```

The reference binaries are used for SHA-256 verification.

The profile directory for the active version must be empty. The
inactive version must have a valid UE4SS installation in its profile
directory, including the required settings and Mods directories.

The active UE4SS installation is located in:

```text
<GameDirectory>/Game/Binaries/Win64/
```

UE4SS 3.0.1 uses the legacy layout with `UE4SS.dll`,
`UE4SS-settings.ini`, and `Mods` directly in the Win64 directory.

UE4SS 4.0.0 uses the nested `ue4ss` directory.

The tools do not download UE4SS, prepare reference binaries, or
automatically initialize the validation environment.

## Switching UE4SS versions

Run the following commands from the repository root.

Open the interactive menu:

```powershell
.\tools\ue4ss\Switch-UE4SS.ps1
```

Verify the current environment without switching:

```powershell
.\tools\ue4ss\Switch-UE4SS.ps1 -Target Verify
```

Switch to UE4SS 4.0.0:

```powershell
.\tools\ue4ss\Switch-UE4SS.ps1 -Target '4.0.0'
```

Switch to UE4SS 3.0.1:

```powershell
.\tools\ue4ss\Switch-UE4SS.ps1 -Target '3.0.1'
```

The switch operation verifies binary hashes and profile consistency.
When changing versions, it disables automatic capture and moves the
managed UE4SS installation entries between the game directory and the
corresponding profile directories.

Selecting the active version does not move installation files.

## Synchronizing Mods

Synchronization supports the following Mods:

- `RS2ConsoleProbe`
- `RS2ClockProbe`

The default target is `Both`, covering UE4SS 3.0.1 and 4.0.0.
A specific version can be selected with `-Target`.

The default operation is a preview.

```powershell
.\tools\ue4ss\Sync-UE4SSMod.ps1 -Mod RS2ConsoleProbe
```

Apply the synchronization plan:

```powershell
.\tools\ue4ss\Sync-UE4SSMod.ps1 -Mod RS2ConsoleProbe -Apply
```

Synchronize only UE4SS 4.0.0:

```powershell
.\tools\ue4ss\Sync-UE4SSMod.ps1 -Mod RS2ConsoleProbe -Target '4.0.0' -Apply
```

Preview ClockProbe synchronization:

```powershell
.\tools\ue4ss\Sync-UE4SSMod.ps1 -Mod RS2ClockProbe
```

ConsoleProbe is synchronized from the repository containing the tool,
unless another source directory is selected with `-Repository`.

ClockProbe is synchronized from the validation environment's
`shared-mods` directory.

Both the legacy and current ConsoleProbe module layouts are supported.
Incomplete or mixed source layouts are rejected.

Synchronization plans classify files as `Create`, `Update`, `Remove`,
or `Unchanged`.

Existing files scheduled for replacement or removal are backed up
before destination files are changed. The backup includes `plan.json`
and the original files.

Required files are installed before obsolete managed modules are
removed. Destination hashes are verified after synchronization.

Synchronization does not modify `mods.txt` or unrelated Lua files.

If all managed files are already synchronized, no synchronization
backup is created and no destination files are changed.

## Transaction safety

Switch and Sync share the `switch.pending` transaction marker in the
validation directory.

Operations that modify the environment acquire the marker exclusively
and verify the environment before proceeding.

Successful switch transactions are archived under `logs`. Successful
synchronization removes the pending marker.

If a switch fails after file movement begins, the tool attempts to
restore the original installation layout.

Automatic capture is not necessarily restored to its previous state
after a failed switch.

If synchronization fails after destination mutation begins, the tool
retains the marker and available backups. Synchronization does not
perform automatic rollback.

## Recovery

If `switch.pending` remains after a failed operation:

1. Keep the game and RS2 Campaign Monitor closed.
2. Do not run another switch or synchronization operation.
3. Preserve the pending marker, transaction records, and backups.
4. Inspect the actual installation and profile contents.
5. For a failed switch, compare the recorded moves with the actual
   locations of the managed files before restoring them.
6. For a failed synchronization, inspect `plan.json`, verify the
   backup hashes, and restore the affected files as appropriate.
   Files originally scheduled for creation may also require removal.
7. Remove the pending marker only after the failed transaction has
   been fully investigated and the environment has been restored.
8. Run Switch with `-Target Verify` and review synchronization previews
   before starting the game.

Do not delete the marker merely to bypass an error.

## Limitations

The transaction marker coordinates these development tools. It does
not prevent the game or unrelated programs from modifying files.

The tools do not guarantee recovery from power loss, abrupt process
termination, storage failure, or concurrent external modification.

UE4SS binaries, local configuration, validation profiles, and
machine-specific logs must remain outside the tracked project files.

# RS2 Campaign Monitor

**English** | [日本語](README_ja.md)

A local, read-only companion for **Romancing SaGa 2: Revenge of the Seven**, aimed at players planning generation jumps. A separate Windows window displays period battles, current Jump Points and the tracked quest. It does not modify the game's UI, save files or campaign values.

This repository is a fork of [Galahaddruid/rs2-campaign-monitor](https://github.com/Galahaddruid/rs2-campaign-monitor), maintained by Lilychic. The initial compatibility update adds support for UE4SS 4.0.0 while retaining support for UE4SS 3.0.1, together with improved build identification and log diagnostics.

![RS2 Campaign Monitor showing battle counts, Jump Points and tracked quest information](docs/images/RS2_Campaign_Monitor.png)

## Why this project exists

Generation jumps are difficult to plan when the game hides the values behind them. Choosing the order of quests often means keeping a mental tally of event points and searching for quest information online.

RS2 Campaign Monitor makes those hidden counters visible, bringing current Jump Points, period battles and available quest JP information into one window. It helps you plan when and where to trigger—or avoid—a generation jump, with less guesswork and manual bookkeeping. Quest coverage is still partial; unverified conditions are clearly marked.

## What you can track

- **Current period battles** and **current Jump Points** (event points).
- **Battles modulo 16**, battles until the next multiple of 16, and a red highlight when the configured JP/battle condition is met.
- **Tracked quest title** and **known total JP**, including route or continuation notes where available.
- **Generation-change effects** and **known quest failure conditions**, with unverified information labeled as such.
- **Quest and step IDs** in the expandable technical details.

Use manual **F6** captures or optional **auto-capture** (500 ms by default), and keep the window on a second monitor or on top of the game.

## AI development disclosure

The project code was developed entirely with AI assistance, with design direction, investigation and in-game testing performed by the author. AI involvement is not a guarantee of correctness: quest metadata and edge cases still need validation.

## Requirements

- Windows x64 and the Steam PC version of Revenge of the Seven.
- UE4SS **3.0.1** or **4.0.0**, installed separately. The release package does not include UE4SS.
- The self-contained Windows build includes the .NET 11 runtime. Building from source requires the .NET 11 SDK or a compatible newer SDK with Windows desktop support.
- The Windows x64 build requires a processor supporting the x86-64-v2 instruction set and a Windows version supported by [.NET 11](https://github.com/dotnet/core/blob/main/release-notes/11.0/supported-os.md). These requirements do not imply that every supported Windows version has been tested with this monitor.

The standard UE4SS 3.0.1 and 4.0.0 installation layouts described below are supported. Other loader versions, custom layouts, platforms and game editions are not verified.

## Installation

1. Install one of the following UE4SS versions, following its official instructions:
   - [UE4SS 3.0.1](https://github.com/UE4SS-RE/RE-UE4SS/releases/tag/v3.0.1)
   - [UE4SS 4.0.0](https://github.com/UE4SS-RE/RE-UE4SS/releases/tag/v4.0.0)

   Unreal Editor and Blueprint UI tools are not required.

2. Copy the supplied `mod/RS2ConsoleProbe` folder into the appropriate UE4SS `Mods` directory:

   | UE4SS version | Destination |
   | --- | --- |
   | 3.0.1 | `Game/Binaries/Win64/Mods` |
   | 4.0.0 | `Game/Binaries/Win64/ue4ss/Mods` |

3. Add `RS2ConsoleProbe : 1` to the corresponding `Mods/mods.txt`, preserving its existing entries and other mods. Enable logging to `UE4SS.log`. If upgrading from the prototype, keep `RS2GenerationDebug : 0`; do not enable both readers.
4. If a prebuilt Windows package is available from this fork's [Releases](https://github.com/Lilychic/rs2-campaign-monitor/releases), extract the entire archive into any writable folder and follow its launch instructions. Otherwise, build from source as described below. Use the monitor and reader supplied by the same revision.
5. Select the installation root containing `Game`, such as the `Romancing SaGa 2 RotS` folder. Do not select `Win64` or the executable itself.
6. Start or restart the game, load a save and press **F6**. The monitor will show the captured values.

The monitor detects the nested UE4SS layout by checking for `ue4ss/UE4SS.dll` under `Win64`. The reader mod discovers its own location; no edits to Lua paths or directory links are required.

Use only one UE4SS installation layout at a time. Remove obsolete loader files when switching versions, following the loader's instructions.

Installation and configuration do not edit campaign values. Existing mods and game saves are not included in this package.

### Clone or download the source

Clone the repository into any writable directory, or use GitHub's **Code → Download ZIP** and extract it:

```powershell
git clone https://github.com/Lilychic/rs2-campaign-monitor.git
```

Install the [.NET 11 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/11.0), then run **Start Monitor.cmd** at the repository root. It builds and tests the monitor on first launch and starts `dist/RS2Monitor.exe`.

Install UE4SS and copy the `mod` folder's reader as described above. The source archive does not contain a precompiled executable.


## Compatibility and crashes

No conflicts with other mods are expected in principle: this monitor reads campaign data and does not replace game assets or write campaign values. Compatibility with every mod combination has not been tested. Other mods can share hotkeys (F6/F7), change quest behavior or affect UE4SS itself.

**Installing UE4SS introduces an additional source of instability and can cause crashes independently of this monitor**, including at startup or while loading a save. Closing the monitor or turning off auto-capture does not unload UE4SS from the game. Save regularly.

For troubleshooting, check the log corresponding to your UE4SS installation:

| UE4SS version | Log file |
| --- | --- |
| 3.0.1 | `Game/Binaries/Win64/UE4SS.log` |
| 4.0.0 | `Game/Binaries/Win64/ue4ss/UE4SS.log` |

The expandable technical details show the detected UE4SS version, log timezone, monitor version and Git revision where available.

To isolate the reader, disable its entry in the corresponding `Mods/mods.txt` and restart the game. To isolate UE4SS itself, follow the loader's removal instructions and restart.

Consult the official release notes for your installed UE4SS version:
[3.0.1](https://github.com/UE4SS-RE/RE-UE4SS/releases/tag/v3.0.1) or
[4.0.0](https://github.com/UE4SS-RE/RE-UE4SS/releases/tag/v4.0.0).

The 3.0.1 release notes suggest `bUseUObjectArrayCache=false` for startup crashes and `GraphicsAPI=dx11` for a blank debugging window. These are troubleshooting options, not guaranteed fixes.

## Configuration

`config.json` sits next to the monitor executable:

```json
{
  "gameDirectory": ""
}
```

An empty, unreadable or invalid configuration opens the setup screen instead of the monitor. Capture is disabled there. Startup checks for `Game/Binaries/Win64/Romancing SaGa 2 RotS-Win64.exe` and the `Game/Content/Paks` folder. Missing files return you to setup with an explanation. These checks identify an installation; they do not verify every game file or supported build.

Use **Change…** next to the game directory to select another installation. Entering setup stops the old capture cycle. The new directory is saved only after validation. Configuration is stored locally; personal paths should not be committed to source control. If configuration cannot be saved, move the monitor into a writable folder.

If the reader script is missing, the monitor warns and disables auto-capture. Install the mod and reopen the monitor. A missing log is normal before UE4SS has run; the monitor waits for it rather than rejecting a valid game installation.

## Controls

- **F6 in the game:** manual capture.
- **Auto-capture:** off by default, with a default interval of **500 ms**. Accepted range: 100–60000 ms. Scheduling uses 100 ms increments and rounds up; timing is approximate.
- **Measured interval:** shows the measured time between consecutive automatic capture starts in milliseconds. A dash (—) indicates that no measurement is available.
- **Technical details:** expands quest/step IDs, the capture log path, monitor version, Git revision, build working-tree state, UE4SS version and log timezone.
- **Keep window on top:** useful for a second monitor.

Unchecking auto-capture or closing the monitor stops the cycle. If the monitor exits unexpectedly, its permission to capture expires within approximately five seconds. Run one monitor instance per game installation.

F7 is an optional development diagnostic export; it is not required for normal use. It writes `RS2-quests.json` and `RS2-quest-investigation.json` to the game's `Win64` directory. Diagnostic exports may contain incomplete data or report errors when game objects are unavailable.

The reader consists of five Lua files under `RS2ConsoleProbe/scripts`:

| File | Purpose |
| --- | --- |
| `main.lua` | UE4SS entry point |
| `rs2_console_probe.lua` | Manual and automatic capture, diagnostic key bindings |
| `rs2_common_paths.lua` | Shared path resolution |
| `rs2_export_quests.lua` | Quest data export |
| `rs2_export_investigation.lua` | Detailed investigation data export |

Install all five Lua files together. When upgrading from an earlier version, back up and remove the obsolete Lua modules from the previous layout.

The optimized reader caches object paths and translated titles, not Unreal object references. Repeated captures avoid global searches and full quest scans; log output is buffered outside the game thread. The optimized capture was tested in-game by the author and reported smooth. The first capture or a new quest can require additional lookup work.

## Interpretation and limitations

- Red period-battle and modulo counters mean **8 ≤ current JP ≤ 14** and **period battles % 16 ≤ current JP**. Outside this range the counters stay black. This color rule alone is not a universal prediction of a generation jump.
- Quest JP metadata currently covers 38 quest entries, not every quest. Some totals describe a continuation or alternate route. Totals are not necessarily the remaining JP in your current save.
- The event index was reconstructed from quest logic. Step associations and sums of unique events can be incomplete for branching quests or events triggered elsewhere.
- `AllowPeriodJump` allows a check; it does not mean a forced generation change. “Not at this step” refers only to indexed events.
- The Cumberland failure note describes a possible alternate route depending on progress. It does not report that your current save has failed. Unknown failure conditions remain “not verified”.
- Quest names use the game's active localization. English was tested; selecting another game language can change quest titles even though monitor labels are English.
- Loading screens, game updates and unsupported UE4SS versions can invalidate readings. Manual data remains a snapshot; its capture time is shown. Native game/mod failures cannot be caught by Lua error handling.
- UE4SS 3.0.1 log timestamps are interpreted as UTC. UE4SS 4.0.0 timestamps use the timezone declared in the log header.
- When timezone metadata is unavailable, logs identified as UE4SS 3.0.1 are treated as UTC. Otherwise, the monitor falls back to timestamp-format-based interpretation: timestamps without fractional seconds are treated as UTC, while fractional timestamps are treated as local time.
- Unsupported timezone identifiers and ambiguous or invalid daylight-saving timestamps are rejected rather than silently converted.
- Fractional log timestamps are stored with millisecond resolution and displayed with two fractional digits (10 ms resolution). Whole-second timestamps, including those from UE4SS 3.0.1, are displayed without fabricated fractional digits.
- The requested capture interval is a scheduling target. The measured interval is the elapsed time between consecutive automatic capture starts, measured using Lua's `os.clock()` on the supported Windows/MSVC environment.
- The measured interval is unavailable for manual captures, the first automatic capture, or when no valid preceding measurement exists after a detected stop, restart, interval change, capture execution error or clock anomaly.
- The monitor polls the latest capture every 500 ms, independently of the Lua capture loop. Intermediate captures may not appear on screen, but remain available in the UE4SS log.
- For UE4SS log input, the `Captured at:` label displays the log timestamp in local time. Automatic capture output is buffered, so this timestamp does not necessarily represent the actual capture start time.
- Timestamp resolution does not guarantee equivalent absolute timing accuracy. No independent clock calibration or log-output delay compensation is applied.

## Building and testing

From the repository root, build a self-contained release and run its self-tests:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Build.ps1
```

Run this command again after updating the source; the launcher reuses an existing build. Your local `dist/config.json` is preserved. Changes to Lua files must also be copied to the installed reader with the game closed.

Tests cover telemetry parsing, counter thresholds, capture control, foldout controls and configuration validation, including absent/malformed config, invalid paths and removed game files.

Additional regression tests cover:

- Legacy and nested UE4SS installation layouts.
- Capture-control path resolution.
- Legacy and fractional log timestamps, including millisecond preservation and timezone conversion.
- Measured capture intervals, missing or invalid interval values, and compatibility with existing logs and snapshots.
- Fractional timestamp and measured interval display in the monitor.
- UE4SS version and timezone header parsing.
- Explicit UTC and local timezone conversion.
- Incomplete captures and previous-session exclusion.
- Header detection in large log files.
- Unsupported timezone identifiers.

Game performance and native lifecycle behavior require in-game testing.

Builds produced by `scripts/Build.ps1` record the Git working-tree state when Git metadata is available. A dirty build contains uncommitted changes and is not uniquely identified by its commit hash alone.

Diagnostic launch options: `--demo`, `--log <path>` and `--file <path>`. Normal launch without arguments always uses the configuration workflow.

## Distribution scope

Source and mod code use the included MIT license. The package contains only the companion code and a reduced metadata index needed at runtime. It excludes game assets, cooked Blueprints, extracted localization tables, object dumps, saves, personal captures and investigation tools. Game names and identifiers belong to their respective owners. This is an unofficial project, not affiliated with the game developer, publisher or UE4SS project. Bundled .NET runtime components retain their own licenses and notices.

## Repository layout and future work

```text
src/RS2Monitor/       C# application, tests and reduced quest metadata
mod/RS2ConsoleProbe/  UE4SS Lua reader and optional diagnostic exporters
scripts/             Build and launch helpers
tools/ue4ss/          UE4SS development environment management
tools/repository/     Repository maintenance tools
docs/ROADMAP.md       Planned features and generation-counter research
Start Monitor.cmd    Source/release launcher
```

### Development tools

The repository includes optional tools for development and maintenance:

- [UE4SS development tools](tools/ue4ss/README.md): version switching, environment verification and Mod synchronization.
- [Repository maintenance tools](tools/repository/README.md): line ending verification and normalization.

These tools require PowerShell 7 or later and are not required for ordinary use of the monitor. UE4SS development tools require a separately prepared validation environment.

Keep machine-specific configurations, validation profiles, reference binaries, backups and development logs outside the tracked project files.

See the [changelog](CHANGELOG.md), [roadmap](docs/ROADMAP.md) and [contribution guidelines](CONTRIBUTING.md). Generation counters, Dantarg progression and Hiraga/Coppelia tracking are research targets, not features of this release. Campaign editing is not included.

# RS2 Campaign Monitor

A local, read-only companion for **Romancing SaGa 2: Revenge of the Seven**, aimed at players planning generation jumps. A separate Windows window displays period battles, current Jump Points and the tracked quest. It does not modify the game's UI, save files or campaign values.

![Campaign Monitor showing year 1086, Expert enemy level 21 of 32, 8 Jump Points and A Looming Threat](docs/images/RS2_Campaign_Monitor.png)

## Why this project exists

Generation jumps are difficult to plan when the game hides the values behind them. Choosing the order of quests often means keeping a mental tally of event points and searching for quest information online.

RS2 Campaign Monitor makes those hidden counters visible, bringing current Jump Points, period battles and available quest JP information into one window. It helps you plan when and where to trigger—or avoid—a generation jump, with less guesswork and manual bookkeeping. Quest coverage is still partial; unverified conditions are clearly marked.

## What you can track

- **Imperial timeline** shows the current year, estimated NPC generation and years to the next estimated boundary.
- **Battle statistics** include total battles and victories. Expand **Technical details** for escapes, defeats and the internal generation count.
- **Current period battles** and **current Jump Points** (event points).
- **Enemy Strength** shows difficulty, adjusted level and progress between the current and next thresholds. Equivalent victories assume five points per win and no event bonuses. Technical details and CSV retain raw levels.
- **Battles modulo 16**, battles until the next multiple of 16 and a red highlight when the remainder is at most the current JP within the 8–14 JP range.
- **Tracked quest title** and **known total JP**, including route or continuation notes where available.
- **Generation-change effects** and **known quest failure conditions**, with unverified information labeled as such.
- **Quest and step IDs** in the expandable technical details.

Use manual **F6** captures or optional **auto-capture** (500 ms by default), and keep the window on a second monitor or on top of the game.

## AI development disclosure

The project code was developed entirely with AI assistance, with design direction, investigation and in-game testing performed by the author. AI involvement is not a guarantee of correctness: quest metadata and edge cases still need validation.

## Requirements

- Windows x64 and the Steam PC version of Revenge of the Seven.
- UE4SS **3.0.1**, the version used during development, installed separately. The release package does not include UE4SS.
- The self-contained Windows release includes its .NET runtime. Building from source requires the .NET 9 SDK with Windows desktop support.

Only the UE4SS 3.0.1 layout described below has been tested. Other loader versions, layouts, platforms and game editions are not verified.

## Installation

Download [RS2 Campaign Monitor v1.1.0 for Windows x64](https://github.com/Galahaddruid/rs2-campaign-monitor/releases/download/v1.1.0/RS2CampaignMonitor-win-x64.zip) and extract the entire archive into a writable folder, or follow the [source instructions](#clone-or-download-the-source). The ZIP includes the self-contained monitor and its matching v13 Lua reader.

**Upgrading from 1.0.0?** Close the game and monitor. Extract the new version into a fresh folder, copy over your old `app/config.json` if desired, and update the installed reader in step 2. Keep your existing UE4SS installation and avoid duplicate entries in `mods.txt`.

1. Install [UE4SS 3.0.1 from its official release](https://github.com/UE4SS-RE/RE-UE4SS/releases/tag/v3.0.1), following its instructions. Its files and `Mods` directory should be in `Game/Binaries/Win64`. Unreal Editor and Blueprint UI tools are not required.
2. Copy the supplied `mod/RS2ConsoleProbe` folder into `Game/Binaries/Win64/Mods`.
3. Add `RS2ConsoleProbe : 1` to UE4SS's `Mods/mods.txt`, preserving its existing entries and other mods. Enable logging to `UE4SS.log`. If upgrading from the prototype, keep `RS2GenerationDebug : 0`; do not enable both readers.
4. **Start the game and load a save first**, then run **Start Monitor.cmd** or **app/RS2Monitor.exe**. A startup crash has been reported when the monitor is already open. The cause is under investigation.
5. Select the installation root containing `Game`, such as the `Romancing SaGa 2 RotS` folder. Do not select `Win64` or the executable itself.
6. Press **F6** in the game. The monitor will show the captured values.

The reader mod discovers its own location; no edits to Lua paths are required. Installation and configuration do not edit campaign values. Existing mods and game saves are not included in this package.

### Clone or download the source

Clone the repository into any writable directory, or use GitHub's **Code → Download ZIP** and extract it:

```powershell
git clone https://github.com/Galahaddruid/rs2-campaign-monitor.git
```

Install the [.NET 9 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/9.0) and follow installation steps 1–3. Start the game and load a save. Run **Start Monitor.cmd** at the repository root. It builds and tests the monitor on first launch and starts `dist/RS2Monitor.exe`. Continue with steps 5–6. When updating an existing build, [rebuild the monitor](#building-and-testing) and copy the updated reader before starting the game.

## Compatibility and crashes

No conflicts with other mods are expected in principle: this monitor reads campaign data and does not replace game assets or write campaign values. Compatibility with every mod combination has not been tested. Other mods can share hotkeys (F6/F7), change quest behavior or affect UE4SS itself.

**Installing UE4SS introduces an additional source of instability and can cause crashes independently of this monitor**, including at startup or while loading a save. Closing the monitor or turning off auto-capture does not unload UE4SS from the game. Save regularly.

For troubleshooting, check `Game/Binaries/Win64/UE4SS.log`. To isolate the reader, disable its entry in `Mods/mods.txt` and restart the game. To isolate UE4SS itself, follow the loader's removal instructions and restart. The [3.0.1 release notes](https://github.com/UE4SS-RE/RE-UE4SS/releases/tag/v3.0.1) document known issues and suggest `bUseUObjectArrayCache=false` for startup crashes and `GraphicsAPI=dx11` for a blank debugging window. These are troubleshooting options, not guaranteed fixes.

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

- **CSV history** is off by default. Enable it before capturing. Each session keeps every valid F6 sample and only changed automatic samples. **Open logs folder** opens `%LOCALAPPDATA%\RS2CampaignMonitor\Logs`. Timestamps use UTC. Blank fields indicate unavailable data.
- **F6 in the game:** manual capture.
- **Auto-capture:** off by default, with a default interval of **500 ms**. Accepted range: 100–60000 ms. Scheduling uses 100 ms increments and rounds up; timing is approximate.
- **Technical details:** expands quest/step IDs and the capture log path.
- **Keep window on top:** useful for a second monitor.

Unchecking auto-capture or closing the monitor stops the cycle. If the monitor exits unexpectedly, its permission to capture expires within approximately five seconds. Run one monitor instance per game installation. F7 is an optional development diagnostic export; it is not required for normal use.

The v13 reader caches object paths and translated titles and buffers log output outside the game thread. The first F6 after starting the game can cause a brief pause. Repeated captures ran smoothly in testing.

## Interpretation and limitations

- The NPC estimate counts 32-year intervals from year 1000. Its relationship to individual NPCs and imperial succession remains unverified.
- Enemy level uses the internal level plus 16 on Expert or 32 on Romancing. Expert matched Imperial Standing in testing. Other difficulties still need in-game confirmation. Progress measures points earned within the current level. Events can shorten the estimated number of victories.
- Red period-battle and modulo counters mean **8 ≤ current JP ≤ 14** and **period battles % 16 ≤ current JP**. Outside this range the counters stay black. This color rule alone is not a universal prediction of a generation jump.
- Quest JP metadata currently covers 38 quest entries, not every quest. Some totals describe a continuation or alternate route. Totals are not necessarily the remaining JP in your current save.
- The event index was reconstructed from quest logic. Step associations and sums of unique events can be incomplete for branching quests or events triggered elsewhere.
- `AllowPeriodJump` allows a check; it does not mean a forced generation change. “Not at this step” refers only to indexed events.
- The Cumberland failure note describes a possible alternate route depending on progress. It does not report that your current save has failed. Unknown failure conditions remain “not verified”.
- Quest names use the game's active localization. English was tested; selecting another game language can change quest titles even though monitor labels are English.
- Loading screens, game updates and unsupported UE4SS versions can invalidate readings. Manual data remains a snapshot; its capture time is shown. Native game/mod failures cannot be caught by Lua error handling.

## Building and testing

From the repository root, build a self-contained release and run its self-tests:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Build.ps1
```

Run this command again after updating the source; the launcher reuses an existing build. Your local `dist/config.json` is preserved. Changes to Lua files must also be copied to the installed reader with the game closed.

Self-tests cover telemetry parsing, enemy progression, CSV history, log rotation, capture controls, quest changes and configuration validation. For the simulated reader tests, install Python with `lupa` and run `python tools/tests/test-auto-probe.py`. See the [in-game checklist](docs/PHASE2-TESTS.md) and [telemetry observations](docs/TELEMETRY.md).

Diagnostic launch options: `--demo`, `--log <path>` and `--file <path>`. Normal launch without arguments always uses the configuration workflow.

## Distribution scope

Source and mod code use the included MIT license. The package contains only the companion code and a reduced metadata index needed at runtime. It excludes game assets, cooked Blueprints, extracted localization tables, object dumps, saves, personal captures and investigation tools. Game names and identifiers belong to their respective owners. This is an unofficial project, not affiliated with the game developer, publisher or UE4SS project. Bundled .NET runtime components retain their own licenses and notices.

## Repository layout and future work

```text
src/RS2Monitor/       C# application, tests and reduced quest metadata
mod/RS2ConsoleProbe/  UE4SS Lua reader and optional diagnostic exporters
scripts/             Build and launch helpers
tools/               Optional quest generator and Lua capture tests
docs/ROADMAP.md       Planned features and generation-counter research
Start Monitor.cmd    Source/release launcher
```

See the [changelog](CHANGELOG.md) and [roadmap](docs/ROADMAP.md). How generation counters affect Dantarg, Hiraga and Coppelia remains under investigation. Campaign editing is not included.

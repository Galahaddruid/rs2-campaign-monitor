# Roadmap and generation research

**English** | [日本語](ROADMAP_ja.md)

RS2 Campaign Monitor remains a read-only monitor. This roadmap describes development priorities and planned investigations, not promised features or release dates.

## Development infrastructure

The source tree includes development tools for UE4SS version switching, environment verification, Mod synchronization and repository line ending normalization.

The tools have been validated through isolated normal-operation and error-handling tests, together with live compatibility checks using UE4SS 3.0.1 and 4.0.0.

See the [UE4SS development tools](../tools/ue4ss/README.md) and [repository maintenance tools](../tools/repository/README.md) documentation.

Before the WinUI migration, the Windows Forms application source was reorganized into responsibility-based directories while retaining the existing single-project structure. Source reconstruction checks, a .NET 11 release publish, built-in self-tests and byte-identical monitor and setup previews confirmed the tested behavior. The published file layout was preserved.

No live in-game regression test was performed specifically for this C# source reorganization.

### WinUI 3 migration

The `feature/winui3-migration` branch now contains the WinUI 3 foundation, the Concept layout for Setup and Monitor, and variable whole-window transparency. The application still builds as one project. The build script tests a staged self-contained distribution before replacing `dist`.

Product Publish and SelfTest, the Concept and transparency SelfTests, and a desktop GUI smoke test passed during development. The isolated distribution checks passed 11/11. In an isolated development test with PowerShell 7.6.11 and .NET SDK 11.0.100, product Publish and SelfTest passed, with configuration preservation and previous-distribution backup confirmed. Additional warning and recovery-gate checks passed, as did launcher shell-selection and exit-code checks using a stub Run.ps1. These are provisional branch results. A clean build of the final commit, independent acceptance, validation without preinstalled SDK or runtimes, and real-game acceptance of the product remain open. The planned 2.0.0 release ZIP will contain the prebuilt self-contained product and user documents and assets. Its exact contents and verification are pending. Merge and release are pending.

Further development priorities include:

- Expand regression coverage, address reliability issues and improve packaging and release validation.
- Split application logic and presentation into separate projects. The split is planned, with the project structure and timing still to be decided.
- Improve DPI scaling and multi-monitor behavior, and add window position and size persistence, theme selection and multilingual UI.
- Investigate capture timing, including the delay between capture start and log output. See the [time-source investigation](research/TIME-SOURCE-INVESTIGATION.md).

## Next: generation and event-relative counters

Static inspection found `G01PeriodManagerAccessor:GetGenerationCount` with an integer **out parameter** named `OutGenerationCount`. The manager exposes the same operation, plus `ConvertYearsToGeneration` and `ConvertGenerationToYears`. `G01PeriodSaveInfo` contains `YearsCount` and `PreYearsCount`; `G01PeriodManager` also has `PrevGenerationCount`.

This is strong evidence that a generation value is accessible, but the Lua calling convention and meaning must be tested. Do not assume it is simply the number of emperors selected or the number of times a generation-jump screen appeared.

The quest condition system additionally exposes:

- `Cmd_CA_GenerationCount(InBufferIndex, InGenerationCount, InIsTotal)`.
- `G01QuestConditionBuffers.GenerationCount`.
- `G01GenerationCountConditionData.Current` and `.Base`.
- `G01GenerationCountConditionParam.Count` and `.bIsTotal`.
- A distinct period-jump condition containing `JumpCount` and `bIsTotal`.

These are candidates for distinguishing global progression, jump counts and progress since a quest trigger. Do not equate them without live comparison.

Acceptance checks: capture before/after a generation jump; compare different year lengths; test succession without a time skip; reload an earlier save; compare an event before and after its first trigger. Read on the game thread and retain the existing performance protections. Publish raw observations before adding predictions.

## Dantarg tracker

`BP_Sys7HR_Dantarg` contains `FirstForm`, `SecondForm`, `ThirdForm` and `FourthForm` quest sections and conditions using `Cmd_CA_GenerationCount` with thresholds **6, 13 and 21**, with `InIsTotal = true`. Other flags are checked in the same logic.

These numbers are confirmed arguments in the inspected Blueprint, **not a validated rule saying that Dantarg evolves after that many player-selected emperors or time skips**. First map each branch and its flags, then compare the active system quest section with Dantarg's observed form and location. Prefer reporting an observed form before forecasting the next evolution.

## Hiraga and Coppelia tracker

`BP_Sys_GenerationCountHiraga` records `EVT_HiragaGenerationCountStart`. The Hiraga NPC flow `BP_EF_SomonHiraga` reads this event's `Period`, reads current years, and contains the integer calculation:

```text
(current years - recorded event Period) / 32 + 3
```

The result is passed to `G01HistoryManagerAccessor:RecordGeneration` with enum value 1; the same flow reads `GetGenerationRecord(1)` and references a `CoppeliaCompleted` sequence associated with `Mq0140`.

This is a concrete lead for a Hiraga-specific counter. It does not yet establish the exact Coppelia availability threshold or every prerequisite. Validate the enum name, missing-event behavior, start trigger, quest Mq0140 conditions and what updates the stored record. Avoid displaying a stale history record as a live countdown.

## Later improvements

- Expand quest metadata coverage, with confidence/source notes and route-aware totals.
- Distinguish known failure conditions from unverified ones and show only applicable warnings.
- Validate more game/UE4SS versions and improve troubleshooting diagnostics.
- Consider an optional experimental repair tool only as a separate scope: JP editing first, paired battle counters second, and specific quest repairs last. A generic step skip can omit required flags and events. Editing is not part of this release.

## Evidence scope

Findings above come from local reflected type information and cooked Blueprint inspection of the tested Steam installation. No live reads of the new counters were performed for 1.0, and no new automatic reads were added. Extracted assets and raw object dumps are intentionally excluded from the repository.

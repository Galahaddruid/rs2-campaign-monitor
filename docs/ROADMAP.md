# Roadmap and generation research

Phase 2 adds read-only campaign telemetry. The following investigations remain open.

## High priority · Game startup crash with the monitor already open

The player reproduced the monitor-first startup crash again during v13 testing. The available log covers the successful game-first session. The cause and the role of auto-capture are unknown. Until investigated, start the game first and open the monitor after loading a save. Defer the restart test (R6) during normal play.

One hypothesis is that a UE4SS read runs before the save has initialized the game managers. The desktop monitor reads the log. Lua requests game data on F6 or while an auto-capture lease is active. First establish whether either request occurs before the crash.

In a separate troubleshooting session, preserve existing UE4SS logs and crash reports before relaunching. Compare game-first startup with monitor-first startup using the same mods and reader, initially with auto-capture off. Check log rotation, file sharing, capture lease timing and manager availability during loading. Only test automatic startup separately once manual startup is stable. Verify repeated clean starts and fresh captures without replaying old CSV entries.

## Next: generation and event-relative counters

Static inspection found `G01PeriodManagerAccessor:GetGenerationCount` with an integer **out parameter** named `OutGenerationCount`. The manager exposes the same operation, plus `ConvertYearsToGeneration` and `ConvertGenerationToYears`. `G01PeriodSaveInfo` contains `YearsCount` and `PreYearsCount`; `G01PeriodManager` also has `PrevGenerationCount`.

The reader retrieved 3 in year 1086 while the calendar estimate was 2. The meaning of this counter remains open. Compare the [live observations](TELEMETRY.md) with future successions and time jumps.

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

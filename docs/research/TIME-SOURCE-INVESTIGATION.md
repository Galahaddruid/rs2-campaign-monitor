# Time source investigation

[日本語](TIME-SOURCE-INVESTIGATION_ja.md)

- Investigation closed: 2026-12-05 (JST)
- Scope: RS2 Campaign Monitor fork / Phase 3
- Status: **Research complete; production implementation not started.**
- Environment: Windows x64, Steam edition of Romancing SaGa 2: Revenge of the Seven, UE4.27, UE4SS 3.0.1 and 4.0.0.

## 1. Purpose and decision

The feature is intended to improve observation of game progression and event-point changes, including correlation with OBS recordings. Add fractional seconds to the Monitor display and record actual capture intervals. This is not a precision-clock project or a scheduler rewrite.

| Item | Phase 3 decision |
| --- | --- |
| Absolute time | Use the existing UE4SS log timestamp |
| 4.0.0 display | Target centiseconds (`HH:mm:ss.ff`); retain millisecond or finer information internally where available |
| 3.0.1 display | Retain seconds; do not fabricate fractional digits |
| Actual interval | Measure successive capture starts with `os.clock()` in milliseconds |
| Log-output delay correction | Omit initially |
| Custom UTC calibration, FDateTime, extra DLLs | Defer; retain as future alternatives |
| Compatibility | Retain basic 3.0.1 functionality |
| OBS synchronization | Align a common reference point during analysis; extend only if demonstrated necessary |

The existing automatic capture collects and buffers data on the game thread, then emits it from an asynchronous loop. A log timestamp is therefore a log-generation time, not necessarily the capture-start time. Document this distinction. Final field names, schema compatibility details, and GUI refresh frequency remain implementation decisions.

## 2. Evaluated candidates

| Candidate | Time type | Evidence and disposition |
| --- | --- | --- |
| `os.time()` | Absolute, whole seconds | Confirmed usable; legacy fallback candidate |
| `os.clock()` | Elapsed time in the tested Windows environment | Observed 1 ms steps in both UE4SS versions; selected |
| `UGameplayStatics::GetAccurateRealTime()` | Application elapsed time | Reflected function with int32/float out parameters confirmed; call not tested. Legacy out-parameter concerns |
| `GetRealTimeSeconds()` | World-relative real time | Present in RS2; world dependency and float in UE4.27; low priority |
| `GetPlatformTime_Seconds()` | Platform elapsed time | Not found in the searched RS2 ObjectDump; availability not established |
| `UKismetMathLibrary::UtcNow()` / `Now()` | FDateTime | Ordinary UtcNow call in 4.0.0 showed a data-transfer problem; Now has the same return type |
| `RegisterCustomProperty()` | Access to FDateTime internals | 4.0.0 supports UScriptStruct; Ticks access remains untested |
| UE4SS standard log | Absolute log-generation time | Seconds in 3.0.1; seven fractional digits observed in 4.0.0; selected |
| `os.time()` + `os.clock()` | Estimated UTC | Calibration and recalibration tested in both versions; deferred |
| LuaSocket `socket.gettime()` | Fractional absolute time | Candidate only; native module and Lua ABI compatibility required |
| Windows API / small DLL | Absolute and elapsed time | Candidate only: GetSystemTimePreciseAsFileTime / QueryPerformanceCounter; packaging and maintenance overhead |

RS2-specific `CustomizableTrackHelperFuncLib:GetCurrentTimeEd` and `GetCurrentLocalTimeEd` have no arguments, return int32, and shared a native function address. Editor stubs are a plausible but unverified explanation. No general high-resolution absolute-time function was identified in the searched game reflection data.

## 3. Measurements

### 3.1 Elapsed clock and capture scheduling (RS2ClockProbe v4)

100,000 `os.clock()` reads, followed by 31 samples (30 intervals) for each target interval, using `LoopAsync(100)` and `ExecuteInGameThread`. No production game-state discovery or capture workload was included.

| Metric | 3.0.1 | 4.0.0 |
| --- | ---: | ---: |
| Positive changes | 11 | 7 |
| Min / max positive step | 1 / 1 ms | 1 / 1 ms |
| Backward changes | 0 | 0 |
| 100 ms target min / max / mean (ms) | 100 / 106 / 102.567 | 98 / 108 / 102.133 |
| 100 ms target mean excess | 2.567% | 2.133% |
| 500 ms target min / max / mean (ms) | 503 / 517 / 509.700 | 502 / 523 / 509.467 |
| 500 ms target mean excess | 1.940% | 1.893% |

The 3.0.1 raw log covers 2026-12-04 23:12:36–55 UTC (12-05 08:12:36–55 JST). The 4.0.0 values come from earlier investigation records. Observed 1 ms steps describe effective resolution, not absolute accuracy or a guarantee for other systems. Scheduling delays contribute to mean interval excess and must not be conflated with clock error.

### 3.2 UTC calibration (v5)

Bracket `os.time()` second transitions using `os.clock()`; estimate an offset between the UNIX millisecond boundary and the elapsed clock. `LoopAsync(1)` actually polled at approximately 5–6 ms intervals. Ten boundaries, 15-second timeout.

| Environment | Observations (earlier investigation records) |
| --- | --- |
| 4.0.0 | Boundary width 6–7 ms, mean 6.1 ms; midpoint spread 2 ms; intersection width 4 ms |
| 3.0.1, three runs in one process | Boundary width 5–6 ms; per-run mean 5.8 / 5.4 / 5.6 ms; midpoint spreads 6 / 4.5 / 4.5 ms |
| 3.0.1, longer comparison | Intersection midpoint changed by +50.5 ms over approximately 1039 s (48.6 ppm) |

These are calibration-estimate characteristics. They do not distinguish OS clock adjustment from intrinsic elapsed-clock drift.

### 3.3 Periodic recalibration (v6)

180 seconds; ten second boundaries every 30 seconds. Intersect the boundary ranges with a provisional ±1 ms margin and update the offset using the midpoint. Compare a fixed initial offset with the recalibrated offset.

| Calibration | 3.0.1 correction / width (ms) | 4.0.0 correction / width (ms) |
| --- | ---: | ---: |
| 1 | 0 / 2 | 0 / 4 |
| 2 | +2 / 4 | +1.5 / 3 |
| 3 | +3.5 / 3 | +2.5 / 3 |
| 4 | +5 / 4 | +3.5 / 5 |
| 5 | +8 / 4 | +5.5 / 3 |
| 6 | +10 / 4 | +6.5 / 3 |
| Accepted / rejected | 6 / 0 | 6 / 0 |
| Mean width | 3.5 | 3.5 |
| Mean relative drift rate (~150 s) | 66.7 ppm | 43.3 ppm |

3.0.1 log: 2026-12-05 03:48:03–03:51:03 UTC (12:48:03–12:51:03 JST); initial offset 1796430274331.0 ms, final offset 1796430274341.0 ms. Earlier 4.0.0 record: 09:09:44–09:12:44 JST; initial-to-final change +6.5 ms. Earlier analysis reported a maximum observed deviation of approximately 1.605 ms between recalibrated time and the outer 4.0.0 log timestamp. This comparison includes output latency and rounding; it is not independent accuracy validation. The seconds-only 3.0.1 log cannot establish equivalent fractional accuracy.

## 4. Source findings

Line numbers refer to the supplied source archives for the respective versions. Key locations below were checked again when preparing this record on 2026-12-05.

| File | 3.0.1 | 4.0.0 | Finding |
| --- | --- | --- | --- |
| `deps/first/LuaRaw/src/loslib.c` | 186–189 | 188–191 | Exposes `clock() / CLOCKS_PER_SEC` as a Lua number |
| `UE4SS/src/LuaType/LuaUObject.cpp` | 179–201, 236–282 | 230–252, 288–301 | 4.0.0 adds stack discard for non-struct out parameters and registry reference cleanup |
| Same | 503–678 (enumeration 527,580) | 572–652, 662–749 (643–646,738–741) | 3.0.1 enumerates reflected fields; 4.0.0 also processes custom properties during struct conversion |
| `UE4SS/src/LuaType/LuaCustomProperty.cpp` | 46–51 | 46–59 | 4.0.0 adds a branch handling UStruct itself |
| `UE4SS/src/Mod/LuaMod.cpp` | 787,1582,1767 | 876,2027,2212 | Both expose Int64Property and registration; registration still specifies UClass* |
| `deps/first/LuaMadeSimple/src/LuaMadeSimple.cpp` | 593 onward | 817–820 | Passes int64_t as a Lua integer |
| `UE4SS/src/Mod/LuaMod.cpp` | 4353,4379 | 7299,7329 | Uses steady_clock and resets the reference after callback execution; delays can accumulate |
| `assets/Changelog.md` | — | 262 | Documents UScriptStruct custom property support via PR #1036 |

On the Windows/MSVC CRT used here, `clock()` measures elapsed wall time since CRT initialization. With `CLOCKS_PER_SEC=1000` and signed 32-bit `clock_t`, the representable duration is about 24.86 days; overflow can yield -1. Treat invalid or backward values as unavailable intervals. Do not generalize this behavior to Lua on POSIX or other CRT implementations.

The legacy out-parameter issue is a source-level concern, not an observed memory leak or runtime failure in `GetAccurateRealTime()`.

### FDateTime problem and deferred alternative

The initial 4.0.0 runtime test returned a Lua table from `UtcNow()`; passing it to date getters produced a date equivalent to year 1, January 1. The RS2 ObjectDump did not expose DateTime's internal reflected fields. Loss of Ticks during struct conversion is consistent with the source, but the underlying memory was not inspected directly.

Untested candidate using the new 4.0.0 feature:

```lua
RegisterCustomProperty({
    Name = "RS2ClockTicks",
    Type = PropertyTypes.Int64Property,
    BelongsToClass = "/Script/CoreUObject.DateTime",
    OffsetInternal = 0x0
})

local lib = StaticFindObject("/Script/Engine.Default__KismetMathLibrary")
local dt = lib:UtcNow()
local ms = (dt.RS2ClockTicks - 621355968000000000) // 10000
```

This is not validated code. It assumes FDateTime stores an int64 count of 100 ns ticks since year 1 in its first eight bytes. It depends on the ABI layout rather than a fixed absolute address, so ASLR is not the issue; changes to layout or type are. The archives omit the Unreal submodule contents, leaving `StaticFindObject<UClass*>` type checking unverified. UScriptStruct support in 4.0.0 is confirmed in source and changelog, but this particular registration, layout, and timestamp accuracy in RS2 remain untested. Lua `pcall` cannot contain native crashes. If revisited, register once on the game thread and validate type and plausible time. The stock 3.0.1 struct conversion lacks this feature.

## 5. Future OBS synchronization and revisit criteria

A fixed offset can be corrected at a common reference point. Variable capture, log-output, and GUI refresh delays, long-duration drift, and video frame spacing require separate consideration. The current GUI polls the latest capture every 500 ms and may not display intermediate 100 ms samples. Do not confuse all log samples with samples visible on screen. At 60 fps the frame interval is approximately 16.67 ms.

| Level | Revisit trigger | Method |
| --- | --- | --- |
| 1 (selected) | Ordinary game progression can be correlated | Standard log timestamps, measured intervals, reference-point alignment |
| 2 | Variable output delay impairs event identification | Record os.clock difference from capture start to just before output and subtract in Monitor, or evaluate a capture-start marker |
| 3 | Capture-start absolute time becomes necessary | Evaluate the untested FDateTime approach or reuse v6 calibration |
| 4 | Accuracy relative to an external reference is required | Windows precise clock APIs, a shared OBS timebase, request/response error bounds |

Deferred external comparison design: let T0 be PowerShell UTC just before publishing a request, TL the Lua timestamp sampled during handling, and T1 UTC just after reading the response. Assuming no discontinuous system-clock change, the error is bounded by `[TL - T1, TL - T0]`. For an illustrative ±10 ms target, the entire range must lie within the tolerance. This checks the local Windows system clock, not absolute accuracy against an external time standard. Neither the proposed v7 external comparison nor the proposed FDateTime test was run.

## 6. Proposed implementation acceptance criteria

- Parse fractional log timestamps in 4.0.0 and preserve whole-second display and existing log compatibility in 3.0.1. Follow existing UTC/local-time compatibility handling.
- Record differences between starts of consecutive automatic captures in the same series. Do not carry previous values across initialization, restart, setting changes, failure or clock anomalies; keep manual captures separate.
- Clock failures must not invalidate game-state capture. Mark unavailable intervals explicitly rather than fabricating 0 ms.
- Avoid unnecessary changes to buffering or scheduling. Regression-test normal gameplay, parsing and GUI with both UE4SS versions.
- Correlate event changes in an OBS recording using a common reference point. Revisit synchronization only if fixed-offset correction leaves a practical problem.

Absolute-time guarantees, extended production runtime, clock jumps and load tests remain unverified. These criteria are proposals, not completed tests.

## 7. Evidence and retention

SHA-256 of the supplied source ZIPs (recomputed while documenting):

- `RE-UE4SS-3.0.1-SourceCode.zip`: `3c59c5e0d83a65130370e8c4ba9808d0a9ab77659a0eada58c3204d8affdc78f`
- `RE-UE4SS-4.0.0-SourceCode.zip`: `789b80084efbe3f37071e52a028688ba1e1021154fbb005340e3c67a71913789`

Primary evidence reviewed: `貼り付けたテキスト（1）(20261204-231407).txt` (3.0.1 v4), `貼り付けたテキスト（1）(20261205-041436).txt` (ObjectDump excerpts), and the 3.0.1 v6 log pasted directly into the conversation. Remaining v1/v3/v4/v5/v6 observations derive from earlier conversation records; not all raw logs were recovered again during documentation.

Retain RS2ClockProbe revisions, backups, logs, and switching/sync tools in the existing external `rs2-ue4ss-validation` environment. Verify local retention separately; do not assume every historical revision or raw log is still present. Keep experimental code and large ObjectDumps out of the production repository. This documentation does not modify production code, create a Git commit, or run new game tests.

References (version-pinned source and earlier research references):

- [UE4SS 3.0.1](https://github.com/UE4SS-RE/RE-UE4SS/tree/v3.0.1)
- [UE4SS 4.0.0](https://github.com/UE4SS-RE/RE-UE4SS/tree/v4.0.0)
- [UE4SS PR #1036](https://github.com/UE4SS-RE/RE-UE4SS/pull/1036)
- [Microsoft CRT clock](https://learn.microsoft.com/en-us/cpp/c-runtime-library/reference/clock)
- [Microsoft GetSystemTimePreciseAsFileTime](https://learn.microsoft.com/en-us/windows/win32/api/sysinfoapi/nf-sysinfoapi-getsystemtimepreciseasfiletime)
- [Microsoft QueryPerformanceCounter](https://learn.microsoft.com/en-us/windows/win32/api/profileapi/nf-profileapi-queryperformancecounter)

External links were not all rechecked during documentation.

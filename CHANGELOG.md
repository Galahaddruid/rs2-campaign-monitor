# Changelog

**English** | [日本語](CHANGELOG_ja.md)

## 1.1.1

### Changed

- Migrate the target framework from .NET 9 to .NET 11.
- Use a supported .NET runtime for self-contained Windows x64 builds.
- Update SDK requirements and document the .NET 11 hardware and operating system requirements.
- Retain the Windows Forms interface, Lua reader and snapshot schema version 2 without functional changes.
- Separate the UE4SS entry point from the Lua capture implementation.
- Standardize Lua module filenames and preserve shared path resolution and dynamic diagnostic exporter loading.
- Standardize Japanese Markdown documentation filenames using the `_ja.md` suffix.

### Validation

- Build and automated regression tests passed using .NET SDK 11.0.100 and runtime 11.0.0.
- Verified existing UE4SS 3.0.1 and 4.0.0 log handling.
- Completed reported live regression checks with UE4SS 3.0.1 and 4.0.0.
- Passed targeted live regression checks after the Lua module refactoring with UE4SS 4.0.0 and compatibility smoke tests with UE4SS 3.0.1.
- Verified Lua initialization, capture output and completion of both diagnostic exports using the corresponding UE4SS logs.

### Compatibility

- Windows x64 builds require x86-64-v2 instruction set support.
- Existing timing limitations and UE4SS compatibility restrictions remain applicable.

### Known limitations

- The optional F7 diagnostic exporter may report an error when a class default object cannot be obtained. This behavior was also observed before the Lua module refactoring. Export completion does not guarantee that all investigation data is available.

## 1.1.0

### Added

- Fractional timestamp display with two fractional digits for UE4SS logs containing fractional seconds.
- Millisecond-resolution timestamp preservation in the snapshot model.
- Measurement of elapsed time between consecutive automatic capture starts using Lua's `os.clock()`.
- Measured capture interval display, independently of the requested capture interval.
- Regression tests for timestamp preservation, measured intervals, legacy compatibility and monitor display.
- Japanese documentation and bilingual contribution guidelines.
- Technical documentation of the time-source investigation and deferred timing approaches.

### Changed

- Retain whole-second timestamp display for logs without fractional timestamps.
- Extend snapshot schema version 2 with optional timestamp and measured interval fields while preserving backward compatibility.
- Document the distinction between capture start time, log output time and GUI refresh timing.

### Validation

- Passed automated regression tests and live tests with UE4SS 3.0.1 and 4.0.0.
- Verified measured intervals during automatic capture, interval changes, and capture restart.
- Verified correlation between monitor output, UE4SS logs and OBS recordings.
- Verified recovery after loading a different save.

### Known limitations

- UE4SS 3.0.1 log timestamps retain whole-second resolution.
- Displayed log timestamps do not necessarily represent the actual capture start time.
- Automatic capture scheduling remains approximate.
- The monitor polls the latest capture every 500 ms and may not display intermediate captures.
- No independent clock calibration or log-output delay compensation is applied.
- Long-duration timing stability and absolute timestamp accuracy have not been independently verified.

## 1.0.0-compat.1

First compatibility update of the Lilychic fork, based on the upstream 1.0 release.

### Added

- Support for the UE4SS 4.0.0 installation layout alongside the legacy UE4SS 3.0.1 layout.
- Monitor version identification in the window title.
- Monitor version, Git revision and build working-tree state in technical details.
- UE4SS version and log timezone detection and display.
- Regression tests for installation layouts, log formats and timezone handling.

### Fixed

- Resolve reader and capture-control paths for both UE4SS installation layouts.
- Accept UE4SS log timestamps containing fractional seconds.
- Interpret log timestamps using declared timezone metadata while preserving legacy UTC handling.
- Report unsupported timezone identifiers and invalid or ambiguous timestamps.
- Report reader errors during automatic capture.

### Changed

- Read bounded log headers in addition to the existing bounded log tail.
- Update installation, compatibility and troubleshooting documentation.
- Retain the existing .NET 9 target framework while allowing builds with the tested .NET 10 SDK.

### Known limitations

- Capture timestamps are still stored and displayed with second-level resolution.
- Automatic capture timing remains approximate.
- GUI refresh timing is independent of the requested capture interval.
- Other UE4SS versions and custom installation layouts are not verified.

## 1.0.0

- Read-only Windows companion with period battles, current Jump Points and tracked quest metadata.
- Optional automatic capture with reduced lookup work and buffered logging, tested in-game by the author.
- Configurable game folder with startup validation and a setup screen.
- English interface, collapsible technical details and a separate UE4SS Lua reader.
- Generation-count research is documented for future versions; no campaign editing is included.

# Changelog

**English** | [日本語](CHANGELOG.ja.md)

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

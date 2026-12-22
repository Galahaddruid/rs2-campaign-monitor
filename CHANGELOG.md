# Changelog

## Unreleased — Phase 2 · Extended campaign telemetry

- Display the imperial calendar and estimated NPC timeline separately from the internal generation count.
- Show battle outcomes, difficulty-adjusted Enemy Strength, progress and equivalent victories to the next level.
- Export optional local CSV history with raw levels and quest status. Preserve repeated manual captures and skip unchanged automatic samples.
- Use buffered output and cached lookups for F6 and automatic captures in reader v13. The first capture can still pause briefly.
- Clear stale quest details when tracking ends, retry missing titles and resume reading after game log replacement.
- Known issue — launching the game with the monitor open may cause a crash. Load a save before starting the monitor.

## 1.0.0

- Read-only Windows companion with period battles, current Jump Points and tracked quest metadata.
- Optional automatic capture with reduced lookup work and buffered logging, tested in-game by the author.
- Configurable game folder with startup validation and a setup screen.
- English interface, collapsible technical details and a separate UE4SS Lua reader.
- Generation-count research is documented for future versions; no campaign editing is included.

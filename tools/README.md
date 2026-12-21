# Development tools

Run these optional checks from the repository root. The installed monitor needs neither Python nor Node.js.

## Check the Lua reader

Use Python with Lupa in a virtual environment. The test simulates UE4SS and checks caching, quest changes, invalid objects, capture expiry and logging. Live game testing is still needed for native behavior.

```powershell
python -m venv artifacts/venv
artifacts/venv/Scripts/python.exe -m pip install lupa==2.8
artifacts/venv/Scripts/python.exe tools/tests/test-auto-probe.py
```

## Rebuild quest metadata

Use Node.js 20 or later. Provide a private research directory containing the following exports.

- `extracted-rs2-mainquests-cfg/` with text control flow graphs named `BP_<quest ID>.txt`
- `extracted-rs2-tables/DT_EventTriggerInfoTable.json`
- `extracted-rs2-section-json/` with available section tables named `<quest ID>.json`

Keep raw exports outside version control. The generator applies the Dantarg and Cumberland corrections in `quests/quest-event-overrides.json` and writes only runtime fields. Missing section tables leave the associated step lists empty. Review branching quests manually before replacing the shipped index.

```powershell
New-Item -ItemType Directory -Force artifacts | Out-Null
node tools/quests/build-quest-event-index.mjs D:/Research/RS2 artifacts/index.json
git diff --no-index --ignore-space-at-eol src/RS2Monitor/quest-event-index.json artifacts/index.json
```

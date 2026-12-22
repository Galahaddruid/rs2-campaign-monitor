# Phase 2 in-game checklist · reader v13

Start the game first, load the current save and then open the monitor. No replay of A New Era or Cumberland is required. See [previous observations and installation](TELEMETRY.md). Keep a separate save before irreversible events.

## Phase 2 validation record

- [x] **R1 · Manual capture.** Open the monitor after loading a save. Confirm `[RS2Probe] READY v13` in UE4SS.log. Enable **CSV history**, leave auto-capture off and track a quest. Press F6 twice in the field. Compare the first and second pauses with the roughly one-second pause reported on v12. Check that neither block contains QuestColumnValue. Use **Open logs folder** to verify two new manual rows even if identical. Check the year against the menu and battles against Imperial Standing.
- [x] **R2 · Enemy force.** Expand **Technical details**. Compare current level points, next level points and maximum with the log and the CSV columns `CurrentLevelEnemyForcePoint`, `NextLevelEnemyForcePoint` and `MaxEnemyForcePoint`. Record any missing reading for investigation. Zero should remain zero and unavailable values should be blank in CSV.
- [x] **R2b · Difficulty and bounds.** After restarting the game, press F6 with CSV history enabled. Compare GameDifficultyType, MinEnemyForceLevel and MaxEnemyForceLevel in the log and CSV against the selected difficulty and Imperial Standing. On Expert, check for raw difficulty 3 and internal bounds 1–16.
- [x] **R3 · Quest cleared.** Stop tracking if possible, or capture when a quest ends without a replacement. Press F6. Expect “No tracked quest”, no previous JP or failure details, empty QuestName, QuestId, QuestStep and QuestStepIndex, and QuestStatus = no-tracked-quest. A previous ID may remain in Technical details only.
- [x] **R4 · Quest restored.** Track a different quest, press F6, change maps and capture again after loading. Check the title and step against the journal. If localization is temporarily unavailable, repeat F6 once the journal loads. No missing-string placeholder or previous quest title should appear.
- [x] **R5 · Automatic capture.** Enable 500 ms sampling. Stand still for 10 seconds, then win one battle. Check for stutters and confirm unchanged automatic samples do not duplicate CSV rows. Press F6 twice to confirm manual rows are still retained. Disable auto-capture.
- [ ] **R6 · Deferred.** Monitor-first startup has been reported to crash the game. See the [startup investigation](ROADMAP.md). Skip this check during normal play.

The full R5 battle run used v12. The v13 retest covered automatic sampling, repeated F6 and quest changes. The player reported a brief pause on the first capture only. R6 remains deferred.

## Enemy Strength display

Compare the displayed level with Imperial Standing. For the Expert capture after Cyfreet, expect 21 / 32, 1755 / 2100 points, 31% progress from 1600, 345 points remaining and 69 equivalent victories. Check that Technical details retains level 5 and bounds 1–16. At maximum level expect a full bar without a next-level estimate.

## T7 · Event points and enemy force (observed after Cyfreet)

1. Capture before the decisive fight or dialogue. Record the quest, step and route.
2. Capture after the fight and before reporting back, then after the dialogue or cutscene. If events chain automatically, mark the interval as combined.
3. Compare JP, victories, EnemyStrengthPoints and year at each checkpoint. Calculate `change in force points − 5 × change in victories` as an exploratory check. Record any residual without attributing it to JP from a single sample. If the period reset, a simple JP difference cannot measure the reward.

## T8 · Enemy level change (4 to 5 observed, exact threshold pending)

Capture before and after ordinary victories near a suspected level change. Keep the last sample at the old level and the first at the new level. Compare EnemyLevel with Imperial Standing and record EnemyStrengthPoints plus all three R2 fields. Note difficulty and concurrent events. Check which values reset, increase or stay fixed before treating any as thresholds.

## T9 · Next succession or time jump (optional)

Capture before the event and after control returns. Record emperor, year, GenerationCount, estimated NPC generation, JP and period battles. Compare a succession without elapsed years with a time jump if both occur naturally. Revisit Hiraga in Somon. The baseline was Hiraga V in 1086, internal count 3 and estimated index 2. The next proposed boundary is 1096. A jump spanning several boundaries cannot establish the exact year of a change.

If an ordinary defeat permits continued play, record both sides before reloading. Keep scripted losses separate. Skip if the game goes straight to game over.

## Evidence to keep

For each test record the ID, action, CSV timestamps, visible game values and any discrepancy. Keep the session CSV and copy relevant F6 blocks from UE4SS.log before restarting. Mark unavailable scenarios as pending. Investigate missing getters, stale data or freezes before committing. T7–T9 test interpretations and can continue during normal play.

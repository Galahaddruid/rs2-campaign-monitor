# Phase 2 telemetry validation

## Evidence and interpretation

### T1 live baseline

Two manual captures in the same second produced two identical CSV rows matching both UE4SS blocks. The menu confirmed year 1086. A New Era (Mq0085, PartyOrganization, index 1) had 0 period battles and 0 JP. This baseline predates the three v11 enemy force getters.

- The derived NPC index was 2, with 10 years to the proposed 1096 boundary. GetGenerationCount returned 3. A one-based index and the third emperor both fit this observation. Compare saves with different succession histories before assigning a meaning.
- The 76 battles include a gap of 2 relative to 74 wins, 0 escapes and 0 losses. Track deltas without assigning the gap to a specific outcome.
- EnemyForcePoint was 1220 and EnemyForceLevel was 4. Compare before and after an ordinary victory without a quest event to test the proposed five-point increment.

The player reports two special outcomes before T1, Leon vs Kzinssie and Gerard vs Dantarg. These could account for the gap. No paired captures isolate either encounter. A zero loss counter cannot establish an undefeated run.

Another hypothesis counts transitions from Leon (0) through Gerard (1), golden-armored Gerard (2) and Orion (3). Compare saves on either side of Gerard's reported one-year transition with no 32-year boundary crossing.

### T2 ordinary victory

Two captures per side agreed with the UE4SS log. A New Era stayed at QuestPostOrder (index 5). Total battles rose from 76 to 77, period battles from 0 to 1, wins from 74 to 75 and EnemyForcePoint from 1220 to 1225. Year 1086, GenerationCount 3, enemy level 4, JP 0, escapes 0 and losses 0 stayed fixed. Force points minus five times wins remained 850. An escape can help distinguish participation from victory as the trigger.

### T3 ordinary escape

Both manual rows matched the UE4SS readings. Total battles went from 77 to 78, period battles and modulo from 1 to 2, and escapes from 0 to 1. Wins stayed at 75, losses and JP at 0, EnemyForcePoint at 1225 and EnemyForceLevel at 4. The year, GenerationCount and quest step were unchanged. This escape advanced the battle remainder without increasing enemy force. T2 and T3 support a victory-based increment in this save.

### T4 reload before both battles

Both manual CSV samples matched the pre-T2 checkpoint. The UE4SS log confirmed the return from 78 to 76 total battles, 2 to 0 period battles, 75 to 74 wins, 1 to 0 escapes and 1225 to 1220 enemy force points. JP stayed at 0, year at 1086 and GenerationCount at 3. The CSV retained the decreases in the same session. A New Era was at QuestPostOrder (index 5), further along than PartyOrganization (index 1) in T1.

### Hiraga observation before Cumberland

The player spoke to **Hiraga V** in Somon after T4. The latest preceding capture was in Avalon Underground, with imperial year 1086, derived NPC index 2 and internal GenerationCount 3. No capture accompanied the conversation itself.

This fits both NPC index + 3 and GenerationCount + 2. The [Hiraga event calculation](ROADMAP.md#hiraga-and-coppelia-tracker) uses a trigger year that has yet to be measured. On subsequent visits, record the numeral and take F6 in Somon alongside the dialogue, especially around year 1096, the next proposed global NPC boundary.

### T6 Cumberland before the royal audience

Two manual samples in Douglas agreed with UE4SS. The saved target changed from A Looming Threat in Avalon Underground to A Problem of Succession (Mq0700, KingAudience, index 2). Before speaking to the king, the game already reported this step. No measured counters changed between locations. Year 1086, GenerationCount 3, 76 total battles, 74 wins, 0 escapes, 0 losses, 0 period battles, 0 JP, 1220 enemy force points and level 4 form the baseline. The catalog assigns 8 JP to the continuation, pending live validation.

After the royal audience in Douglas, both manual samples showed Mq0700 advancing from KingAudience (2) to GoSeeHollyOrder (3). UE4SS and CSV agreed. All measured counters stayed at baseline, including 0 JP and 1220 enemy force points.

In Forfer, the player saw Agatha instead of Sophia. The two samples still showed GoSeeHollyOrder (3) and unchanged counters. The log does not identify the NPC. At year 1086, derived index 2 and GenerationCount 3, this is a roster observation only. The Mq0700 graph references Mq0700_MeetHollyOrderF and separate FirstTimeFlagHollyOrderM/F flags. Check the step after meeting the other order member. A stable step alone cannot rule out changes to individual flags.

After the player met Peter instead of Georg at NelakCastle, both samples showed KingAudienceAgain (4). All counters remained unchanged. The transition after Agatha then Peter is consistent with a shared objective. The reverse order remains untested.

The player traveled directly to Douglas while the Cumberland and Corsair events were pending at the throne. Both Crusaders were the second roster members in this route. Their names come from the player. To isolate the effect of entry route, compare a throne start from the same pre-Douglas save, holding year, emperor and visit order constant.

After the optional conversation with Thomas in Douglas, both samples still showed KingAudienceAgain (4), QuestNextSection -2, 0 JP and 1220 enemy force points. All other counters matched the Peter checkpoint. The graph mentions Mq0700_FindToma and Mq0700_NoEscapeToma. Neither flag was sampled, and their names alone do not link them to this conversation. A pre-conversation save is available for comparison after the second audience.

After the second royal audience, both Douglas samples showed SearchToma (7), up from KingAudienceAgain (4). The graph lists SuccessionThrone and SelectToma between those names. The captures do not establish which intermediate sections ran. QuestNextSection remained -2 and all measured counters stayed unchanged (0 JP, 1220 enemy force points).

The player declined to name a successor (option 4). In the Mq0700 graph, the succession event checks Toma and NoToma endings (blocks 18900 and 19098). The NoToma condition is paired with SearchToma (19238). SelectToma sets Mq0700_NoEscapeToma to true (18567). The mapping from dialogue options to endings still needs a controlled replay choosing Thomas after repeating the optional conversation.

On replay from the same save, the player repeated the optional conversation and chose Thomas (option 3). Both captures showed SearchToma (7), exactly as after declining. All counters matched, including 0 JP and 1220 enemy force points. This rules out using the post-audience step to distinguish these choices. A transient SelectToma or a difference in flags remains possible. The second sample returned <MISSING STRING TABLE ENTRY> for the title while the first resolved it correctly. The quest ID and step remained stable.

After finding Thomas in Douglas, the player chose “Send out an ambassador of peace.” Both samples moved from SearchToma (7) to MeetHolyOrderM (9). The localized title resolved again. JP remained 0, enemy force 1220 and other counters unchanged.

The player reported that “Return to Avalon to assemble troops.” gives Thomas another chance to propose peace. Continuing to Avalon after that appeal and choosing “This doesn't concern me. I'm leaving.” directly produced the same observed outcome. The direct departure skipped the appeal.

Both routes yielded two samples each in Avalon tracking The Fall of Cumberland (Mq0720, GoCheckDouglas, index 1). Both logs also listed Mq0720-7 among tracked IDs. All CSV fields except timestamps matched, including year 1086, GenerationCount 3, JP 0 and enemy force 1220. Unobserved flags may still differ.

Both departures match the Mq0700 graph's NoPeace outcome (21146). Block 22148 sends the player to Avalon:Palace2F_Throne, ends the quest with EQuestEndType value 3 (FailureAndSectionWorkEnd) and orders Mq0720. The Georg event's PeaceTalks condition (22534) leads to MonsterTunnel (23500).

### T6 peaceful route checkpoints

C01 reproduced MeetHolyOrderM (9). The player experienced the Agatha and Peter meeting as a single sequence (C02/C03). Automatic samples recorded MonsterTunnel (12) and then DefeatTunnelBoss (13) three seconds later. The combined manual sample confirmed step 13 before the tunnel, with 74 victories, 0 period battles, 0 JP and 1220 enemy force points.

C04 inside the tunnel before the boss (Rampart). Three successive wins raised enemy force from 1220 to 1225, 1230 and 1235. The manual sample confirmed 79 total battles, 3 period battles, 77 wins, 0 JP, level 4 and DefeatTunnelBoss (13). No additional force gain was observed.

C05–C06 tunnel boss. One more win after C04 put the pre-boss sample at 80 battles, 4 period battles, 78 wins and 1240 enemy force points. The first automatic victory sample showed 81 battles, 5 period battles, 79 wins and 1245 points while still at DefeatTunnelBoss (13). Three seconds later the reader observed SortiePreparation (16) with no additional change. Both subsequent manual samples confirmed 0 JP, level 4 and 1245 points.

C07 at Nerak Castle (NelakCastle). After reporting the tunnel closure, the automatic sample and F6 confirmed DouglasSortie (17), up from SortiePreparation (16). All counters stayed unchanged, including 0 JP, 1245 enemy force points, 79 wins and 5 period battles.

C08 in Douglas before the Spriggan. Arrival advanced DouglasSortie (17) to WeakDefense (18) before combat. Automatic and manual samples agreed on 81 battles, 5 period battles, 79 wins, 0 JP, 1245 enemy force points and level 4.

C09 after defeating the Spriggan in Douglas. The victory raised battles to 82, period battles to 6, wins to 80 and enemy force points to 1250 (+5). Both the automatic sample and F6 37 seconds later still showed WeakDefense (18), 0 JP and enemy level 4.

C10 on entering Douglas Castle before fighting any monsters inside. Automatic capture and F6 six seconds later showed CaptiveToma (19). All counters matched C09, including 6 period battles, 80 victories, 1250 enemy force points and 0 JP. The transition occurred after the Spriggan victory and before the next battle.

C11 after finding Thomas. Three wins raised enemy force from 1250 to 1265 in five-point increments while CaptiveToma (19) was active. The next observed step was CollectKey (21), with 85 battles, 9 period battles, 83 wins and 0 JP. No sample captured CollectKeyRangeIcon (20). The step change itself added no observed points.

C12 immediately before collecting the key. Four more wins increased enemy force from 1265 to 1285 in five-point increments. F6 confirmed CollectKey (21), 89 total battles, 13 period battles, 87 wins, 0 JP and enemy level 4.

C13 after collecting the key, before freeing Thomas. The automatic sample and F6 four seconds later confirmed TomaRescue (22). Only the step and index changed from C12. JP stayed at 0 and enemy force at 1285. Whether leaving Cumberland at this point still triggers Mq0720 remains untested.

After the rescue, automatic and manual captures showed Mq0700 at QuestPostOrder (24) with all C13 counters unchanged. The manual log retained QuestLastTargetId Mq0700 but emitted no QuestTrackedId. The reader displayed the last saved target. The graph maps Rescue to ReunionThreeBrothers (15268) and its end to ordering Mq0710 and closing Mq0700 with SuccessAndSectionWorkEnd (27422–27506). Neither the intermediate step nor the next tracked ID was directly observed. This run did not test leaving Douglas before the rescue.

### T6 return to Avalon with the key

Reloading restored TomaRescue (22) from QuestPostOrder (24). F6 in Avalon still showed Mq0700 in both QuestTrackedId and QuestLastTargetId, with 0 JP, 1285 force points and unchanged C13 counters. The sampled maps showed Douglas and Avalon. This trip did not trigger failure.

In the Mq0700 graph, TomaRescue (15392) still reaches the Rampart_E and Rampart_W event checks for ForceGo (3422). Their action block (3678) ends the quest with value 3 and orders Mq0720. CollectKey (15427) has corresponding blocks 3874 and 4130. Whether the gate events remain accessible during these stages is unknown.

### T6 gate crossing baseline

The pre-crossing F6 at Rampart showed Mq0700 tracked at SortiePreparation (16), the stage previously seen after the tunnel boss. This is a separate run with 79 total battles, 3 period battles, 77 wins, 1235 force points, level 4 and 0 JP. It does not test DefeatTunnelBoss (13).

After the reported gate crossing toward the Steppe, F6 still showed the same Rampart actor. Mq0700 changed from SortiePreparation (16) to QuestPostOrder (24) and remained only as QuestLastTargetId. No QuestTrackedId was emitted. Counters were unchanged. The stage's ForceGo branch (4941, 5186) ends Mq0700 with failure code 3 and orders Mq0720. This supports failure, but the capture cannot establish whether Mq0720 is active or visible. The successful rescue also produced QuestPostOrder.

Back in Avalon before using the throne, the same last target remained at QuestPostOrder (24), with no tracked ID. Mq0720 was not observed as tracked. All counters matched the gate capture. Check the journal separately for active but untracked quests.

After sitting on the throne, F6 showed The Fall of Cumberland (Mq0720, GoCheckDouglas, index 1) with Mq0720 and Mq0720-7 tracked. This matches the earlier dialogue departures. All counters remained unchanged. The captures establish when tracking appeared, but cannot date internal quest activation.

### T6 investigation paused

SortiePreparation (16) is the latest confirmed stage for triggering the alternate route by crossing the wall. The player hypothesizes that once the Crusaders invade Douglas and Cyfreet flees, he can no longer execute Thomas and seize power. The exact cutoff remains unknown. The return to Avalon at TomaRescue (22) did not establish what happens at the gate itself. The pre-rescue save was overwritten.

### T7 · Before Cyfreet

The 2026-12-22 07:51:04 UTC manual CSV row matched the v11 log for The Fall of Cumberland (Mq0720, DefeatCyfreet, index 16). Year 1086, internal generation 3, period battles 56 (remainder 8), total battles 132, wins 130, escapes and losses 0. Current JP was 0 and the log showed 21 cumulative JP. Enemy force was 1500 at level 4. Current, next and maximum readings were 1100, 1600 and 7100.

Since 07:29:03 UTC at the same step, 23 wins added 115 force points with no JP change. With one additional victory, the five-point hypothesis predicts 1505 before any event contribution. Compare the next capture against this baseline and check for a period reset.

### T7 and T8 · After Cyfreet and the throne sequence

The 2026-12-22 07:55:48 UTC manual CSV row matched the v11 log. The player regained control after the forced throne audience. The Corsairs' Dilemma (Mq0500, GoMobelm, index 2) was tracked. Year 1086 and GenerationCount 3 stayed unchanged. Battles rose to 133 total and 57 this period, wins to 131, current JP to 8 and cumulative JP to 29. The remainder of 9 exceeded 8 JP and no time jump occurred.

Enemy force rose from 1500 to 1755. Subtracting five points for one victory leaves 250 unexplained points. The fight, Cumberland resolution and opening of the Corsairs quest share one interval. This sample cannot isolate a trigger or establish a per-JP rate.

Enemy level rose from 4 to 5. The previous next-level reading of 1600 became the current-level reading, the next moved to 2100 and the maximum stayed at 7100. This supports the threshold interpretation. The exact crossing remains unobserved.

Imperial Standing showed level 21 on NG+ Expert with matching totals (133 battles, 131 wins, zero defeats and escapes). The [community progression table](https://gamefaqs.gamespot.com/boards/470895-romancing-saga-2-revenge-of-the-seven/80906663) predicts both the Expert offset (+16) and the 250 extra points for an 8 JP event. This fits the combined interval without isolating its triggers. At 2100 points the predicted pairing is internal 6 and displayed 22.

### R2b · Expert difficulty and raw level bounds

At 2026-12-22 08:15:46 UTC the v12 manual log reported GameDifficultyType 3 (VERYHARD) on the player's Expert save. MinEnemyForceLevel and MaxEnemyForceLevel returned 1 and 16. These are internal bounds on this save. EnemyForceLevel remained 5 at 1755 points, consistent with the earlier Imperial Standing reading of 21 after adding 16. The predicted display range of 17–32 is inferred. CSV history was off for this capture. Two subsequent manual rows at 08:19:13 and 08:22:11 UTC matched the log for difficulty 3 and raw bounds 1–16.

### v13 · F6 performance and quest tracking

The successful game-first session logged READY v13 at 08:46:42 UTC on 2026-12-22. From 08:47:25 to 08:47:57 UTC, 112 manual and 20 automatic blocks completed without probe errors or QuestColumnValue output. All 43 manual captures from 08:47:43 UTC onward matched the CSV count. The player reported a noticeable pause only on the first capture. Initial object lookup and the 602-entry quest search are possible contributors. No frame timing was recorded.

All 132 blocks reported QuestTrackedId Mq0500, The Corsairs' Dilemma, WaitQuestClear (5). The accessor path stayed the same. These captures preceded test B.

### R3 and R4 · Test B passed on v13

Three manual captures on 2026-12-22 matched the CSV. At 08:50:52 UTC in Avalon, QuestStatus was no-tracked-quest. Mq0500 remained only as QuestLastTargetId in the log. All four active quest fields in the CSV were empty. At 08:51:07 UTC in Avalon, the reader identified A Looming Threat (Mq0431, TargetDantarg, index 0). At 08:51:23 UTC in Somon, a new manager instance reported the same quest, title and step. No capture errors or stale quest data appeared.

### Runtime sources

The observed actor path was `/Game/Level/Stage/NVA/Avalon/PL_NVA_Avalon.PL_NVA_Avalon:PersistentLevel.BP_GamePlayDataManager_C_2147471750`. Its instance suffix and level can change. Read the components below on the game thread. The reflected classes are under `/Script/RS2re`. The numeric getters use IntProperty return values except for the difficulty enum and the generation out parameter.

### GamePlayDataManagerAccessor (G01GamePlayDataManagerAccessor)

- GetPeriodBattleCount and GetTotalBattleCount are runtime observed and read independently.
- GetTotalBattleWinCount, GetTotalBattleEscapeCount and GetTotalBattleLoseCount correspond to integer fields TotalBattleWinCount, TotalBattleEscapeCount and TotalBattleLoseCount on G01GamePlayDataSaveInfo. Their lifetime scope, trial behavior and treatment of losses need live verification.
- GetEnemyForcePoint and GetEnemyForceLevel correspond to EnemyForcePoint and EnemyForceLevel on the same struct. The CSV stores these raw values in EnemyStrengthPoints and EnemyLevel. GetGameDifficultyType returns EG01GameDifficultyType. GetMinEnemyForceLevel and GetMaxEnemyForceLevel provide raw bounds.
- Since v11 the reader requests GetCurrentLevelEnemyForcePoint, GetNextLevelEnemyForcePoint and GetMaxEnemyForcePoint directly. The observed transition from level 4 to 5 supports interpreting these as point thresholds and a cap. G01EnemyForceLevelTableRow contains BaseLevel, BorderList (integer array), EventPointScale, BattleCountScale and BattleWinCountScale. No estimates are used.

### PeriodManagerAccessor (G01PeriodManagerAccessor)

- GetCurrentJumpPoint, GetPreJumpPoint and GetTotalJumpPoint are observed.
- GetYearsCount corresponds to G01PeriodSaveInfo.YearsCount (integer). Check against the calendar. The monitor preserves raw YearsCount, accepts values from 1000 as provisional calendar years and leaves earlier or missing years unknown. It never adds an epoch offset.
- GetGenerationCount has an integer OutGenerationCount parameter. Technical details shows this experimental reading separately from the calendar estimate. Its relationship to NPC progression and emperor succession is unverified. If unavailable, inspect GenerationCount errors or Generation output lines in UE4SS.log after F6.

**Community hypothesis and derived values.** For calendar year Y, NPC index = floor((Y - 1000) / 32). Next boundary = 1000 + 32 × (index + 1). Years remaining = boundary − Y. This is independent of emperor changes. The UI uses raw level offsets of 0 for Casual, Normal and Classic, 16 for Expert and 32 for Romancing. Only Expert has been checked in game. The victory estimate rounds the remaining points divided by five up to a whole battle. It excludes event bonuses.

## Install and collect

1. Close the game and monitor. Build with `powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Build.ps1`. For an existing v9 through v12 install, copy only `mod/RS2ConsoleProbe/scripts/main.lua` to the corresponding folder under `Game/Binaries/Win64/Mods`. For a new install follow the README.
2. Start the game, load a save, launch `dist/RS2Monitor.exe` and check for `[RS2Probe] READY v13` in UE4SS.log. Enable **CSV history** before F6. Previous log entries are displayed but never imported into a new history file. For the current run, continue with the [remaining tests](PHASE2-TESTS.md). Steps 3–5 describe the original protocol.
3. T1 Load the baseline save. Check the calendar and Imperial Standing, then press F6 twice. Compare both rows and expand Technical details. Record the visible year and difficulty separately.
4. T2 Win one normal battle and capture after returning to the field. T3 Escape another battle and capture. Compare totals, period count, victories, escapes, defeats, enemy force and JP. T4 Reload the untouched save and capture again. Decreases are recorded as observed.
5. T5 Capture before and after completing A New Era. T6 Repeat around Cumberland steps and each succession. Record any calendar change and compare both generation fields. Use manual F6 at each checkpoint even if automatic sampling is on.
6. Open the logs folder and retain the session CSV. If a field is empty, keep the corresponding F6 block from UE4SS.log, from capture to end capture, including ERROR or UNEXPECTED lines. Missing values remain unknown.

History uses UTC ISO 8601 timestamps from the log with second precision. Each monitor window writes one UTF-8 CSV under `%LOCALAPPDATA%\RS2CampaignMonitor\Logs` on the first valid new capture with logging enabled. Repeated valid manual captures are kept. Automatic captures are compared with the last written values. A write error is shown in the window and monitoring continues. No session files are stored in the repository or sent anywhere.

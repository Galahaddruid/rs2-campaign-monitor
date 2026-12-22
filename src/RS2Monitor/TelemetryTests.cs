namespace RS2Monitor;

internal static class TelemetryTests
{
    public static void Run(string root)
    {
        static void Check(bool ok, string context)
        {
            if (!ok) throw new InvalidOperationException(context);
        }
        const string start = "[2026-12-21 19:39:09] [Lua] [RS2Probe] --- capture 16:39:09 ---\n" +
            "[RS2Probe] PeriodBattleCount = 0\n[RS2Probe] TotalBattleCount = 76\n" +
            "[RS2Probe] CurrentJumpPoint = 0\n[RS2Probe] PreJumpPoint = 0\n[RS2Probe] TotalJumpPoint = 21\n";
        const string end = "[RS2Probe] --- end capture ---\n";
        const string manual = start + "[RS2Probe] YearsCount = 1051\n[RS2Probe] GenerationCount = 0\n" +
            "[RS2Probe] TotalBattleWinCount = 66\n[RS2Probe] TotalBattleEscapeCount = 10\n" +
            "[RS2Probe] TotalBattleLoseCount = 0\n[RS2Probe] EnemyForcePoint = 342\n[RS2Probe] EnemyForceLevel = 3\n" + end;
        var old = ProbeLog.Parse(start + end)!;
        Check(old.Mode == "manual" && old.TotalVictories == null && old.NPCGeneration == null &&
            old.NextGenerationYear == null && old.YearsRemaining == null, "legacy");
        var sample = ProbeLog.Parse(manual)!;
        var expert = sample with { GameDifficultyType = 3, EnemyLevel = 5, MaxEnemyForceLevel = 16,
            EnemyStrengthPoints = 1755, CurrentLevelEnemyForcePoint = 1600, NextLevelEnemyForcePoint = 2100 };
        Check(EnemyStrength.From(expert) is { Difficulty: "Expert", Level: 21, Maximum: 32, Percent: 31,
            Remaining: 345, EquivalentVictories: 69 }, "Expert after Cyfreet");
        foreach (var code in new[] { 0, 1, 2, 4 })
            Check(EnemyStrength.From(expert with { GameDifficultyType = code }).Level == (code == 4 ? 37 : 5), "difficulty offset");
        Check(EnemyStrength.From(expert with { EnemyLevel = 16, NextLevelEnemyForcePoint = null }) is
            { AtCap: true, Percent: 100, Remaining: null, EquivalentVictories: null }, "cap");
        Check(EnemyStrength.From(expert with { EnemyStrengthPoints = 2099 }) is
            { Percent: 99, Remaining: 1, EquivalentVictories: 1 }, "round victories up");
        Check(EnemyStrength.From(expert with { NextLevelEnemyForcePoint = 1600 }).Percent == null &&
            EnemyStrength.From(old) is { Level: null, Percent: null, AtCap: false } &&
            EnemyStrength.From(expert with { GameDifficultyType = 99 }).Level == null, "invalid or missing readings");
        Check(sample is { TotalBattles: 76, TotalVictories: 66, TotalEscapes: 10, TotalDefeats: 0,
            GenerationCount: 0, EnemyLevel: 3, EnemyStrengthPoints: 342, NPCGeneration: 1 }, "extended");
        foreach (var (year, generation) in new[] { (1000,0), (1031,0), (1032,1), (1085,2),
            (1160,5), (1384,12), (1448,14), (1640,20) })
        {
            var s = sample with { YearsCount = year };
            Check(s.NPCGeneration == generation && s.NextGenerationYear == 1032 + generation * 32 &&
                s.YearsRemaining == 1032 + generation * 32 - year, $"year {year}");
        }
        foreach (var year in new[] { "999", "-1", "0", "oops", "999999999999" })
            Check(ProbeLog.Parse(manual.Replace("1051", year)) is { CurrentYear: null, NPCGeneration: null }, "invalid year");
        var folder = Path.Combine(root, "history");
        var history = new CaptureHistory(folder);
        var path = Path.Combine(root, "history.log");
        File.WriteAllText(path, manual);
        var reader = new Reader(path, true);
        reader.Captured += history.Record;
        reader.Poll();
        history.Record(sample);
        Check(!Directory.Exists(folder), "disabled");
        history.Enabled = true;
        const string auto = start + "[RS2Probe] CaptureMode = automatic\n" + end;
        File.AppendAllText(path, manual + manual + auto + auto + start);
        reader.Poll();
        reader.Poll();
        File.AppendAllText(path, end);
        reader.Poll();
        var file = Directory.GetFiles(folder).Single();
        var rows = File.ReadAllLines(file);
        Check(rows.Length == 5 && rows[1] == rows[2] && rows[3].Contains("+00:00,automatic,,,76,0,,,,0,0,") &&
            rows[4].Contains(",manual,"), "multiple manual, automatic and partial");
        history.Record(old with { Mode = "automatic", TotalBattles = 50 });
        history.Record(old with { Mode = "automatic", TotalBattles = 50, TimestampUtc = 0 });
        Check(File.ReadAllLines(file).Length == 6, "reload and deduplication");
        history.Record(sample with { Quest = new("captured", "Mq", null, null, 0) { LocalizedTitle = "王, \"A\"\nB" } });
        Check(File.ReadAllText(file).Contains("\"王, \"\"A\"\"\nB\",Mq,,0"), "CSV escaping");
        var other = new CaptureHistory(folder) { Enabled = true };
        other.Record(sample);
        Check(Directory.GetFiles(folder).Length == 2, "separate sessions");
        var broken = new CaptureHistory(path) { Enabled = true };
        broken.Record(sample);
        Check(broken.Error != null, "nonfatal logging failure");
        const string active = start + "[RS2Probe] QuestStatus = captured\n[RS2Probe] QuestId = Mq0700\n" +
            "[RS2Probe] CurrentLevelEnemyForcePoint = 0\n[RS2Probe] NextLevelEnemyForcePoint = 150\n" +
            "[RS2Probe] MaxEnemyForcePoint = 7100\n[RS2Probe] QuestTitleLocalized = Example\n" + end;
        const string none = start + "[RS2Probe] QuestLastTargetId = Mq0700\n[RS2Probe] QuestStatus = no-tracked-quest\n" + end;
        var missing = active.Replace("Example", "<MISSING STRING TABLE ENTRY>");
        File.AppendAllText(path, active + missing);
        reader.Poll();
        Check(reader.Last is { CurrentLevelEnemyForcePoint: 0, NextLevelEnemyForcePoint: 150,
            MaxEnemyForcePoint: 7100, Quest.LocalizedTitle: "Example" }, "same quest title fallback");
        File.AppendAllText(path, missing.Replace("Mq0700", "Mq0720"));
        reader.Poll();
        Check(reader.Last?.Quest?.LocalizedTitle == null, "no title leakage");
        File.AppendAllText(path, none);
        reader.Poll();
        Check(reader.Last is { LastTargetId: "Mq0700", Quest: { Id: null, Status: "no-tracked-quest" } },
            "untracked quest");
        Check(File.ReadLines(file).Last().EndsWith(",no-tracked-quest,,,") &&
              !File.ReadAllText(file).Contains("MISSING STRING"), "CSV title and status");
        const string levels = start + "[RS2Probe] GameDifficultyType = 3\n[RS2Probe] MinEnemyForceLevel = 17\n" +
            "[RS2Probe] MaxEnemyForceLevel = 32\n" + end;
        File.AppendAllText(path, levels);
        reader.Poll();
        Check(reader.Last is { GameDifficultyType: 3, MinEnemyForceLevel: 17, MaxEnemyForceLevel: 32 } &&
            rows[0].EndsWith(",GameDifficultyType,MinEnemyForceLevel,MaxEnemyForceLevel") &&
            File.ReadLines(file).Last().EndsWith(",3,17,32"), "raw difficulty and level bounds");
        Check(ProbeLog.Parse(levels.Replace("Type = 3", "Type = 0").Replace("Level = 17", "Level ERROR")) is
            { GameDifficultyType: 0, MinEnemyForceLevel: null, MaxEnemyForceLevel: 32 }, "independent optional readings");
        File.WriteAllText(path, "");
        reader.Poll();
        Check(reader.Last == null, "truncated log");
        File.AppendAllText(path, "[RS2Probe] READY v11\n" + missing);
        reader.Poll();
        Check(reader.Last is { Quest: { Id: "Mq0700", LocalizedTitle: null } }, "new session");
        File.Move(path, path + ".old");
        File.WriteAllText(path, none);
        reader.Poll();
        Check(reader.Last?.Quest?.Status == "no-tracked-quest", "log rotation");
        File.Delete(path + ".old");
        if (Environment.GetEnvironmentVariable("RS2_BASELINE_LOG") is string baseline)
        {
            var replay = new Reader(baseline, true);
            replay.Poll();
            Check(replay.Last is { PeriodBattles: 0, TotalBattles: 76, CurrentJumpPoint: 0,
                Quest: { Id: "Mq0085", StepId: "PartyOrganization", StepIndex: 1 } }, "A New Era replay");
        }
        File.Delete(path);
        Directory.Delete(folder, true);
    }
}

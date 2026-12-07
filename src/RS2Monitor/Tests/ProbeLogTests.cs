using static RS2Monitor.TestAssert;

namespace RS2Monitor;

internal static class ProbeLogTests
{
    public static ProbeLogFixture Run(string path)
    {
        var log = "[2026-09-25 11:00:00] [Lua] [RS2Probe] --- capture 08:00:00 ---\n" +
            "[RS2Probe] PeriodBattleCount = 9\n[RS2Probe] TotalBattleCount = 50\n" +
            "[RS2Probe] CurrentJumpPoint = 7\n[RS2Probe] PreJumpPoint = 6\n[RS2Probe] TotalJumpPoint = 7\n";
        Check(ProbeLog.Parse(log) is null);
        log += "[RS2Probe] --- end capture ---\n";
        Check(ProbeLog.Parse(log)?.Mode == "manual" && ProbeLog.Parse(log)?.TotalBattles == 50);
        Check(ProbeLog.Parse(log.Replace("[RS2Probe] --- end capture ---", "[RS2Probe] CaptureMode = automatic\n[RS2Probe] --- end capture ---"))?.Mode == "automatic");
        var questLog = log.Replace("[RS2Probe] --- end capture ---", "[RS2Probe] QuestStatus = captured\n[RS2Probe] QuestId = TEST_QUEST\n[RS2Probe] QuestTitleId = TEXT_TEST\n[RS2Probe] QuestStepIndex = 3\n[RS2Probe] QuestStepId = Report\n[RS2Probe] --- end capture ---");
        Check(ProbeLog.Parse(questLog)?.Quest is { Id: "TEST_QUEST", StepIndex: 3, StepId: "Report" });
        Check(ProbeLog.Parse(questLog)?.Quest?.DisplayTitle.StartsWith("TEXT_TEST") == true);
        var translatedLog = questLog.Replace("[RS2Probe] --- end capture ---", "[RS2Probe] QuestTitleLocalized = Test English Title\n[RS2Probe] QuestTakeoverName = EQuestTakeoverOperation::Reset\n[RS2Probe] --- end capture ---");
        Check(ProbeLog.Parse(translatedLog)?.Quest is { DisplayTitle: "Test English Title", TakeoverPolicy: "EQuestTakeoverOperation::Reset" });
        Check(ProbeLog.Parse(translatedLog + questLog)?.Quest?.DisplayTitle.StartsWith("TEXT_TEST") == true);
        Check(ProbeLog.Parse(questLog + log)?.Quest is null);
        Check(ProbeLog.Parse(questLog.Replace("QuestStepIndex = 3", "QuestStepIndex ERROR"))?.Quest?.StepIndex is null);
        Check(ProbeLog.Parse(questLog.Replace("QuestStepIndex = 3", "QuestStepIndex = -1"))?.Quest?.StepIndex == -1);
        Check(ProbeLog.Parse(log + "[RS2Probe] READY v2\n") is null);
        Check(ProbeLog.Parse(log.Replace("TotalJumpPoint = 7", "TotalJumpPoint ERROR")) is null);

        // Legacy timestamp interpretation.
        var legacyTimestamp = new DateTimeOffset(
            2026, 9, 25, 11, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds();
        Check(ProbeLog.Parse(log)?.TimestampUtc == legacyTimestamp);
        Check(ProbeLog.Parse(log) is { TimestampUtcMilliseconds: null });

        // UE4SS 4.0.0 fractional timestamps and local time.
        var modernLog = log.Replace(
            "[2026-09-25 11:00:00]",
            "[2026-09-25 11:00:00.3768019]");
        var localTimestamp = new DateTimeOffset(
            new DateTime(2026, 9, 25, 11, 0, 0, DateTimeKind.Local))
            .ToUnixTimeSeconds();

        Check(ProbeLog.Parse(modernLog) is
        {
            Mode: "manual",
            PeriodBattles: 9,
            TotalBattles: 50,
            CurrentJumpPoint: 7,
            PreJumpPoint: 6,
            TotalJumpPoint: 7
        });
        Check(ProbeLog.Parse(modernLog)?.TimestampUtc == localTimestamp);
        Check(ProbeLog.Parse(modernLog)?.TimestampUtcMilliseconds ==
            localTimestamp * 1000 + 376);
        Check(ProbeLog.Parse(modernLog.Replace(".3768019", ".376"))
            ?.TimestampUtc == localTimestamp);
        Check(ProbeLog.Parse(modernLog.Replace(".3768019", ".376"))
            ?.TimestampUtcMilliseconds == localTimestamp * 1000 + 376);
        Check(ProbeLog.Parse(modernLog.Replace(".3768019", ".5"))
            ?.TimestampUtcMilliseconds == localTimestamp * 1000 + 500);
        Check(ProbeLog.Parse(modernLog.Replace(".3768019", ".0000000"))
            ?.TimestampUtcMilliseconds == localTimestamp * 1000);
        Check(ProbeLog.Parse(modernLog.Replace(".3768019", ".9999999"))
            ?.TimestampUtcMilliseconds == localTimestamp * 1000 + 999);

        // Automatic capture with multiline output.
        var modernAutoLog = modernLog.Replace(
            "[RS2Probe] --- end capture ---",
            "[RS2Probe] CaptureMode = automatic\n[RS2Probe] --- end capture ---");
        Check(ProbeLog.Parse(modernAutoLog)?.Mode == "automatic");
        Check(ProbeLog.Parse(modernAutoLog)?.TimestampUtcMilliseconds ==
            localTimestamp * 1000 + 376);
        Check(ProbeLog.Parse(modernAutoLog) is { CaptureIntervalMs: null });

        var measuredLog = modernAutoLog.Replace(
            "[RS2Probe] CaptureMode = automatic\n",
            "[RS2Probe] CaptureMode = automatic\n[RS2Probe] CaptureIntervalMs = 103\n");

        Check(ProbeLog.Parse(measuredLog) is
            { Mode: "automatic", CaptureIntervalMs: 103 });
        Check(ProbeLog.Parse(measuredLog.Replace("CaptureIntervalMs = 103", "CaptureIntervalMs = -1"))
            is { CaptureIntervalMs: null });
        Check(ProbeLog.Parse(measuredLog.Replace("CaptureIntervalMs = 103", "CaptureIntervalMs = invalid"))
            is { CaptureIntervalMs: null });
        Check(ProbeLog.Parse(measuredLog.Replace("CaptureIntervalMs = 103", "CaptureIntervalMs = 65000"))
            is { CaptureIntervalMs: 65000 });
        Check(ProbeLog.Parse(measuredLog.Replace("CaptureMode = automatic", "CaptureMode = manual"))
            is { Mode: "manual", CaptureIntervalMs: null });
        Check(ProbeLog.Parse(measuredLog + modernAutoLog)
            is { Mode: "automatic", CaptureIntervalMs: null });

        var legacyMeasuredLog = measuredLog.Replace(".3768019", "");
        Check(ProbeLog.Parse(legacyMeasuredLog) is
            { CaptureIntervalMs: 103, TimestampUtcMilliseconds: null });

        // Manual capture with a timestamp on each line.
        var prefixedLog = modernLog.Replace(
            "\n[RS2Probe]",
            "\n[2026-09-25 11:00:00.3768019] [Lua] [RS2Probe]");
        Check(ProbeLog.Parse(prefixedLog)?.TotalBattles == 50);

        // Windows line endings.
        Check(ProbeLog.Parse(modernLog.Replace("\n", "\r\n"))
            ?.TotalBattles == 50);

        // Incomplete capture and incomplete trailing writes.
        var partialModernLog = modernLog.Replace(
            "[RS2Probe] --- end capture ---\n", "");
        Check(ProbeLog.Parse(partialModernLog) is null);
        Check(ProbeLog.Parse(modernLog + partialModernLog)?.TotalBattles == 50);

        // Latest complete capture and previous session exclusion.
        var nextModernLog = modernLog.Replace(
            "TotalBattleCount = 50", "TotalBattleCount = 51");
        Check(ProbeLog.Parse(modernLog + nextModernLog)?.TotalBattles == 51);
        Check(ProbeLog.Parse(modernLog + "[RS2Probe] READY v9\n") is null);

        // UE4SS 3.0.1 startup metadata.
        var legacyHeader = ProbeLogHeader.Parse(
            "[2026-12-04 18:09:09] UE4SS - v3.0.1 Beta #0 - Git SHA #d935b5b\n");

        Check(legacyHeader.Version == "3.0.1");
        Check(legacyHeader.TimeZoneId is null);
        Check(legacyHeader.ResolveTimeZone() == TimeZoneInfo.Utc);
        Check(legacyHeader.TimeZoneLabel == "UTC (legacy)");

        // UE4SS 4.0.0 startup metadata.
        var modernHeaderText =
            "[2026-12-05 03:16:16.6423996] UE4SS - v4.0.0 - Git SHA #30afe5ff\n" +
            "[2026-12-05 03:16:16.6424488] Timezone: Asia/Tokyo\n";

        var modernHeader = ProbeLogHeader.Parse(modernHeaderText);
        Check(modernHeader.Version == "4.0.0");
        Check(modernHeader.TimeZoneId == "Asia/Tokyo");

        var tokyoTimestamp = new DateTimeOffset(
            2026, 9, 25, 11, 0, 0, TimeSpan.FromHours(9))
            .ToUnixTimeSeconds();

        Check(ProbeLog.Parse(modernLog, modernHeader.ResolveTimeZone())
            ?.TimestampUtc == tokyoTimestamp);
        Check(ProbeLog.Parse(modernLog, modernHeader.ResolveTimeZone())
            ?.TimestampUtcMilliseconds == tokyoTimestamp * 1000 + 376);

        // Fractional timestamps explicitly marked as UTC.
        var utcHeader = ProbeLogHeader.Parse(
            modernHeaderText.Replace("Asia/Tokyo",
                "UTC (local disabled due to wine)"));

        Check(utcHeader.TimeZoneId == "UTC");
        Check(ProbeLog.Parse(modernLog, utcHeader.ResolveTimeZone())
            ?.TimestampUtc == legacyTimestamp);
        Check(ProbeLog.Parse(modernLog, utcHeader.ResolveTimeZone())
            ?.TimestampUtcMilliseconds == legacyTimestamp * 1000 + 376);

        // Metadata remains available when the capture is beyond the log tail.
        File.WriteAllText(path,
            modernHeaderText + new string('x', 140000) + "\n" + modernLog);

        var headerReader = new Reader(path, true);
        headerReader.Poll();

        Check(headerReader.Ue4ssVersion == "4.0.0");
        Check(headerReader.LogTimeZone == "Asia/Tokyo");
        Check(headerReader.Last?.TimestampUtc == tokyoTimestamp);
        Check(headerReader.Last?.TimestampUtcMilliseconds ==
            tokyoTimestamp * 1000 + 376);

        // Do not silently accept an unknown timezone.
        File.WriteAllText(path,
            modernHeaderText.Replace("Asia/Tokyo", "Invalid/TestZone") +
            modernLog);

        headerReader.Poll();
        Check(headerReader.Last is null);
        Check(headerReader.Error?.Contains("Invalid/TestZone") == true);

        return new(questLog, translatedLog, modernHeaderText, modernLog,
            legacyTimestamp, tokyoTimestamp, measuredLog, modernAutoLog, partialModernLog);
    }
}

internal sealed record ProbeLogFixture(
    string QuestLog,
    string TranslatedLog,
    string ModernHeaderText,
    string ModernLog,
    long LegacyTimestamp,
    long TokyoTimestamp,
    string MeasuredLog,
    string ModernAutoLog,
    string PartialModernLog);

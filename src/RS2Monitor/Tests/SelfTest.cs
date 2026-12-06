using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Reflection;

namespace RS2Monitor;

internal static class SelfTest
{
    public static int Run()
    {
        var testDirectory = Path.Combine(Path.GetTempPath(), "rs2-test-" + Guid.NewGuid());
        Directory.CreateDirectory(testDirectory);
        var path = Path.Combine(testDirectory, "capture.json");
        try
        {
            static void Check(bool condition) { if (!condition) throw new Exception("Assertion failed"); }
            // Build identity must agree with the published assembly metadata.
            var identityAssembly = typeof(BuildIdentity).Assembly;
            Check(Assembly.GetEntryAssembly() == identityAssembly);

            var informationalVersion = identityAssembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
                ?.InformationalVersion
                ?? throw new Exception("Missing informational version");
            Check(!string.IsNullOrEmpty(informationalVersion));
            Check(informationalVersion == Application.ProductVersion);

            var identityParts = informationalVersion.Split('+', 2);
            Check(BuildIdentity.Version == identityParts[0]);

            var expectedTreeState = identityAssembly
                .GetCustomAttributes<AssemblyMetadataAttribute>()
                .FirstOrDefault(attribute => attribute.Key == "WorkingTreeState")
                ?.Value ?? "unknown";
            Check(BuildIdentity.WorkingTreeState == expectedTreeState);

            var expectedRevision = "unknown";
            if (identityParts.Length == 2 &&
                Regex.IsMatch(identityParts[1], @"\A[0-9a-fA-F]{7,64}\z"))
            {
                expectedRevision = identityParts[1][..7] +
                    (expectedTreeState switch
                    {
                        "clean" => "",
                        "dirty" => " (dirty)",
                        _ => " (state unknown)"
                    });
            }
            Check(BuildIdentity.GitRevision == expectedRevision);

            ConfigurationTests.Run(testDirectory);
            var reader = new Reader(path);
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            reader.Poll(); Check(reader.Last is null && !reader.IsFresh(now));
            File.WriteAllText(path, JsonSerializer.Serialize(new Snapshot(2, 1, now, "ok", 37, 78, 7, 6, 7)));
            reader.Poll(); Check(reader.IsFresh(now) && reader.Last?.BattleMod16 == 5 && reader.Last.BattlesToNextMultiple16 == 11);
            File.WriteAllText(path, "{\"schemaVersion\":");
            reader.Poll(); Check(reader.Last?.PeriodBattles == 37 && reader.Error is not null);
            Check(!reader.IsFresh(now + 4));
            File.WriteAllText(path, JsonSerializer.Serialize(new Snapshot(2, 0, now + 1, "unavailable", null, null, null, null, null)));
            reader.Poll(); Check(reader.Last?.PeriodBattles is null && reader.Error is null);
            var demoSource = new DemoSnapshotSource();
            for (var i = 1; i <= 8; i++)
            {
                var battles = i < 4 ? 0 : i < 8 ? 1 : 2;
                Check(demoSource.Next(now + i) ==
                    new Snapshot(2, i, now + i, "ok",
                        battles, 41 + battles, 7, 6, 7));
            }
            Check(new DemoSnapshotSource().Next(now) ==
                new Snapshot(2, 1, now, "ok", 0, 41, 7, 6, 7));

            var valid = new Snapshot(2, 1, now, "ok", 0, 41, 6, 5, 6);
            foreach (var jp in new long[] { 7, 8, 14, 15 })
            foreach (var battles in new long[] { 0, 8, 9, 14, 15, 16, 24, 25, 30, 31 })
                Check((valid with { CurrentJumpPoint = jp, PeriodBattles = battles }).HighlightBattleCounter ==
                    (jp >= 8 && jp <= 14 && battles % 16 <= jp));
            Check(Snapshot.Parse(JsonSerializer.Serialize(valid)).BattlesToNextMultiple16 == 16);

            var precise = valid with { TimestampUtcMilliseconds = now * 1000 + 376 };
            Check(Snapshot.Parse(JsonSerializer.Serialize(precise))
                .TimestampUtcMilliseconds == now * 1000 + 376);

            var measured = valid with { CaptureIntervalMs = 103 };
            Check(Snapshot.Parse(JsonSerializer.Serialize(measured))
                .CaptureIntervalMs == 103);
            Check(Snapshot.Parse(JsonSerializer.Serialize(valid)).CaptureIntervalMs is null);

            foreach (var invalidInterval in new[]
            {
                valid with { CaptureIntervalMs = -1 },
                valid with { Mode = "manual", CaptureIntervalMs = 103 }
            })
            {
                bool rejected = false;
                try { Snapshot.Parse(JsonSerializer.Serialize(invalidInterval)); }
                catch (JsonException) { rejected = true; }
                Check(rejected);
            }

            foreach (var invalidMilliseconds in new long[]
                { -1, (now + 1) * 1000, 253402300800000 })
            {
                bool rejected = false;
                try
                {
                    Snapshot.Parse(JsonSerializer.Serialize(
                        valid with { TimestampUtcMilliseconds = invalidMilliseconds }));
                }
                catch (JsonException) { rejected = true; }
                Check(rejected);
            }

            foreach (var json in new[] { "{}", "null", JsonSerializer.Serialize(valid with { SchemaVersion = 1 }), JsonSerializer.Serialize(valid with { PeriodBattles = -1 }), JsonSerializer.Serialize(valid with { TotalBattles = null }), JsonSerializer.Serialize(valid with { PeriodBattles = 42 }) })
            {
                bool rejected = false;
                try { Snapshot.Parse(json); } catch (JsonException) { rejected = true; }
                Check(rejected);
            }
            // Exercise Lua's lowercase field names and the live form's reader.
            File.WriteAllText(path, "{\"schemaVersion\":2,\"sequence\":2,\"timestampUtc\":" + now + ",\"status\":\"ok\",\"periodBattles\":9,\"totalBattles\":50,\"currentJumpPoint\":7,\"preJumpPoint\":6,\"totalJumpPoint\":7}");
            reader.Poll(); Check(reader.Last?.CurrentJumpPoint == 7 && reader.Last.TotalBattles == 50);
            Check(reader.Last is { TimestampUtcMilliseconds: null });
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

            var eventCatalog = QuestEventCatalog.Load();
            Check(eventCatalog.Lookup(new QuestSnapshot("captured", "Mq0300", null, "ReportToTiffarlResident", 6)) is { NextStepPoints: 4, TotalPoints: 4 });
            Check(eventCatalog.Lookup(new QuestSnapshot("captured", "Mq0200", null, "GetInformation", 1)) is { NextStepPoints: 0, TotalPoints: 1 });
            Check(eventCatalog.Lookup(new QuestSnapshot("captured", "Mq0210", null, "DefeatVicar", 2)) is { NextStepPoints: 8, TotalPoints: 8 });
            File.WriteAllText(path, questLog);
            var logReader = new Reader(path, true);
            logReader.Poll(); Check(logReader.Last?.PeriodBattles == 9 && logReader.Last.Mode == "manual");
            using var form = new MonitorForm(path, false, true);
            form.Show();
            Application.DoEvents();
            var layout = (FlowLayoutPanel)form.Controls[0];
            var sampleLabel = layout.Controls.OfType<Label>()
                .Single(label => label.Text.StartsWith("Captured at: "));
            var actualIntervalLabel = layout.Controls.OfType<Label>()
                .Single(label => label.Text.StartsWith("Measured interval: "));

            var stateLabel = layout.Controls.OfType<Label>()
                .Single(label => label.Text ==
                    "MANUAL CAPTURE · press F6 in-game to update");
            Check(stateLabel.ForeColor == Color.DarkOrange);

            Check(actualIntervalLabel.Text == "Measured interval: —");

            Check(sampleLabel.Text ==
                $"Captured at: {DateTimeOffset.FromUnixTimeSeconds(legacyTimestamp).ToLocalTime():dd/MM HH:mm:ss}");

            File.WriteAllText(path, modernHeaderText + modernLog);

            var captureControls = layout.Controls.OfType<FlowLayoutPanel>().First();
            var auto = captureControls.Controls.OfType<CheckBox>().Single();
            var interval = captureControls.Controls.OfType<NumericUpDown>().Single();
            var controlFile = Path.Combine(testDirectory, "RS2-auto-capture.txt");
            Check(!auto.Checked && interval.Value == 500);
            var leaseStart = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            auto.Checked = true;
            var leaseEnd = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var lease = File.ReadAllText(controlFile);
            var leaseParts = lease.TrimEnd('\n').Split(' ');
            Check(leaseParts.Length == 3 &&
                leaseParts[0] == "v1" && leaseParts[1] == "500" &&
                long.TryParse(leaseParts[2], out var expires) &&
                expires >= leaseStart + 5 && expires <= leaseEnd + 5 &&
                lease.EndsWith("\n"));
            Check(sampleLabel.Text ==
                $"Captured at: {DateTimeOffset.FromUnixTimeMilliseconds(tokyoTimestamp * 1000 + 376).ToLocalTime():dd/MM HH:mm:ss.ff}");

            var freshMeasuredLog = measuredLog.Replace(
                "2026-09-25 11:00:00.3768019",
                DateTimeOffset.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fffffff",
                    CultureInfo.InvariantCulture));
            File.WriteAllText(path,
                modernHeaderText.Replace("Asia/Tokyo", "UTC") + freshMeasuredLog);
            interval.Value = 100;
            Check(actualIntervalLabel.Text == "Measured interval: 103 ms");
            Check(stateLabel.Text == "AUTO-CAPTURE · active" &&
                stateLabel.ForeColor == Color.DarkGreen);

            File.WriteAllText(path, modernHeaderText + modernAutoLog);
            interval.Value = 2000;
            Check(stateLabel.Text == "AUTO-CAPTURE · waiting for game data" &&
                stateLabel.ForeColor == Color.DarkOrange);
            Check(sampleLabel.Text == "Waiting for valid data");

            File.WriteAllText(path, modernHeaderText + partialModernLog);
            interval.Value = 3000;
            Check(stateLabel.Text ==
                "AUTO-CAPTURE · Waiting for a complete capture" &&
                stateLabel.ForeColor == Color.DarkOrange);
            Check(sampleLabel.Text == "Waiting for valid data");
            Check(layout.Controls.OfType<Label>().Any(label =>
                label.Text == "Period battles:  —"));
            Check(layout.Controls.OfType<Label>().Any(label =>
                label.Text == "Jump Points:  —"));
            Check(layout.Controls.OfType<Label>().Any(label =>
                label.Text == "TRACKED QUEST · waiting for capture"));

            File.WriteAllText(path, questLog);
            interval.Value = 5000;
            Check(File.ReadAllText(controlFile).StartsWith("v1 5000 "));
            Check(actualIntervalLabel.Text == "Measured interval: —");
            Check(stateLabel.Text == "AUTO-CAPTURE · waiting for game data" &&
                stateLabel.ForeColor == Color.DarkOrange);
            Check(sampleLabel.Text ==
                $"Captured at: {DateTimeOffset.FromUnixTimeSeconds(legacyTimestamp).ToLocalTime():dd/MM HH:mm:ss}");
            auto.Checked = false;
            Check(File.ReadAllText(controlFile).Trim() == "off");
            interval.Value = 500;

            var displayLabels = layout.Controls.OfType<Label>().ToArray();
            var periodLabel = displayLabels.Single(label =>
                label.Text.StartsWith("Period battles:"));
            var moduloLabel = displayLabels.Single(label =>
                label.Text.StartsWith("Battles % 16:"));
            var jumpLabel = displayLabels.Single(label =>
                label.Text.StartsWith("Jump Points:"));
            var questSummaryLabel = displayLabels.Single(label =>
                label.Text.StartsWith("Quest JP total:"));

            Check(periodLabel.Text == "Period battles:  9");
            Check(moduloLabel.Text == "Battles % 16:  9");
            Check(jumpLabel.Text == "Jump Points:  7");
            Check(periodLabel.ForeColor == Color.Black &&
                moduloLabel.ForeColor == Color.Black);
            Check(displayLabels.Any(label =>
                label.Text == "Until next multiple of 16:  7"));
            Check(displayLabels.Any(label =>
                label.Text == "TRACKED QUEST"));
            Check(displayLabels.Any(label =>
                label.Text == "TEXT_TEST (internal name; translation unavailable)"));
            Check(questSummaryLabel.Text ==
                "Quest JP total: unknown\nForces generation change: unknown\nFailure on generation change: not verified");

            var knownQuestLog = translatedLog
                .Replace("QuestId = TEST_QUEST", "QuestId = Mq0300")
                .Replace("QuestStepId = Report", "QuestStepId = ReportToTiffarlResident")
                .Replace("QuestStepIndex = 3", "QuestStepIndex = 6")
                .Replace("CurrentJumpPoint = 7", "CurrentJumpPoint = 9");

            File.WriteAllText(path, knownQuestLog);
            interval.Value = 1000;

            Check(jumpLabel.Text == "Jump Points:  9");
            Check(periodLabel.ForeColor == Color.Red &&
                moduloLabel.ForeColor == Color.Red);
            Check(displayLabels.Any(label =>
                label.Text == "Test English Title"));
            Check(questSummaryLabel.Text ==
                "Quest JP total: 4\nForces generation change: not forced; check allowed\nFailure on generation change: not verified");

            // Restore the original preview fixture.
            File.WriteAllText(path, questLog);
            interval.Value = 500;

            var toggle = layout.Controls.OfType<Button>().Single();
            var details = layout.Controls.OfType<FlowLayoutPanel>().Last();
            Check(!details.Visible);
            toggle.PerformClick();
            Application.DoEvents();
            Check(details.Visible && details.Controls.OfType<Label>().Any(label => label.Text.Contains("TEST_QUEST")));
            toggle.PerformClick();
            Application.DoEvents();
            Check(!details.Visible);
            using var bitmap = new Bitmap(form.Width, form.Height);
            form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size));
            var preview = Environment.GetEnvironmentVariable("RS2_TEST_PREVIEW");
            if (!string.IsNullOrEmpty(preview)) bitmap.Save(preview);
            // Capture control failure and recovery.
            auto.Checked = true;
            using (File.Open(controlFile, FileMode.Open,
                FileAccess.ReadWrite, FileShare.None))
            {
                interval.Value = 1000;
                Check(layout.Controls.OfType<Label>().Any(label =>
                    label.Text == "Could not configure auto-capture"));
            }

            interval.Value = 500;
            Check(File.ReadAllText(controlFile).StartsWith("v1 500 "));
            Check(!layout.Controls.OfType<Label>().Any(label =>
                label.Text == "Could not configure auto-capture"));

            // Closing an active monitor must disable capture.
            form.Close();
            Check(File.ReadAllText(controlFile) == "off\n");

            // Demo and JSON input must not modify the control file.
            File.WriteAllText(controlFile, "sentinel\n");
            File.WriteAllText(path, JsonSerializer.Serialize(valid));
            foreach (var mode in new[]
            {
                (Demo: true, LogSource: true),
                (Demo: false, LogSource: false)
            })
            {
                using (var inactive = new MonitorForm(
                    path, mode.Demo, mode.LogSource))
                {
                    Check(File.ReadAllText(controlFile) == "sentinel\n");
                }

                Check(File.ReadAllText(controlFile) == "sentinel\n");
            }

            return 0;
        }
        catch (Exception e) { File.WriteAllText(path + ".failure.txt", e.ToString()); return 1; }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
            var controlFile = Path.Combine(testDirectory, "RS2-auto-capture.txt");
            if (File.Exists(controlFile)) File.Delete(controlFile);
            if (!Directory.EnumerateFileSystemEntries(testDirectory).Any()) Directory.Delete(testDirectory);
        }
    }
}

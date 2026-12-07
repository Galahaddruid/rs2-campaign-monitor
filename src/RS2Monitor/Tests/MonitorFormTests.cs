using System.Text.Json;
using System.Globalization;
using static RS2Monitor.TestAssert;

namespace RS2Monitor;

internal static class MonitorFormTests
{
    public static void Run(string testDirectory, string path, Snapshot valid, ProbeLogFixture fixture)
    {
        var questLog = fixture.QuestLog;
        var translatedLog = fixture.TranslatedLog;
        var modernHeaderText = fixture.ModernHeaderText;
        var modernLog = fixture.ModernLog;
        var legacyTimestamp = fixture.LegacyTimestamp;
        var tokyoTimestamp = fixture.TokyoTimestamp;
        var measuredLog = fixture.MeasuredLog;
        var modernAutoLog = fixture.ModernAutoLog;
        var partialModernLog = fixture.PartialModernLog;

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
    }
}

using System.Text.Json;
using System.Globalization;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Color = Windows.UI.Color;
using static RS2Monitor.TestAssert;

namespace RS2Monitor;

internal static class MonitorViewTests
{
    static bool HasColor(TextBlock label, Color color) =>
        label.Foreground is SolidColorBrush brush && brush.Color == color;

    public static async Task RunAsync(MainWindow window, string testDirectory, string path,
        Snapshot valid, ProbeLogFixture fixture)
    {
        Check(WindowTransparency.ToAlpha(0) == 255);
        Check(WindowTransparency.ToAlpha(5) == 242);
        Check(WindowTransparency.ToAlpha(35) == 166);
        Check(WindowTransparency.ToAlpha(70) == 77);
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

        // Demo and JSON input must leave the control file alone on entry and exit.
        var controlFile = Path.Combine(testDirectory, "RS2-auto-capture.txt");
        File.WriteAllText(controlFile, "sentinel\n");
        const string longTitle = "七英雄との決戦に備えて、各地に残された手がかりを探し出す";
        var largeSample = valid with
        {
            Mode = "manual", PeriodBattles = long.MaxValue, TotalBattles = long.MaxValue,
            Quest = new QuestSnapshot("captured", "test", null, "report", 0) { LocalizedTitle = longTitle }
        };
        File.WriteAllText(path, JsonSerializer.Serialize(largeSample));
        foreach (var options in new[]
        {
            StartupOptions.Parse(["--demo", "--log", path]),
            StartupOptions.Parse(["--file", path])
        })
        {
            window.Open(options);
            var inactive = (MonitorView)window.Content;
            Check(!SelfTest.Control<ToggleSwitch>(inactive, "AutoCapture").IsEnabled);
            Check(!SelfTest.Control<NumberBox>(inactive, "CaptureInterval").IsEnabled);
            if (!options.Demo)
            {
                Check(SelfTest.Control<TextBlock>(inactive, "BattleCounter").Text == long.MaxValue.ToString());
                Check(SelfTest.Control<TextBlock>(inactive, "QuestTitle").Text == longTitle);
            }
            Check(File.ReadAllText(controlFile) == "sentinel\n");
            window.Open(StartupOptions.Parse([]));
            Check(!inactive.IsMonitoring && File.ReadAllText(controlFile) == "sentinel\n");
        }

        File.WriteAllText(path, questLog);
        var logReader = new Reader(path, true);
        logReader.Poll(); Check(logReader.Last?.PeriodBattles == 9 && logReader.Last.Mode == "manual");
        window.Open(StartupOptions.Parse(["--log", path]));
        var view = (MonitorView)window.Content;
        await SelfTest.WaitForLoadedAsync(view);
        TextBlock Label(string name) => SelfTest.Control<TextBlock>(view, name);
        var sampleLabel = Label("SampleTime");
        var actualIntervalLabel = Label("ActualInterval");
        var stateLabel = Label("StateText");
        Check(stateLabel.Text == "MANUAL CAPTURE · press F6 in-game to update");
        Check(HasColor(stateLabel, Colors.SaddleBrown));

        Check(Label("BattleCounterCaption").Text == "Period battles");
        Check(Label("JumpPointsCaption").Text == "Jump Points");
        Check(Label("BattleModuloCaption").Text == "Battles % 16");
        Check(Label("NextMultipleCaption").Text == "Until next multiple of 16");
        Check(SelfTest.Control<Grid>(view, "DirectoryPanel").Visibility == Visibility.Collapsed);
        Check(actualIntervalLabel.Text == "Measured interval: —");

        Check(sampleLabel.Text ==
            $"Captured at: {DateTimeOffset.FromUnixTimeSeconds(legacyTimestamp).ToLocalTime():dd/MM HH:mm:ss}");

        File.WriteAllText(path, modernHeaderText + modernLog);

        var auto = SelfTest.Control<ToggleSwitch>(view, "AutoCapture");
        var interval = SelfTest.Control<NumberBox>(view, "CaptureInterval");
        var toggleCapture = (IToggleProvider)FrameworkElementAutomationPeer.CreatePeerForElement(auto)
            .GetPattern(PatternInterface.Toggle);
        Check(!auto.IsOn && interval.Value == 500);
        Check(interval.Minimum == 100 && interval.Maximum == 60000 && interval.SmallChange == 100);
        var slider = SelfTest.Control<Slider>(view, "TransparencySlider");
        var onTop = SelfTest.Control<ToggleSwitch>(view, "OnTop");
        var presenter = (OverlappedPresenter)window.AppWindow.Presenter;
        Check(slider.Minimum == 0 && slider.Maximum == 70 && slider.Value == 0);
        Check(slider.StepFrequency == 5 && slider.SnapsTo == SliderSnapsTo.StepValues);
        Check(slider.IsTabStop && slider.SmallChange == 5 && slider.LargeChange == 5);

        void CheckTransparency(int percent, byte alpha, bool top, bool capturing)
        {
            var leaseBefore = File.ReadAllText(controlFile);
            slider.Value = percent;
            Check(window.Transparency.ReadAlpha() == alpha);
            Check(slider.Value == percent && Label("TransparencyValue").Text == $"{percent}%");
            Check(Label("TransparencyError").Visibility == Visibility.Collapsed);
            Check(onTop.IsOn == top && presenter.IsAlwaysOnTop == top);
            Check(auto.IsOn == capturing && File.ReadAllText(controlFile) == leaseBefore);
        }

        CheckTransparency(0, 255, top: false, capturing: false);
        CheckTransparency(35, 166, top: false, capturing: false);
        onTop.IsOn = true;
        Check(presenter.IsAlwaysOnTop && window.Transparency.ReadAlpha() == 166);
        var leaseStart = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        toggleCapture.Toggle();
        Check(auto.IsOn);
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

        Check(Label("Ue4ssVersion").Text == "UE4SS version: 4.0.0");
        Check(Label("LogTimeZone").Text == "Log timezone: Asia/Tokyo");
        CheckTransparency(70, 77, top: true, capturing: true);
        onTop.IsOn = false;
        Check(!presenter.IsAlwaysOnTop && window.Transparency.ReadAlpha() == 77);
        CheckTransparency(0, 255, top: false, capturing: true);
        var freshMeasuredLog = measuredLog.Replace(
            "2026-09-25 11:00:00.3768019",
            DateTimeOffset.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fffffff",
                CultureInfo.InvariantCulture));
        File.WriteAllText(path,
            modernHeaderText.Replace("Asia/Tokyo", "UTC") + freshMeasuredLog);
        interval.Value = 100;
        Check(actualIntervalLabel.Text == "Measured interval: 103 ms");
        Check(stateLabel.Text == "AUTO-CAPTURE · active" &&
            HasColor(stateLabel, Colors.DarkGreen));

        File.WriteAllText(path, modernHeaderText + modernAutoLog);
        interval.Value = 2000;
        Check(stateLabel.Text == "AUTO-CAPTURE · waiting for game data" &&
            HasColor(stateLabel, Colors.SaddleBrown));
        Check(sampleLabel.Text == "Waiting for valid data");

        File.WriteAllText(path, modernHeaderText + partialModernLog);
        interval.Value = 3000;
        Check(stateLabel.Text ==
            "AUTO-CAPTURE · Waiting for a complete capture" &&
            HasColor(stateLabel, Colors.SaddleBrown));
        Check(sampleLabel.Text == "Waiting for valid data");
        Check(Label("BattleCounter").Text == "—");
        Check(Label("JumpPoints").Text == "—");
        Check(Label("QuestHeading").Text == "TRACKED QUEST · waiting for capture");
        Check(Label("QuestStep").Text == "Current step: — · index: —");

        File.WriteAllText(path, questLog);
        interval.Value = 5000;
        Check(File.ReadAllText(controlFile).StartsWith("v1 5000 "));
        Check(actualIntervalLabel.Text == "Measured interval: —");
        Check(stateLabel.Text == "AUTO-CAPTURE · waiting for game data" &&
            HasColor(stateLabel, Colors.SaddleBrown));
        Check(sampleLabel.Text ==
            $"Captured at: {DateTimeOffset.FromUnixTimeSeconds(legacyTimestamp).ToLocalTime():dd/MM HH:mm:ss}");
        toggleCapture.Toggle();
        Check(!auto.IsOn);
        Check(File.ReadAllText(controlFile).Trim() == "off");
        interval.Value = 500;

        var periodLabel = Label("BattleCounter");
        var moduloLabel = Label("BattleModulo");
        var jumpLabel = Label("JumpPoints");
        var questSummaryLabel = Label("QuestValues");

        Check(periodLabel.Text == "9");
        Check(moduloLabel.Text == "9");
        Check(jumpLabel.Text == "7");
        Check(HasColor(periodLabel, Colors.Black) &&
            HasColor(moduloLabel, Colors.Black));
        Check(Label("NextMultiple").Text == "7");
        Check(Label("QuestHeading").Text == "TRACKED QUEST");
        Check(Label("QuestTitle").Text == "TEXT_TEST (internal name; translation unavailable)");
        Check(questSummaryLabel.Text ==
            "Quest JP total: unknown\nForces generation change: unknown\nFailure on generation change: not verified");

        var knownQuestLog = translatedLog
            .Replace("QuestId = TEST_QUEST", "QuestId = Mq0300")
            .Replace("QuestStepId = Report", "QuestStepId = ReportToTiffarlResident")
            .Replace("QuestStepIndex = 3", "QuestStepIndex = 6")
            .Replace("CurrentJumpPoint = 7", "CurrentJumpPoint = 9");

        File.WriteAllText(path, knownQuestLog);
        interval.Value = 1000;

        Check(jumpLabel.Text == "9");
        Check(HasColor(periodLabel, Colors.Firebrick) &&
            HasColor(moduloLabel, Colors.Firebrick));
        Check(Label("QuestTitle").Text == "Test English Title");
        Check(Label("QuestStep").Text == "Current step: ReportToTiffarlResident · index: 6");
        Check(questSummaryLabel.Text ==
            "Quest JP total: 4\nForces generation change: not forced; check allowed\nFailure on generation change: not verified");

        // Restore the original preview fixture.
        File.WriteAllText(path, questLog);
        interval.Value = 500;

        var details = SelfTest.Control<Expander>(view, "DetailsExpander");
        var expansion = (IExpandCollapseProvider)FrameworkElementAutomationPeer.CreatePeerForElement(details)
            .GetPattern(PatternInterface.ExpandCollapse);
        Check(!details.IsExpanded);
        expansion.Expand();
        Check(details.IsExpanded && Label("QuestId").Text == "Quest ID: TEST_QUEST");
        Check(Label("TechnicalStep").Text == "Current step: Report · index: 3");
        Check(Label("MonitorVersion").Text == $"Monitor version: {BuildIdentity.Version}");
        Check(Label("GitRevision").Text == $"Git revision: {BuildIdentity.GitRevision}");
        Check(SelfTest.Control<TextBox>(view, "CaptureFile").Text == path);
        expansion.Collapse();
        Check(!details.IsExpanded);
        Check(slider.Value == 0 && window.Transparency.ReadAlpha() == 255);
        await SelfTest.RenderPreviewAsync(view, Environment.GetEnvironmentVariable("RS2_TEST_PREVIEW"));

        // Capture control failure and recovery.
        auto.IsOn = true;
        using (File.Open(controlFile, FileMode.Open,
            FileAccess.ReadWrite, FileShare.None))
        {
            interval.Value = 1000;
            Check(stateLabel.Text == "Could not configure auto-capture");
        }

        interval.Value = 500;
        Check(File.ReadAllText(controlFile).StartsWith("v1 500 "));
        Check(stateLabel.Text != "Could not configure auto-capture");

        interval.Value = 60000;
        Check(File.ReadAllText(controlFile).StartsWith("v1 60000 "));
        CheckTransparency(35, 166, top: false, capturing: true);
        // A new manual sample must reach the view on a timer tick without further input.
        var updated = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var token = jumpLabel.RegisterPropertyChangedCallback(TextBlock.TextProperty, (_, _) =>
        {
            if (jumpLabel.Text == "9") updated.TrySetResult();
        });
        try
        {
            File.WriteAllText(path, knownQuestLog);
            await updated.Task.WaitAsync(TimeSpan.FromSeconds(10));
        }
        finally { jumpLabel.UnregisterPropertyChangedCallback(TextBlock.TextProperty, token); }

        // Closing an active monitor must disable capture.
        Check(view.IsMonitoring && window.Transparency.ReadAlpha() == 166);
        window.Close();
        Check(!view.IsMonitoring && File.ReadAllText(controlFile) == "off\n");
    }
}

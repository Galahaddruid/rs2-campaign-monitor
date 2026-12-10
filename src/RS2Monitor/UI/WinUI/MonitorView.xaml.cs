using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace RS2Monitor;

public sealed partial class MonitorView : UserControl
{
    readonly CaptureController captureController;
    readonly MonitorDataSource dataSource;
    readonly QuestEventCatalog questEvents = QuestEventCatalog.Load();
    readonly DemoSnapshotSource demoSnapshots = new();
    readonly DispatcherQueueTimer timer;
    readonly bool demo;
    readonly OverlappedPresenter presenter;
    readonly WindowTransparency transparency;
    readonly Brush warning;
    readonly Brush healthy;
    readonly Brush highlight;
    readonly Brush normal;
    int intervalMs;
    bool updatingTransparency;

    internal bool IsMonitoring => timer.IsRunning;

    internal MonitorView(string path, bool demo, bool logSource, string? gameDirectory,
        OverlappedPresenter presenter, WindowTransparency transparency, Action configure)
    {
        this.demo = demo;
        this.presenter = presenter;
        this.transparency = transparency;
        captureController = new CaptureController(path, demo, logSource, gameDirectory);
        dataSource = new MonitorDataSource(path, logSource);
        InitializeComponent();
        warning = (Brush)Resources["WarningInk"];
        healthy = (Brush)Resources["HealthyInk"];
        highlight = (Brush)Resources["BattleAlertInk"];
        normal = (Brush)Resources["MetricInk"];
        MonitorVersion.Text = $"Monitor version: {BuildIdentity.Version}";
        GitRevision.Text = $"Git revision: {BuildIdentity.GitRevision}";
        CaptureFile.Text = path;
        CaptureHelp.Text = logSource ? "Press F6 in-game to capture manually" : "Reading file";
        bool available = captureController.IsAvailable;
        if (gameDirectory is not null)
        {
            GameDirectoryBox.Text = gameDirectory;
            DirectoryPanel.Visibility = Visibility.Visible;
            ChangeButton.Click += (_, _) => configure();
            if (!File.Exists(Path.Combine(Configuration.Ue4ssRoot(gameDirectory), "Mods", "RS2ConsoleProbe", "scripts", "main.lua")))
            {
                available = false;
                ShowWarning("Reader mod not found. Install RS2ConsoleProbe, then reopen the monitor.");
            }
        }
        if (!demo && !logSource)
        {
            try { Directory.CreateDirectory(Path.GetDirectoryName(path)!); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            { ShowWarning("Could not prepare folder: " + e.Message); }
        }
        AutoCapture.IsEnabled = CaptureInterval.IsEnabled = available;
        intervalMs = (int)CaptureInterval.Value;
        AutoCapture.Toggled += CaptureChanged;
        CaptureInterval.ValueChanged += IntervalChanged;
        OnTop.Toggled += OnTopToggled;
        ApplyTransparency(0, 0);
        TransparencySlider.ValueChanged += TransparencyChanged;

        timer = DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(500);
        timer.IsRepeating = true;
        timer.Tick += TimerTick;
        RefreshData();
        timer.Start();
    }

    void ShowWarning(string message)
    {
        WarningText.Text = message;
        WarningText.Visibility = Visibility.Visible;
    }

    void OnTopToggled(object sender, RoutedEventArgs args) => presenter.IsAlwaysOnTop = OnTop.IsOn;

    void TransparencyChanged(object sender, RangeBaseValueChangedEventArgs args)
    {
        if (updatingTransparency) return;
        var step = TransparencySlider.StepFrequency;
        var percent = (int)(Math.Round(args.NewValue / step, MidpointRounding.AwayFromZero) * step);
        ApplyTransparency(percent, args.OldValue);
    }

    void ApplyTransparency(int percent, double previousValue)
    {
        var result = transparency.Apply(percent);
        TransparencyValue.Text = result.Percent is int confirmed ? $"{confirmed}%" : "Unknown";
        TransparencyError.Text = result.Error ?? "";
        TransparencyError.Visibility = result.Error is null ? Visibility.Collapsed : Visibility.Visible;

        var thumbValue = result.Percent ?? previousValue;
        if (TransparencySlider.Value == thumbValue) return;
        // Synchronizing the thumb after recovery must not trigger another native attempt.
        updatingTransparency = true;
        try { TransparencySlider.Value = thumbValue; }
        finally { updatingTransparency = false; }
    }

    void IntervalChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        // An empty NumberBox has a NaN value. Keep the last valid integer request.
        var value = double.IsFinite(args.NewValue)
            ? (int)Math.Clamp(Math.Round(args.NewValue), sender.Minimum, sender.Maximum)
            : intervalMs;
        var changed = value != intervalMs;
        intervalMs = value;
        if (sender.Value != value) sender.Value = value;
        if (changed) RefreshData(force: true);
    }

    void CaptureChanged(object sender, RoutedEventArgs args) => RefreshData(force: true);
    void TimerTick(DispatcherQueueTimer sender, object args) => RefreshData();

    void RefreshData(bool force = false)
    {
        var enabled = AutoCapture.IsOn;
        captureController.Update(enabled, intervalMs, force);
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        Snapshot? snapshot;
        if (demo)
        {
            snapshot = demoSnapshots.Next(now);
            StateText.Text = "DEMO · simulated values";
            StateText.Foreground = warning;
        }
        else
        {
            var result = dataSource.Poll(now, intervalMs, enabled, captureController.Error);
            snapshot = result.Snapshot;
            StateText.Text = result.StatusText;
            StateText.Foreground = result.IsHealthy ? healthy : warning;
            CaptureHelp.Text = enabled ? $"Requested interval: {intervalMs} ms · F6 remains available" :
                "Press F6 in-game to capture manually";
        }
        var display = MonitorDisplayData.Create(snapshot, questEvents);
        BattleCounter.Text = snapshot?.PeriodBattles?.ToString() ?? "—";
        JumpPoints.Text = snapshot?.CurrentJumpPoint?.ToString() ?? "—";
        BattleModulo.Text = snapshot?.BattleMod16?.ToString() ?? "—";
        BattleCounter.Foreground = BattleModulo.Foreground = display.HighlightBattleCounter ? highlight : normal;
        NextMultiple.Text = snapshot?.BattlesToNextMultiple16?.ToString() ?? "—";
        SampleTime.Text = display.SampleTime;
        ActualInterval.Text = display.ActualInterval;
        QuestHeading.Text = display.QuestHeading;
        QuestTitle.Text = display.QuestTitle;
        QuestValues.Text = display.QuestValues;
        var quest = snapshot?.Quest;
        QuestId.Text = $"Quest ID: {quest?.Id ?? "—"}";
        QuestStep.Text = TechnicalStep.Text =
            $"Current step: {quest?.StepId ?? "—"} · index: {quest?.StepIndex?.ToString() ?? "—"}";
        Ue4ssVersion.Text = $"UE4SS version: {(demo ? "n/a" : dataSource.Ue4ssVersion)}";
        LogTimeZone.Text = $"Log timezone: {(demo ? "n/a" : dataSource.LogTimeZone)}";
    }

    internal void Stop()
    {
        timer.Stop();
        timer.Tick -= TimerTick;
        AutoCapture.Toggled -= CaptureChanged;
        OnTop.Toggled -= OnTopToggled;
        TransparencySlider.ValueChanged -= TransparencyChanged;
        CaptureInterval.ValueChanged -= IntervalChanged;
        captureController.Stop(AutoCapture.IsOn);
    }
}

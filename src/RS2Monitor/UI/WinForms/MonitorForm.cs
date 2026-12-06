using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Reflection;

namespace RS2Monitor;

internal sealed class MonitorForm : Form
{
    readonly Label state = new() { AutoSize = true };
    readonly Label values = new() { AutoSize = true, Font = new Font("Segoe UI", 18), Margin = new Padding(0, 16, 0, 0) };
    readonly Label battleCounter = new() { AutoSize = true, Font = new Font("Segoe UI", 18), Margin = new Padding(0, 16, 0, 0) };
    readonly Label battleModulo = new() { AutoSize = true, Font = new Font("Segoe UI", 18), Margin = new Padding(0, 12, 0, 0) };
    readonly Label nextMultiple = new() { AutoSize = true };
    readonly Label questHeading = new() { AutoSize = true, Margin = new Padding(0, 20, 0, 4) };
    readonly Label questTitle = new() { AutoSize = true, Font = new Font("Segoe UI", 13, FontStyle.Bold), MaximumSize = new Size(620, 0) };
    readonly Label sampleTime = new() { AutoSize = true };
    readonly Label actualInterval = new() { AutoSize = true };
    readonly Label technicalValues = new() { AutoSize = true, MaximumSize = new Size(610, 0) };
    readonly CheckBox autoCapture = new() { Text = "Auto-capture", AutoSize = true };
    readonly NumericUpDown captureInterval = new() { Minimum = 100, Maximum = 60000, Increment = 100, Value = 500, Width = 100 };
    readonly Label captureHelp = new() { AutoSize = true };
    readonly string? controlPath;
    string? controlError;
    long lastLease;
    readonly Label questValues = new() { AutoSize = true, MaximumSize = new Size(620, 0), Margin = new Padding(0, 6, 0, 16) };
    readonly System.Windows.Forms.Timer timer = new() { Interval = 500 };
    readonly Reader reader;
    readonly QuestEventCatalog questEvents = QuestEventCatalog.Load();
    readonly bool demo;
    long ticks;
    public MonitorForm(string path, bool demo, bool logSource = false, string? gameDirectory = null, Action? configure = null)
    {
        this.demo = demo;
        controlPath = !demo && logSource
            ? Path.Combine(
                Configuration.CaptureControlDirectory(path, gameDirectory),
                "RS2-auto-capture.txt")
            : null;
        reader = new Reader(path, logSource);
        Text = $"RS2 · Campaign Monitor · Lilychic {BuildIdentity.Version}";
        ClientSize = new Size(700, 680);
        MinimumSize = new Size(660, 620);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 11);
        var layout = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, Padding = new Padding(24), AutoScroll = true };
        layout.Controls.Add(new Label { Text = "REVENGE OF THE SEVEN", AutoSize = true, Font = new Font("Segoe UI", 15, FontStyle.Bold) });
        layout.Controls.Add(state);
        var captureControls = new FlowLayoutPanel { AutoSize = true, WrapContents = false,
            Margin = new Padding(0, 8, 0, 0) };
        captureControls.Controls.Add(autoCapture);
        captureControls.Controls.Add(captureInterval);
        captureControls.Controls.Add(new Label { Text = "ms", AutoSize = true, Margin = new Padding(4, 5, 0, 0) });
        autoCapture.Enabled = captureInterval.Enabled = controlPath is not null;
        if (gameDirectory is not null && !File.Exists(Path.Combine(Configuration.Ue4ssRoot(gameDirectory), "Mods", "RS2ConsoleProbe", "scripts", "main.lua")))
        {
            autoCapture.Enabled = captureInterval.Enabled = false;
            layout.Controls.Add(new Label { Text = "Reader mod not found. Install RS2ConsoleProbe, then reopen the monitor.",
                AutoSize = true, MaximumSize = new Size(610, 0), ForeColor = Color.DarkOrange });
        }
        autoCapture.CheckedChanged += (_, _) => { UpdateCaptureControl(true); RefreshData(); };
        captureInterval.ValueChanged += (_, _) => { UpdateCaptureControl(true); RefreshData(); };
        layout.Controls.Add(captureControls);
        layout.Controls.Add(battleCounter);
        layout.Controls.Add(values);
        layout.Controls.Add(battleModulo);
        layout.Controls.Add(nextMultiple);
        layout.Controls.Add(questHeading);
        layout.Controls.Add(questTitle);
        layout.Controls.Add(questValues);
        var onTop = new CheckBox { Text = "Keep window on top", AutoSize = true };
        onTop.CheckedChanged += (_, _) => TopMost = onTop.Checked;
        layout.Controls.Add(onTop);
        captureHelp.Text = logSource ? "Press F6 in-game to capture manually" : "Reading file";
        layout.Controls.Add(captureHelp);
        layout.Controls.Add(sampleTime);
        layout.Controls.Add(actualInterval);
        if (gameDirectory is not null)
        {
            layout.Controls.Add(new Label { Text = "Game directory", AutoSize = true, Margin = new Padding(0, 12, 0, 0) });
            var directoryRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            directoryRow.Controls.Add(new TextBox { Text = gameDirectory, ReadOnly = true, Width = 490 });
            var change = new Button { Text = "Change…", AutoSize = true };
            change.Click += (_, _) => configure?.Invoke();
            directoryRow.Controls.Add(change);
            layout.Controls.Add(directoryRow);
        }
        var detailsToggle = new Button { Text = "▶ Technical details", AutoSize = true,
            Margin = new Padding(0, 12, 0, 4), AccessibleName = "Show technical details" };
        var details = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.TopDown, WrapContents = false, Visible = false,
            Margin = new Padding(0), Padding = new Padding(0, 4, 0, 8) };
        details.Controls.Add(technicalValues);
        details.Controls.Add(new Label { Text = "Capture file", AutoSize = true });
        details.Controls.Add(new TextBox { Text = path, ReadOnly = true, Width = 610 });
        detailsToggle.Click += (_, _) =>
        {
            details.Visible = !details.Visible;
            detailsToggle.Text = details.Visible ? "▼ Technical details" : "▶ Technical details";
            detailsToggle.AccessibleName = details.Visible ? "Hide technical details" : "Show technical details";
        };
        layout.Controls.Add(detailsToggle);
        layout.Controls.Add(details);
        Controls.Add(layout);
        if (!demo && !logSource)
        {
            try { Directory.CreateDirectory(Path.GetDirectoryName(path)!); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            { MessageBox.Show("Could not prepare folder: " + e.Message); }
        }
        timer.Tick += (_, _) => RefreshData();
        RefreshData();
        timer.Start();
    }
    void UpdateCaptureControl(bool force = false)
    {
        if (controlPath is null) return;
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (!force && (!autoCapture.Checked || now == lastLease)) return;
        try
        {
            File.WriteAllText(controlPath, autoCapture.Checked ? $"v1 {(int)captureInterval.Value} {now + 5}\n" : "off\n");
            lastLease = now;
            controlError = null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        { controlError = "Could not configure auto-capture"; }
    }
    void RefreshData()
    {
        UpdateCaptureControl();
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        Snapshot? s;
        if (demo)
        {
            s = new Snapshot(2, ++ticks, now, "ok", ticks / 4, 41 + ticks / 4, 7, 6, 7);
            state.Text = "DEMO · simulated values";
            state.ForeColor = Color.DarkOrange;
        }
        else
        {
            reader.Poll();
            s = reader.Last;
            var fresh = reader.IsFresh(now, Math.Max(3, (double)captureInterval.Value / 1000 + 2));
            var manual = s?.Mode == "manual";
            state.Text = manual ? "MANUAL CAPTURE · press F6 in-game to update" : !fresh ? "NO CURRENT DATA · " + (reader.Error ?? "capture stopped") :
                reader.Error ?? s?.Status switch
                {
                    "ok" => "LIVE",
                    "unavailable" => "Connected · waiting for game state",
                    _ => "Connected · Lua reader error"
                };
            state.ForeColor = !manual && fresh && reader.Error is null && s?.Status == "ok" ? Color.DarkGreen : Color.DarkOrange;
            if ((!manual && !fresh) || s?.Status != "ok") s = null;
            if (autoCapture.Checked)
            {
                var active = fresh && reader.Error is null && s?.Mode == "automatic";

                state.Text = controlError ?? (active
                    ? "AUTO-CAPTURE · active"
                    : "AUTO-CAPTURE · " + (reader.Error ?? "waiting for game data"));

                state.ForeColor = controlError is null && active
                    ? Color.DarkGreen
                    : Color.DarkOrange;
            }
            captureHelp.Text = autoCapture.Checked ? $"Requested interval: {captureInterval.Value} ms · F6 remains available" :
                "Press F6 in-game to capture manually";
        }
        static string N(long? n) => n?.ToString() ?? "—";
        battleCounter.Text = $"Period battles:  {N(s?.PeriodBattles)}";
        values.Text = $"Jump Points:  {N(s?.CurrentJumpPoint)}";
        battleModulo.Text = $"Battles % 16:  {N(s?.BattleMod16)}";
        battleCounter.ForeColor = battleModulo.ForeColor = s?.HighlightBattleCounter == true ? Color.Red : Color.Black;
        nextMultiple.Text = $"Until next multiple of 16:  {N(s?.BattlesToNextMultiple16)}";
        sampleTime.Text = s is null ? "Waiting for valid data" :
            s.TimestampUtcMilliseconds is long ms
                ? $"Captured at: {DateTimeOffset.FromUnixTimeMilliseconds(ms).ToLocalTime():dd/MM HH:mm:ss.ff}"
                : $"Captured at: {DateTimeOffset.FromUnixTimeSeconds(s.TimestampUtc).ToLocalTime():dd/MM HH:mm:ss}";
        actualInterval.Text = s?.CaptureIntervalMs is long measuredMs
            ? $"Measured interval: {measuredMs} ms"
            : "Measured interval: —";
        var q = s?.Quest;
        var questEvent = questEvents.Lookup(q);
        var heading = q?.Status switch
        {
            "captured" => "TRACKED QUEST",
            "no-tracked-quest" or "target-unresolved" => "TRACKED QUEST · target not identified",
            "subsystem-unavailable" => "TRACKED QUEST · quest system unavailable",
            _ => "TRACKED QUEST · waiting for capture"
        };
        questHeading.Text = heading;
        questTitle.Text = q?.DisplayTitle ?? "unavailable";
        technicalValues.Text = $"Quest ID: {q?.Id ?? "—"}" +
            $"\nCurrent step: {q?.StepId ?? "—"} · index: {q?.StepIndex?.ToString() ?? "—"}" +
            $"\nMonitor version: {BuildIdentity.Version}" +
            $"\nGit revision: {BuildIdentity.GitRevision}" +
            $"\nUE4SS version: {(demo ? "n/a" : reader.Ue4ssVersion)}" +
            $"\nLog timezone: {(demo ? "n/a" : reader.LogTimeZone)}";
        questValues.Text = $"Quest JP total: {FormatQuestTotal(questEvent)}" +
            $"\nForces generation change: {questEvent?.GenerationEffect ?? "unknown"}" +
            $"\nFailure on generation change: {questEvent?.GenerationFailureNote ?? "not verified"}";
    }
    static string FormatQuestTotal(QuestEventSummary? summary)
    {
        if (summary is null) return "unknown";
        return string.IsNullOrWhiteSpace(summary.TotalNote)
            ? summary.TotalPoints.ToString()
            : $"{summary.TotalPoints} ({summary.TotalNote})";
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Dispose();
            if (autoCapture.Checked && controlPath is not null)
            {
                try { File.WriteAllText(controlPath, "off\n"); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            }
        }
        base.Dispose(disposing);
    }
}

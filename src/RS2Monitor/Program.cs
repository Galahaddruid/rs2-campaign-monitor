using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Reflection;

namespace RS2Monitor;

internal static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        if (args.Contains("--self-test")) return SelfTest.Run();
        if (args.Length == 0)
        {
            Application.Run(new MonitorApplication());
            return 0;
        }
        var useLog = !args.Contains("--file");
        var index = Array.IndexOf(args, useLog ? "--log" : "--file");
        if (index >= 0 && index + 1 == args.Length)
        {
            MessageBox.Show("Provide a path after --file or --log.");
            return 1;
        }
        if (index < 0 && !args.Contains("--demo"))
        { MessageBox.Show("Use no arguments for normal setup, or --demo, --log <path>, --file <path>."); return 1; }
        var path = index >= 0 ? Path.GetFullPath(args[index + 1]) : Path.Combine(Path.GetTempPath(), "rs2-demo.json");
        Application.Run(new MonitorForm(path, args.Contains("--demo"), useLog));
        return 0;
    }
}

public sealed record Snapshot(
    [property: JsonRequired] int SchemaVersion,
    [property: JsonRequired] long Sequence,
    [property: JsonRequired] long TimestampUtc,
    [property: JsonRequired] string Status,
    [property: JsonRequired] long? PeriodBattles,
    [property: JsonRequired] long? TotalBattles,
    [property: JsonRequired] long? CurrentJumpPoint,
    [property: JsonRequired] long? PreJumpPoint,
    [property: JsonRequired] long? TotalJumpPoint)
{
    public string Mode { get; init; } = "automatic";
    public QuestSnapshot? Quest { get; init; }
    public long? TimestampUtcMilliseconds { get; init; }
    public long? CaptureIntervalMs { get; init; }
    public long? BattleMod16 => PeriodBattles % 16;
    public bool HighlightBattleCounter => CurrentJumpPoint is >= 8 and <= 14 &&
        BattleMod16 is long remainder && remainder <= CurrentJumpPoint;
    public long? BattlesToNextMultiple16 => PeriodBattles is long n ? 16 - n % 16 : null;
    public static Snapshot Parse(string json)
    {
        var s = JsonSerializer.Deserialize<Snapshot>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new JsonException("Empty JSON.");
        if (s.SchemaVersion != 2 || s.Mode is not ("automatic" or "manual") || s.Sequence < 0 || s.TimestampUtc < 0 || s.TimestampUtc > 253402300799 ||
            (s.TimestampUtcMilliseconds is long ms &&
                (ms < 0 || ms > 253402300799999 || ms / 1000 != s.TimestampUtc)) ||
            (s.CaptureIntervalMs is long interval &&
                (interval < 0 || s.Mode != "automatic")) ||
            s.Status is not ("ok" or "unavailable" or "error") ||
            s.PeriodBattles < 0 || s.TotalBattles < 0 || s.PeriodBattles > s.TotalBattles ||
            s.CurrentJumpPoint < 0 || s.PreJumpPoint < 0 || s.TotalJumpPoint < 0 ||
            (s.Status == "ok" && (s.PeriodBattles is null || s.TotalBattles is null ||
                s.CurrentJumpPoint is null || s.PreJumpPoint is null || s.TotalJumpPoint is null)))
            throw new JsonException("Invalid telemetry or incompatible version.");
        return s;
    }
}

public sealed record QuestSnapshot(string? Status, string? Id, string? TitleId, string? StepId, int? StepIndex)
{
    public string? LocalizedTitle { get; init; }
    public string? TakeoverPolicy { get; init; }
    public string DisplayTitle => !string.IsNullOrWhiteSpace(LocalizedTitle) ? LocalizedTitle :
        !string.IsNullOrWhiteSpace(TitleId) ? TitleId + " (internal name; translation unavailable)" : "unavailable";
}

public sealed record QuestEventOccurrence
{
    public string? EventId { get; init; }
    public string? EnteringSection { get; init; }
    public string[] TriggerFromSections { get; init; } = [];
    public int? JumpPoints { get; init; }
    public string? JumpType { get; init; }
}

public sealed record QuestEventEntry
{
    public QuestEventOccurrence[] Events { get; init; } = [];
    public int TotalUniqueJumpPoints { get; init; }
    public string? TotalNote { get; init; }
    public string? GenerationFailureNote { get; init; }
}

public sealed record QuestEventFile
{
    public Dictionary<string, QuestEventEntry> Quests { get; init; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed record QuestEventSummary(int NextStepPoints, int TotalPoints, string GenerationEffect, string? TotalNote, string? GenerationFailureNote);

internal sealed class QuestEventCatalog
{
    readonly Dictionary<string, QuestEventEntry> quests;
    QuestEventCatalog(Dictionary<string, QuestEventEntry> quests) => this.quests = quests;
    public static QuestEventCatalog Load()
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "quest-event-index.json");
            var data = JsonSerializer.Deserialize<QuestEventFile>(File.ReadAllText(path),
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            return new QuestEventCatalog(data?.Quests ?? new(StringComparer.OrdinalIgnoreCase));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return new QuestEventCatalog(new(StringComparer.OrdinalIgnoreCase));
        }
    }
    public QuestEventSummary? Lookup(QuestSnapshot? quest)
    {
        if (quest?.Id is null || quest.StepId is null || !quests.TryGetValue(quest.Id, out var entry)) return null;
        var rewards = entry.Events
            .Where(item => item.TriggerFromSections.Contains(quest.StepId, StringComparer.OrdinalIgnoreCase))
            .GroupBy(item => item.EventId, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .ToArray();
        var points = rewards.Sum(item => item.JumpPoints ?? 0);
        var generation = points == 0 ? "not at this step" :
            rewards.Any(item => item.JumpType == "AllowPeriodJump") ? "not forced; check allowed" : "no";
        return new QuestEventSummary(points, entry.TotalUniqueJumpPoints, generation, entry.TotalNote, entry.GenerationFailureNote);
    }
}

internal static class BuildIdentity
{
    static readonly string[] versionParts =
        Application.ProductVersion.Split('+', 2);

    public static string Version => versionParts[0];

    public static string WorkingTreeState { get; } =
        Assembly.GetExecutingAssembly()
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute => attribute.Key == "WorkingTreeState")
            ?.Value ?? "unknown";

    public static string GitRevision
    {
        get
        {
            if (versionParts.Length < 2)
                return "unknown";

            var revision = versionParts[1];

            if (!Regex.IsMatch(revision, @"\A[0-9a-fA-F]{7,64}\z"))
                return "unknown";

            return revision[..7] + (WorkingTreeState switch
            {
                "clean" => "",
                "dirty" => " (dirty)",
                _ => " (state unknown)"
            });
        }
    }
}

internal sealed record ProbeLogHeader(string? Version, string? TimeZoneId)
{
    public static ProbeLogHeader Parse(string contents)
    {
        var version = Regex.Match(contents,
            @"(?m)^\[[^\r\n\]]+\] UE4SS - v(?<version>\S+)");

        var timezone = Regex.Match(contents,
            @"(?m)^\[[^\r\n\]]+\] Timezone: (?<zone>\S+)");

        return new ProbeLogHeader(
            version.Success ? version.Groups["version"].Value : null,
            timezone.Success ? timezone.Groups["zone"].Value : null);
    }

    public TimeZoneInfo? ResolveTimeZone()
    {
        if (TimeZoneId is not null)
            return TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId);

        if (Version == "3.0.1")
            return TimeZoneInfo.Utc;

        return null;
    }

    public string TimeZoneLabel => TimeZoneId ??
        (Version == "3.0.1"
            ? "UTC (legacy)"
            : "Not declared (format-based fallback)");
}

internal static class ProbeLog
{
    public static Snapshot? Parse(string contents, TimeZoneInfo? timeZone = null)
    {
        // Only complete F6 captures. Ignore partial trailing writes and old runs.
        var ready = contents.LastIndexOf("[RS2Probe] READY", StringComparison.Ordinal);
        if (ready >= 0) contents = contents[ready..];
        var blocks = Regex.Matches(contents,
            @"\[(?<date>\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2})(?<fraction>\.\d{1,7})?\] \[Lua\] \[RS2Probe\] --- capture[^\r\n]*\r?\n(?<body>.*?)\[RS2Probe\] --- end capture ---",
            RegexOptions.Singleline);
        if (blocks.Count == 0) return null;
        var block = blocks[^1];
        var numbers = new Dictionary<string, long>();
        foreach (Match field in Regex.Matches(block.Groups["body"].Value,
            @"\[RS2Probe\] (?<key>PeriodBattleCount|TotalBattleCount|CurrentJumpPoint|PreJumpPoint|TotalJumpPoint) = (?<value>\d+)\r?\n"))
        {
            if (!long.TryParse(field.Groups["value"].Value, out var value)) return null;
            numbers[field.Groups["key"].Value] = value;
        }
        if (numbers.Count != 5) return null;
        var fraction = block.Groups["fraction"];

        timeZone ??= fraction.Success
            ? TimeZoneInfo.Local
            : TimeZoneInfo.Utc;

        var timestamp = block.Groups["date"].Value + fraction.Value;
        var format = fraction.Success
            ? "yyyy-MM-dd HH:mm:ss.FFFFFFF"
            : "yyyy-MM-dd HH:mm:ss";

        if (!DateTime.TryParseExact(timestamp, format,
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var wallTime))
            return null;

        if (timeZone.IsInvalidTime(wallTime) || timeZone.IsAmbiguousTime(wallTime))
            throw new FormatException("Ambiguous or invalid log timestamp.");

        var time = new DateTimeOffset(
            TimeZoneInfo.ConvertTimeToUtc(wallTime, timeZone));
        string? QuestField(string key)
        {
            var match = Regex.Match(block.Groups["body"].Value, @"\[RS2Probe\] " + Regex.Escape(key) + @" = (?<value>[^\r\n]*)");
            return match.Success ? match.Groups["value"].Value.Trim() : null;
        }
        var questStatus = QuestField("QuestStatus");
        var quest = questStatus is null ? null : new QuestSnapshot(questStatus,
            QuestField("QuestId"), QuestField("QuestTitleId"), QuestField("QuestStepId"),
            int.TryParse(QuestField("QuestStepIndex"), out var step) ? step : null)
            { LocalizedTitle = QuestField("QuestTitleLocalized"), TakeoverPolicy = QuestField("QuestTakeoverName") };
        var mode = QuestField("CaptureMode") == "automatic" ? "automatic" : "manual";
        long? measuredInterval = mode == "automatic" &&
            long.TryParse(QuestField("CaptureIntervalMs"), NumberStyles.None,
                CultureInfo.InvariantCulture, out var intervalMs)
            ? intervalMs : null;

        var snapshot = new Snapshot(2, block.Index, time.ToUnixTimeSeconds(), "ok",
            numbers["PeriodBattleCount"], numbers["TotalBattleCount"], numbers["CurrentJumpPoint"],
            numbers["PreJumpPoint"], numbers["TotalJumpPoint"])
        {
            Mode = mode,
            Quest = quest,
            TimestampUtcMilliseconds = fraction.Success ? time.ToUnixTimeMilliseconds() : null,
            CaptureIntervalMs = measuredInterval
        };
        return Snapshot.Parse(JsonSerializer.Serialize(snapshot));
    }
}

internal sealed class Reader(string path, bool logSource = false)
{
    public Snapshot? Last { get; private set; }
    public ProbeLogHeader Header { get; private set; } = new(null, null);
    public string Ue4ssVersion => logSource ? Header.Version ?? "unknown" : "n/a";
    public string LogTimeZone => logSource ? Header.TimeZoneLabel : "n/a";

    readonly Stopwatch changed = Stopwatch.StartNew();
    public string? Error { get; private set; }

    public void Poll()
    {
        Header = new(null, null);

        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);

            if (!logSource && stream.Length > 16384)
                throw new IOException("File exceeds 16 KB.");

            TimeZoneInfo? timeZone = null;

            if (logSource)
            {
                // Read a bounded header for loader metadata.
                var buffer = new byte[16384];
                var count = stream.ReadAtLeast(buffer, buffer.Length,
                    throwOnEndOfStream: false);

                Header = ProbeLogHeader.Parse(
                    System.Text.Encoding.UTF8.GetString(buffer, 0, count));

                timeZone = Header.ResolveTimeZone();

                // Read only a bounded tail for capture data.
                stream.Seek(Math.Max(0, stream.Length - 131072), SeekOrigin.Begin);
            }

            using var reader = new StreamReader(stream);
            var contents = reader.ReadToEnd();

            var next = logSource
                ? ProbeLog.Parse(contents, timeZone)
                : Snapshot.Parse(contents);

            if (next is null)
            {
                Last = null;
                Error = "Waiting for a complete capture";
                return;
            }

            if (Last is null || next.Sequence != Last.Sequence ||
                next.TimestampUtc != Last.TimestampUtc ||
                next.TimestampUtcMilliseconds != Last.TimestampUtcMilliseconds)
                changed.Restart();

            Last = next;
            Error = null;
        }
        catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            Last = null;
            Error = $"Unsupported log timezone: {Header.TimeZoneId}";
        }
        catch (FormatException e)
        {
            Last = null;
            Error = e.Message;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        { Error = e is FileNotFoundException or DirectoryNotFoundException ? "Waiting for the game log" : "Incomplete or unavailable data"; }
    }
    public bool IsFresh(long now, double maxAge = 3) => Last is not null && changed.Elapsed.TotalSeconds <= maxAge &&
        now - Last.TimestampUtc <= maxAge && now - Last.TimestampUtc >= -2;
}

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

            Check(actualIntervalLabel.Text == "Measured interval: —");

            Check(sampleLabel.Text ==
                $"Captured at: {DateTimeOffset.FromUnixTimeSeconds(legacyTimestamp).ToLocalTime():dd/MM HH:mm:ss}");

            File.WriteAllText(path, modernHeaderText + modernLog);

            var captureControls = layout.Controls.OfType<FlowLayoutPanel>().First();
            var auto = captureControls.Controls.OfType<CheckBox>().Single();
            var interval = captureControls.Controls.OfType<NumericUpDown>().Single();
            var controlFile = Path.Combine(testDirectory, "RS2-auto-capture.txt");
            Check(!auto.Checked && interval.Value == 500);
            auto.Checked = true;
            Check(File.ReadAllText(controlFile).StartsWith("v1 500 "));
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

            File.WriteAllText(path, questLog);
            interval.Value = 5000;
            Check(File.ReadAllText(controlFile).StartsWith("v1 5000 "));
            Check(actualIntervalLabel.Text == "Measured interval: —");
            auto.Checked = false;
            Check(File.ReadAllText(controlFile).Trim() == "off");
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
            form.Close();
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

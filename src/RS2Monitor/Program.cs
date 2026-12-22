using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Globalization;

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
    public int? YearsCount { get; init; }
    public int? CurrentYear => YearsCount is >= 1000 ? YearsCount : null;
    public int? NPCGeneration => (CurrentYear - 1000) / 32;
    public long? NextGenerationYear => 1000L + (NPCGeneration + 1) * 32L;
    public long? YearsRemaining => NextGenerationYear - CurrentYear;
    public int? GenerationCount { get; init; }
    public int? TotalVictories { get; init; }
    public int? TotalEscapes { get; init; }
    public int? TotalDefeats { get; init; }
    public int? EnemyStrengthPoints { get; init; }
    public int? EnemyLevel { get; init; }
    public int? CurrentLevelEnemyForcePoint { get; init; }
    public int? NextLevelEnemyForcePoint { get; init; }
    public int? MaxEnemyForcePoint { get; init; }
    public int? GameDifficultyType { get; init; }
    public int? MinEnemyForceLevel { get; init; }
    public int? MaxEnemyForceLevel { get; init; }
    public string? LastTargetId { get; init; }
    public QuestSnapshot? Quest { get; init; }
    public long? BattleMod16 => PeriodBattles % 16;
    public bool HighlightBattleCounter => CurrentJumpPoint is >= 8 and <= 14 &&
        BattleMod16 is long remainder && remainder <= CurrentJumpPoint;
    public long? BattlesToNextMultiple16 => PeriodBattles is long n ? 16 - n % 16 : null;
    public static Snapshot Parse(string json)
    {
        var s = JsonSerializer.Deserialize<Snapshot>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new JsonException("Empty JSON.");
        if (s.SchemaVersion != 2 || s.Mode is not ("automatic" or "manual") || s.Sequence < 0 || s.TimestampUtc < 0 || s.TimestampUtc > 253402300799 ||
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
    readonly string? localizedTitle;
    public string? LocalizedTitle
    {
        get => localizedTitle;
        init => localizedTitle = string.IsNullOrWhiteSpace(value) ||
            value.Contains("<MISSING STRING TABLE ENTRY>", StringComparison.OrdinalIgnoreCase) ? null : value;
    }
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

internal static class ProbeLog
{
    public static Snapshot? Parse(string contents) => Captures(contents).LastOrDefault();

    public static IEnumerable<Snapshot?> Captures(string contents, long offset = 0)
    {
        // Only complete F6 captures. Ignore partial trailing writes and old runs.
        var ready = contents.LastIndexOf("[RS2Probe] READY", StringComparison.Ordinal);
        if (ready >= 0) { contents = contents[ready..]; offset += ready; }
        var blocks = Regex.Matches(contents,
            @"\[(?<date>\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2})\] \[Lua\] \[RS2Probe\] --- capture[^\r\n]*\r?\n(?<body>(?:(?!\[RS2Probe\] --- capture ).)*?)\[RS2Probe\] --- end capture ---",
            RegexOptions.Singleline);
        foreach (Match block in blocks)
        {
            Snapshot? sample;
            try { sample = ParseBlock(block, offset); }
            catch (JsonException) { sample = null; }
            yield return sample;
        }
    }

    static Snapshot? ParseBlock(Match block, long offset)
    {
        var numbers = new Dictionary<string, long>();
        foreach (Match field in Regex.Matches(block.Groups["body"].Value,
            @"\[RS2Probe\] (?<key>PeriodBattleCount|TotalBattleCount|CurrentJumpPoint|PreJumpPoint|TotalJumpPoint) = (?<value>\d+)\r?\n"))
        {
            if (!long.TryParse(field.Groups["value"].Value, out var value)) return null;
            numbers[field.Groups["key"].Value] = value;
        }
        if (numbers.Count != 5) return null;
        if (!DateTimeOffset.TryParseExact(block.Groups["date"].Value, "yyyy-MM-dd HH:mm:ss",
            CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var time)) return null;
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
        int? Optional(string key) => int.TryParse(QuestField(key), NumberStyles.None,
            CultureInfo.InvariantCulture, out var n) ? n : null;
        var snapshot = new Snapshot(2, offset + block.Index, time.ToUnixTimeSeconds(), "ok",
            numbers["PeriodBattleCount"], numbers["TotalBattleCount"], numbers["CurrentJumpPoint"],
            numbers["PreJumpPoint"], numbers["TotalJumpPoint"]) { Mode = QuestField("CaptureMode") == "automatic" ? "automatic" : "manual", Quest = quest,
            YearsCount = Optional("YearsCount"), GenerationCount = Optional("GenerationCount"),
            TotalVictories = Optional("TotalBattleWinCount"), TotalEscapes = Optional("TotalBattleEscapeCount"),
            TotalDefeats = Optional("TotalBattleLoseCount"), EnemyStrengthPoints = Optional("EnemyForcePoint"),
            EnemyLevel = Optional("EnemyForceLevel"), LastTargetId = QuestField("QuestLastTargetId"),
            CurrentLevelEnemyForcePoint = Optional("CurrentLevelEnemyForcePoint"),
            NextLevelEnemyForcePoint = Optional("NextLevelEnemyForcePoint"),
            MaxEnemyForcePoint = Optional("MaxEnemyForcePoint"),
            GameDifficultyType = Optional("GameDifficultyType"),
            MinEnemyForceLevel = Optional("MinEnemyForceLevel"),
            MaxEnemyForceLevel = Optional("MaxEnemyForceLevel") };
        return Snapshot.Parse(JsonSerializer.Serialize(snapshot));
    }
}

internal sealed class Reader(string path, bool logSource = false)
{
    public Snapshot? Last { get; private set; }
    readonly Stopwatch changed = Stopwatch.StartNew();
    public string? Error { get; private set; }
    long position;
    DateTime created;
    bool initialized;
    string partial = "";
    readonly System.Text.Decoder decoder = System.Text.Encoding.UTF8.GetDecoder();
    public event Action<Snapshot>? Captured;
    readonly Dictionary<string, string> titles = new();

    void Accept(Snapshot? sample, bool notify)
    {
        if (sample?.Quest is { Id: { Length: > 0 } id } quest)
        {
            if (quest.LocalizedTitle is string title) titles[id] = title;
            else if (titles.TryGetValue(id, out var cached))
                sample = sample with { Quest = quest with { LocalizedTitle = cached } };
        }
        Last = sample;
        Error = sample is null ? "Waiting for a complete capture" : null;
        changed.Restart();
        if (notify && sample?.Status == "ok") Captured?.Invoke(sample);
    }

    public void Poll()
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (!logSource)
            {
                if (stream.Length > 16384) throw new IOException("File exceeds 16 KB.");
                using var reader = new StreamReader(stream);
                var sample = Snapshot.Parse(reader.ReadToEnd());
                if (sample != Last) Accept(sample, initialized);
                initialized = true;
                Error = null;
                return;
            }
            // Consume every new block once, including multiple F6 presses in one poll.
            var creation = File.GetCreationTimeUtc(path);
            bool reset = !initialized || creation != created || stream.Length < position;
            if (reset)
            {
                position = !initialized ? Math.Max(0, stream.Length - 131072) : 0;
                created = creation;
                titles.Clear();
                decoder.Reset();
                partial = "";
                Last = null;
            }
            stream.Position = position;
            if (stream.Length == position) { initialized = true; return; }
            var buffer = new byte[16384];
            var chars = new char[buffer.Length + 2];
            const string end = "[RS2Probe] --- end capture ---";
            long limit = stream.Length;
            while (position < limit)
            {
                int count = stream.Read(buffer, 0, (int)Math.Min(limit - position, buffer.Length));
                if (count == 0) break;
                position += count;
                partial += new string(chars, 0, decoder.GetChars(buffer, 0, count, chars, 0));
                var ready = partial.LastIndexOf("[RS2Probe] READY", StringComparison.Ordinal);
                if (ready >= 0)
                {
                    titles.Clear();
                    Last = null;
                    partial = partial[(ready + "[RS2Probe] READY".Length)..];
                }
                var last = partial.LastIndexOf(end, StringComparison.Ordinal);
                if (last >= 0)
                {
                    var complete = partial[..(last + end.Length)];
                    foreach (var sample in ProbeLog.Captures(complete, position - partial.Length))
                        Accept(sample, initialized);
                    partial = partial[complete.Length..];
                }
                if (partial.Length > 262144) partial = partial[^131072..];
            }
            initialized = true;
            Error = Last is null ? "Waiting for a complete capture" : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        { if (logSource) { Last = null; created = default; initialized = true; } Error = e is FileNotFoundException or DirectoryNotFoundException ? "Waiting for the game log" : "Incomplete or unavailable data"; }
    }
    public bool IsFresh(long now, double maxAge = 3) => Last is not null && changed.Elapsed.TotalSeconds <= maxAge &&
        now - Last.TimestampUtc <= maxAge && now - Last.TimestampUtc >= -2;
}

internal sealed class MonitorForm : Form
{
    readonly Label timeline = new() { AutoSize = true };
    readonly Label totals = new() { AutoSize = true };
    readonly Label csvStatus = new() { AutoSize = true, ForeColor = Color.Firebrick };
    readonly CaptureHistory history = new(CaptureHistory.DefaultFolder);
    readonly Label state = new() { AutoSize = true };
    readonly Label values = new() { AutoSize = true, Font = new Font("Segoe UI", 18), Margin = new Padding(0, 3, 0, 0) };
    readonly Label battleCounter = new() { AutoSize = true, Font = new Font("Segoe UI", 18), Margin = new Padding(0, 3, 0, 0) };
    readonly Label battleModulo = new() { AutoSize = true, Font = new Font("Segoe UI", 18), Margin = new Padding(0, 5, 0, 0) };
    readonly Label nextMultiple = new() { AutoSize = true };
    readonly Label enemySummary = new() { AutoSize = true };
    readonly ProgressBar enemyBar = new() { Width = 400, Height = 16, Margin = new Padding(3, 5, 6, 3),
        AccessibleName = "Enemy level progress" };
    readonly Label enemyPercent = new() { AutoSize = true };
    readonly Label enemyStats = new() { AutoSize = true };
    readonly Label questHeading = new() { AutoSize = true, Margin = new Padding(0, 10, 0, 4) };
    readonly Label questTitle = new() { AutoSize = true, Font = new Font("Segoe UI", 13, FontStyle.Bold), MaximumSize = new Size(620, 0) };
    readonly Label sampleTime = new() { AutoSize = true };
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
        controlPath = !demo && logSource ? Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, "RS2-auto-capture.txt") : null;
        reader = new Reader(path, logSource);
        Text = "RS2 · Campaign Monitor";
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        ClientSize = new Size(700, 960);
        MinimumSize = new Size(470, 420);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 11);
        var layout = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, Padding = new Padding(16, 10, 16, 10), AutoScroll = true };
        layout.Controls.Add(new Label { Text = "REVENGE OF THE SEVEN", AutoSize = true, Font = new Font("Segoe UI", 15, FontStyle.Bold) });
        layout.Controls.Add(state);
        var captureControls = new FlowLayoutPanel { AutoSize = true, WrapContents = false,
            Margin = new Padding(0, 8, 0, 0) };
        captureControls.Controls.Add(autoCapture);
        captureControls.Controls.Add(captureInterval);
        captureControls.Controls.Add(new Label { Text = "ms", AutoSize = true, Margin = new Padding(4, 5, 0, 0) });
        autoCapture.Enabled = captureInterval.Enabled = controlPath is not null;
        if (gameDirectory is not null && !File.Exists(Path.Combine(Configuration.Win64(gameDirectory), "Mods", "RS2ConsoleProbe", "scripts", "main.lua")))
        {
            autoCapture.Enabled = captureInterval.Enabled = false;
            layout.Controls.Add(new Label { Text = "Reader mod not found. Install RS2ConsoleProbe, then reopen the monitor.",
                AutoSize = true, MaximumSize = new Size(610, 0), ForeColor = Color.DarkOrange });
        }
        autoCapture.CheckedChanged += (_, _) => { UpdateCaptureControl(true); RefreshData(); };
        captureInterval.ValueChanged += (_, _) => { UpdateCaptureControl(true); RefreshData(); };
        layout.Controls.Add(captureControls);
        var csv = new CheckBox { Text = "CSV history", AutoSize = true, Enabled = !demo };
        var open = new Button { Text = "Open logs folder", AutoSize = true };
        var logging = new FlowLayoutPanel { AutoSize = true, Margin = Padding.Empty };
        logging.Controls.AddRange([csv, open, csvStatus]);
        layout.Controls.Add(logging);
        reader.Captured += history.Record;
        csv.CheckedChanged += (_, _) =>
        {
            reader.Poll();
            history.Enabled = csv.Checked;
        };
        open.Click += (_, _) => { history.OpenFolder(); csvStatus.Text = history.Error ?? ""; };
        void Heading(string title) => layout.Controls.Add(new Label { Text = title, AutoSize = true,
            Font = new Font(Font, FontStyle.Bold), Margin = new Padding(0, 9, 0, 2) });
        Heading("IMPERIAL TIMELINE");
        layout.Controls.Add(timeline);
        Heading("BATTLE STATISTICS");
        layout.Controls.Add(totals);
        layout.Controls.Add(battleCounter);
        layout.Controls.Add(battleModulo);
        layout.Controls.Add(nextMultiple);
        Heading("ENEMY STRENGTH");
        layout.Controls.Add(enemySummary);
        var strengthRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        strengthRow.Controls.AddRange([enemyBar, enemyPercent]);
        layout.Controls.Add(strengthRow);
        layout.Controls.Add(enemyStats);
        Heading("GENERATION");
        layout.Controls.Add(values);
        layout.Controls.Add(questHeading);
        layout.Controls.Add(questTitle);
        layout.Controls.Add(questValues);
        var onTop = new CheckBox { Text = "Keep window on top", AutoSize = true };
        onTop.CheckedChanged += (_, _) => TopMost = onTop.Checked;
        logging.Controls.Add(onTop);
        captureHelp.Text = logSource ? "Press F6 in-game to capture manually" : "Reading file";
        layout.Controls.Add(captureHelp);
        layout.Controls.Add(sampleTime);
        if (gameDirectory is not null)
        {
            layout.Controls.Add(new Label { Text = "Game directory", AutoSize = true, Margin = new Padding(0, 5, 0, 0) });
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
        Load += (_, _) =>
        {
            var area = Screen.FromControl(this).WorkingArea;
            Size = new Size(Math.Min(Width, area.Width), Math.Min(Height, area.Height));
            CenterToScreen();
        };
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
                state.Text = controlError ?? (fresh && s?.Mode == "automatic" ? "AUTO-CAPTURE · active" :
                    "AUTO-CAPTURE · waiting for game data");
                state.ForeColor = controlError is null && fresh && s?.Mode == "automatic" ? Color.DarkGreen : Color.DarkOrange;
            }
            captureHelp.Text = autoCapture.Checked ? $"Requested interval: {captureInterval.Value} ms · F6 remains available" :
                "Press F6 in-game to capture manually";
        }
        static string N(long? n) => n?.ToString() ?? "Unknown";
        timeline.Text = $"Imperial year: {N(s?.CurrentYear)}    ·    NPC generation (estimated): {N(s?.NPCGeneration)}" +
            $"\nNext NPC generation year: {N(s?.NextGenerationYear)}    ·    Years remaining: {N(s?.YearsRemaining)}";
        totals.Text = $"Total battles: {N(s?.TotalBattles)}    ·    Total victories: {N(s?.TotalVictories)}";
        csvStatus.Text = history.Error ?? "";
        battleCounter.Text = $"Period battles:  {N(s?.PeriodBattles)}";
        values.Text = $"Jump Points:  {N(s?.CurrentJumpPoint)}";
        battleModulo.Text = $"Battles % 16:  {N(s?.BattleMod16)}";
        battleCounter.ForeColor = battleModulo.ForeColor = s?.HighlightBattleCounter == true ? Color.Red : Color.Black;
        nextMultiple.Text = $"Until next multiple of 16:  {N(s?.BattlesToNextMultiple16)}";
        var enemy = EnemyStrength.From(s);
        enemySummary.Text = $"Difficulty: {enemy.Difficulty}    ·    Enemy level: {N(enemy.Level)} / {N(enemy.Maximum)}";
        enemyBar.Value = enemy.Percent ?? 0;
        enemyBar.Enabled = enemy.Percent.HasValue;
        enemyPercent.Text = enemy.Percent is int pct ? $"{pct}%" : "Unknown";
        enemyStats.Text = enemy.AtCap
            ? $"Enemy force points: {N(s?.EnemyStrengthPoints)}    ·    Maximum level reached"
            : $"Enemy force points: {N(s?.EnemyStrengthPoints)} / {N(s?.NextLevelEnemyForcePoint)}" +
              $"\nPoints to next level: {N(enemy.Remaining)}    ·    Equivalent victories: {N(enemy.EquivalentVictories)}";
        sampleTime.Text = s is null ? "Waiting for valid data" : $"Captured at: {DateTimeOffset.FromUnixTimeSeconds(s.TimestampUtc).ToLocalTime():dd/MM HH:mm:ss}";
        var q = s?.Quest;
        var questEvent = questEvents.Lookup(q);
        var heading = q?.Status switch
        {
            "captured" => "TRACKED QUEST",
            "no-tracked-quest" => "TRACKED QUEST",
            "target-unresolved" => "TRACKED QUEST · target not identified",
            "subsystem-unavailable" => "TRACKED QUEST · quest system unavailable",
            _ => "TRACKED QUEST · waiting for capture"
        };
        questHeading.Text = heading;
        bool untracked = q?.Status == "no-tracked-quest";
        questTitle.Text = untracked ? "No tracked quest" : q?.DisplayTitle ?? "unavailable";
        questValues.Visible = !untracked;
        technicalValues.Text = $"Raw years: {N(s?.YearsCount)} · Internal generation count: {N(s?.GenerationCount)}" +
            $"\nTotal escapes: {N(s?.TotalEscapes)} · Total defeats: {N(s?.TotalDefeats)}" +
            $"\nDifficulty ID: {N(s?.GameDifficultyType)} · Internal enemy level: {N(s?.EnemyLevel)}" +
            $"\nInternal level range: {N(s?.MinEnemyForceLevel)} – {N(s?.MaxEnemyForceLevel)}" +
            $"\nCurrent: {N(s?.CurrentLevelEnemyForcePoint)} · Next: {N(s?.NextLevelEnemyForcePoint)} · Max: {N(s?.MaxEnemyForcePoint)}" +
            (untracked ? $"\nLast tracked ID: {s?.LastTargetId ?? "—"}" : "") +
            $"\nQuest ID: {q?.Id ?? "—"}" +
            $"\nCurrent step: {q?.StepId ?? "—"} · index: {q?.StepIndex?.ToString() ?? "—"}";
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
            TelemetryTests.Run(testDirectory);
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
            foreach (var json in new[] { "{}", "null", JsonSerializer.Serialize(valid with { SchemaVersion = 1 }), JsonSerializer.Serialize(valid with { PeriodBattles = -1 }), JsonSerializer.Serialize(valid with { TotalBattles = null }), JsonSerializer.Serialize(valid with { PeriodBattles = 42 }) })
            {
                bool rejected = false;
                try { Snapshot.Parse(json); } catch (JsonException) { rejected = true; }
                Check(rejected);
            }
            // Exercise Lua's lowercase field names and the live form's reader.
            File.WriteAllText(path, "{\"schemaVersion\":2,\"sequence\":2,\"timestampUtc\":" + now + ",\"status\":\"ok\",\"periodBattles\":9,\"totalBattles\":50,\"currentJumpPoint\":7,\"preJumpPoint\":6,\"totalJumpPoint\":7}");
            reader.Poll(); Check(reader.Last?.CurrentJumpPoint == 7 && reader.Last.TotalBattles == 50);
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
            Check(layout.Controls.OfType<Label>().Any(l => l.Text.Contains("Imperial year: Unknown")));
            Check(layout.Controls.OfType<Label>().Any(l => l.Text.Contains("Total battles: 50")));
            var captureControls = layout.Controls.OfType<FlowLayoutPanel>().First();
            var auto = captureControls.Controls.OfType<CheckBox>().Single();
            var interval = captureControls.Controls.OfType<NumericUpDown>().Single();
            var controlFile = Path.Combine(testDirectory, "RS2-auto-capture.txt");
            Check(!auto.Checked && interval.Value == 500);
            auto.Checked = true;
            Check(File.ReadAllText(controlFile).StartsWith("v1 500 "));
            interval.Value = 5000;
            Check(File.ReadAllText(controlFile).StartsWith("v1 5000 "));
            auto.Checked = false;
            Check(File.ReadAllText(controlFile).Trim() == "off");
            interval.Value = 500;
            var toggle = layout.Controls.OfType<Button>().Single();
            var details = layout.Controls.OfType<FlowLayoutPanel>().Last();
            Check(!details.Visible);
            toggle.PerformClick();
            Application.DoEvents();
            Check(details.Visible && details.Controls.OfType<Label>().Any(label => label.Text.Contains("TEST_QUEST")));
            Check(details.Controls.OfType<Label>().Any(label => label.Text.Contains("Internal generation count: Unknown")));
            File.AppendAllText(path, log.Replace("[RS2Probe] --- end capture ---",
                "[RS2Probe] QuestLastTargetId = TEST_QUEST\n[RS2Probe] QuestStatus = no-tracked-quest\n[RS2Probe] --- end capture ---"));
            auto.Checked = true;
            Check(layout.Controls.OfType<Label>().Any(l => l.Text == "No tracked quest"));
            Check(!layout.Controls.OfType<Label>().Any(l => l.Visible && l.Text.Contains("Quest JP total")));
            Check(layout.Controls.OfType<Label>().Any(l => l.Text.StartsWith("Difficulty: Unknown")));
            File.AppendAllText(path, questLog.Replace("[RS2Probe] --- end capture ---",
                "[RS2Probe] GameDifficultyType = 3\n[RS2Probe] EnemyForceLevel = 5\n[RS2Probe] MaxEnemyForceLevel = 16\n" +
                "[RS2Probe] EnemyForcePoint = 1755\n[RS2Probe] CurrentLevelEnemyForcePoint = 1600\n" +
                "[RS2Probe] NextLevelEnemyForcePoint = 2100\n[RS2Probe] --- end capture ---"));
            auto.Checked = false;
            Check(layout.Controls.OfType<Label>().Any(l => l.Text.Contains("Enemy level: 21 / 32")));
            Check(layout.Controls.OfType<Label>().Any(l => l.Text.Contains("Equivalent victories: 69")));
            Check(layout.Controls.OfType<FlowLayoutPanel>().SelectMany(p => p.Controls.OfType<ProgressBar>()).Single().Value == 31);
            Check(layout.Controls.OfType<Label>().Any(l => l.Visible && l.Text.Contains("Quest JP total")));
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

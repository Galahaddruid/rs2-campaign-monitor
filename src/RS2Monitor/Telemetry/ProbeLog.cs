using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Reflection;

namespace RS2Monitor;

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

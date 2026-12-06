using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Reflection;

namespace RS2Monitor;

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

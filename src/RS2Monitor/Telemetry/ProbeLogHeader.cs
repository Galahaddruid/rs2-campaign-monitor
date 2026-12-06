using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Reflection;

namespace RS2Monitor;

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

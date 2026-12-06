using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Reflection;

namespace RS2Monitor;

public sealed record QuestSnapshot(string? Status, string? Id, string? TitleId, string? StepId, int? StepIndex)
{
    public string? LocalizedTitle { get; init; }
    public string? TakeoverPolicy { get; init; }
    public string DisplayTitle => !string.IsNullOrWhiteSpace(LocalizedTitle) ? LocalizedTitle :
        !string.IsNullOrWhiteSpace(TitleId) ? TitleId + " (internal name; translation unavailable)" : "unavailable";
}

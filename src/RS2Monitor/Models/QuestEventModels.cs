using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Reflection;

namespace RS2Monitor;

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

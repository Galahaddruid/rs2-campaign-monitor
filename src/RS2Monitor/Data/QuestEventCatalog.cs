using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Reflection;

namespace RS2Monitor;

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

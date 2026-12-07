namespace RS2Monitor;

internal sealed record MonitorDisplayData(
    string PeriodBattles,
    string JumpPoints,
    string BattleModulo,
    bool HighlightBattleCounter,
    string NextMultiple,
    string SampleTime,
    string ActualInterval,
    string QuestHeading,
    string QuestTitle,
    string QuestDetails,
    string QuestValues)
{
    public static MonitorDisplayData Create(
        Snapshot? s, QuestEventCatalog questEvents)
    {
        static string N(long? n) => n?.ToString() ?? "—";

        var periodBattles = $"Period battles:  {N(s?.PeriodBattles)}";
        var jumpPoints = $"Jump Points:  {N(s?.CurrentJumpPoint)}";
        var battleModulo = $"Battles % 16:  {N(s?.BattleMod16)}";
        var highlight = s?.HighlightBattleCounter == true;
        var nextMultiple = $"Until next multiple of 16:  {N(s?.BattlesToNextMultiple16)}";

        var sampleTime = s is null ? "Waiting for valid data" :
            s.TimestampUtcMilliseconds is long ms
                ? $"Captured at: {DateTimeOffset.FromUnixTimeMilliseconds(ms).ToLocalTime():dd/MM HH:mm:ss.ff}"
                : $"Captured at: {DateTimeOffset.FromUnixTimeSeconds(s.TimestampUtc).ToLocalTime():dd/MM HH:mm:ss}";

        var actualInterval = s?.CaptureIntervalMs is long measuredMs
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

        var title = q?.DisplayTitle ?? "unavailable";

        var questDetails = $"Quest ID: {q?.Id ?? "—"}" +
            $"\nCurrent step: {q?.StepId ?? "—"} · index: {q?.StepIndex?.ToString() ?? "—"}";

        var questValues = $"Quest JP total: {FormatQuestTotal(questEvent)}" +
            $"\nForces generation change: {questEvent?.GenerationEffect ?? "unknown"}" +
            $"\nFailure on generation change: {questEvent?.GenerationFailureNote ?? "not verified"}";

        return new MonitorDisplayData(
            periodBattles, jumpPoints, battleModulo, highlight,
            nextMultiple, sampleTime, actualInterval,
            heading, title, questDetails, questValues);
    }

    static string FormatQuestTotal(QuestEventSummary? summary)
    {
        if (summary is null) return "unknown";
        return string.IsNullOrWhiteSpace(summary.TotalNote)
            ? summary.TotalPoints.ToString()
            : $"{summary.TotalPoints} ({summary.TotalNote})";
    }
}

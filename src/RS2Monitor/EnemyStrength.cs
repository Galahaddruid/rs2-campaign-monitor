namespace RS2Monitor;

// Keep the game's internal level and bounds unchanged in the CSV.
internal readonly record struct EnemyStrength(string Difficulty, long? Level, long? Maximum,
    bool AtCap, int? Percent, int? Remaining)
{
    public long? EquivalentVictories => (Remaining + 4L) / 5;

    public static EnemyStrength From(Snapshot? s)
    {
        var (name, offset) = s?.GameDifficultyType switch
        {
            0 => ("Casual", 0L),
            1 => ("Normal", 0L),
            2 => ("Classic", 0L),
            3 => ("Expert", 16L),
            4 => ("Romancing", 32L),
            _ => ("Unknown", (long?)null)
        };
        var level = s?.EnemyLevel + offset;
        var maximum = s?.MaxEnemyForceLevel + offset;
        if (s?.EnemyLevel is > 0 && s.EnemyLevel == s.MaxEnemyForceLevel)
            return new(name, level, maximum, true, 100, null);
        if (s?.EnemyStrengthPoints is int points && s.CurrentLevelEnemyForcePoint is int start &&
            s.NextLevelEnemyForcePoint is int next && start >= 0 && start <= points && points < next)
            return new(name, level, maximum, false, (int)(100L * (points - start) / (next - start)), next - points);
        return new(name, level, maximum, false, null, null);
    }
}

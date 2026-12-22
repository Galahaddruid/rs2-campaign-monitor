using System.Globalization;
using System.Text;
using System.Diagnostics;

namespace RS2Monitor;

internal sealed class CaptureHistory(string folder)
{
    public static string DefaultFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RS2CampaignMonitor", "Logs");
    const string Header = "Timestamp,CaptureType,CurrentYear,NPCGeneration,TotalBattles,PeriodBattles,TotalVictories,TotalEscapes,TotalDefeats,JumpPoints,BattleModulo16,EnemyStrengthPoints,EnemyLevel,QuestName,QuestId,QuestStep,QuestStepIndex,YearsCount,GenerationCount,NextNPCGenerationYear,YearsRemaining,CurrentLevelEnemyForcePoint,NextLevelEnemyForcePoint,MaxEnemyForcePoint,QuestStatus,GameDifficultyType,MinEnemyForceLevel,MaxEnemyForceLevel";
    string? file, previous;
    public string? Error { get; private set; }
    public bool Enabled { get; set; }

    static string Field(object? value)
    {
        var text = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
        return text.IndexOfAny([',', '"', '\r', '\n']) < 0 ? text : "\"" + text.Replace("\"", "\"\"") + "\"";
    }

    public void Record(Snapshot sample)
    {
        if (!Enabled || sample.Status != "ok") return;
        var q = sample.Quest;
        object?[] values = [sample.CurrentYear, sample.NPCGeneration, sample.TotalBattles, sample.PeriodBattles,
            sample.TotalVictories, sample.TotalEscapes, sample.TotalDefeats, sample.CurrentJumpPoint,
            sample.BattleMod16, sample.EnemyStrengthPoints, sample.EnemyLevel, q?.LocalizedTitle ?? q?.TitleId,
            q?.Id, q?.StepId, q?.StepIndex, sample.YearsCount, sample.GenerationCount,
            sample.NextGenerationYear, sample.YearsRemaining, sample.CurrentLevelEnemyForcePoint,
            sample.NextLevelEnemyForcePoint, sample.MaxEnemyForcePoint, q?.Status,
            sample.GameDifficultyType, sample.MinEnemyForceLevel, sample.MaxEnemyForceLevel];
        var row = string.Join(",", values.Select(Field));
        if (sample.Mode == "automatic" && previous == row) return;
        try
        {
            Directory.CreateDirectory(folder);
            file ??= Path.Combine(folder, $"RS2-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.csv");
            var time = DateTimeOffset.FromUnixTimeSeconds(sample.TimestampUtc).ToString("O", CultureInfo.InvariantCulture);
            using (var writer = new StreamWriter(file, true, new UTF8Encoding(true)))
            {
                if (writer.BaseStream.Length == 0) writer.WriteLine(Header);
                writer.WriteLine($"{time},{sample.Mode},{row}");
            }
            previous = row;
            Error = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        { Error = "CSV write failed. Check folder permissions."; }
    }

    public void OpenFolder()
    {
        try
        {
            Directory.CreateDirectory(folder);
            Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
            Error = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        { Error = "Could not open logs folder."; }
    }
}

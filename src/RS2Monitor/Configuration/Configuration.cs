using System.Text.Json;

namespace RS2Monitor;

internal sealed record MonitorConfig(string GameDirectory = "");

internal static class Configuration
{
    public static string FilePath => Path.Combine(AppContext.BaseDirectory, "config.json");
    public static MonitorConfig Load(string path, out string? error)
    {
        error = null;
        try
        {
            if (!File.Exists(path)) return new();
            return JsonSerializer.Deserialize<MonitorConfig>(File.ReadAllText(path),
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? throw new JsonException();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        { error = "The configuration could not be read. Select your game folder again."; return new(); }
    }
    public static void Save(string path, MonitorConfig config)
    {
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(config, new JsonSerializerOptions
            { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
        File.Move(temp, path, true);
    }
    public static string Win64(string root) => Path.Combine(root, "Game", "Binaries", "Win64");

    public static string Ue4ssRoot(string root)
    {
        var win64 = Win64(root);
        var nested = Path.Combine(win64, "ue4ss");

        return File.Exists(Path.Combine(nested, "UE4SS.dll"))
            ? nested
            : win64;
    }

    public static string CaptureControlDirectory(string logPath, string? gameDirectory = null)
    {
        if (gameDirectory is not null)
            return Win64(gameDirectory);

        var directory = Path.GetDirectoryName(Path.GetFullPath(logPath))!;

        if (string.Equals(Path.GetFileName(directory), "ue4ss", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(Path.GetFileName(logPath), "UE4SS.log", StringComparison.OrdinalIgnoreCase) &&
            File.Exists(Path.Combine(directory, "UE4SS.dll")))
            return Path.GetDirectoryName(directory)!;

        return directory;
    }

    public static bool Validate(string? input, out string root, out string error)
    {
        root = "";
        error = "Select the game's installation folder (the folder containing Game).";
        if (string.IsNullOrWhiteSpace(input)) return false;
        try
        {
            if (!Path.IsPathFullyQualified(input.Trim())) { error = "Use an absolute folder path."; return false; }
            root = Path.GetFullPath(input.Trim());
            if (!File.Exists(Path.Combine(Win64(root), "Romancing SaGa 2 RotS-Win64.exe")) ||
                !Directory.Exists(Path.Combine(root, "Game", "Content", "Paks")))
            {
                error = "Game files were not found here. The game may have moved. Select its installation folder again.";
                return false;
            }
            error = "";
            return true;
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or IOException or UnauthorizedAccessException)
        { error = "This folder cannot be accessed. Select a different folder."; return false; }
    }
}

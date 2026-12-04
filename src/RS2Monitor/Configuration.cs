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

internal sealed class MonitorApplication : ApplicationContext
{
    public MonitorApplication()
    {
        var config = Configuration.Load(Configuration.FilePath, out var loadError);
        if (Configuration.Validate(config.GameDirectory, out var root, out var error) && loadError is null)
            ShowMonitor(root);
        else ShowSetup(config.GameDirectory, loadError ?? error);
    }
    void Replace(Form next)
    {
        var previous = MainForm;
        MainForm = next;
        previous?.Close();
        previous?.Dispose();
        next.Show();
    }
    void ShowMonitor(string root) => Replace(new MonitorForm(
        Path.Combine(Configuration.Ue4ssRoot(root), "UE4SS.log"), false, true, root,
        () => ShowSetup(root, "Select your game folder. Capture is disabled during setup.")));
    void ShowSetup(string? current, string message) => Replace(new SetupForm(current, message, root =>
    {
        Configuration.Save(Configuration.FilePath, new(root));
        ShowMonitor(root);
    }));
}

internal sealed class SetupForm : Form
{
    readonly TextBox folder = new() { Width = 560 };
    readonly Label status = new() { AutoSize = true, MaximumSize = new Size(600, 0), ForeColor = Color.DarkOrange };
    public SetupForm(string? current, string message, Action<string> save)
    {
        Text = "RS2 · Game folder setup";
        ClientSize = new Size(660, 370);
        MinimumSize = new Size(640, 400);
        Font = new Font("Segoe UI", 11);
        StartPosition = FormStartPosition.CenterScreen;
        var panel = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(24),
            FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
        panel.Controls.Add(new Label { Text = "GAME FOLDER SETUP", AutoSize = true, Font = new Font(Font, FontStyle.Bold) });
        panel.Controls.Add(new Label { Text = "Choose the Romancing SaGa 2 RotS folder containing Game.", AutoSize = true });
        folder.Text = current ?? "";
        panel.Controls.Add(folder);
        var browse = new Button { Text = "Browse…", AutoSize = true };
        browse.Click += (_, _) =>
        {
            using var dialog = new FolderBrowserDialog { Description = "Select the game installation folder", UseDescriptionForTitle = true };
            if (Directory.Exists(folder.Text)) dialog.SelectedPath = folder.Text;
            if (dialog.ShowDialog(this) == DialogResult.OK) folder.Text = dialog.SelectedPath;
        };
        panel.Controls.Add(browse);
        status.Text = message;
        panel.Controls.Add(status);
        var apply = new Button { Text = "Save and open monitor", AutoSize = true, Margin = new Padding(0, 16, 0, 8) };
        apply.Click += (_, _) =>
        {
            if (!Configuration.Validate(folder.Text, out var root, out var error)) { status.Text = error; return; }
            try { save(root); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            { status.Text = "Cannot save config.json. Place the monitor in a folder you can write to."; }
        };
        panel.Controls.Add(apply);
        panel.Controls.Add(new CheckBox { Text = "Auto-capture (disabled until setup is complete)", Enabled = false, AutoSize = true });
        Controls.Add(panel);
        AcceptButton = apply;
    }
}

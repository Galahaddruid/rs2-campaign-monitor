using System.Text.Json;

namespace RS2Monitor;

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

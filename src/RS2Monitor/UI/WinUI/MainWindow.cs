using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Graphics;

namespace RS2Monitor;

internal sealed partial class MainWindow : Window
{
    readonly string configPath;
    readonly OverlappedPresenter presenter;
    MonitorView? monitor;
    internal WindowTransparency Transparency { get; }

    public MainWindow(string configPath)
    {
        this.configPath = configPath;
        Transparency = new WindowTransparency(this);
        presenter = (OverlappedPresenter)AppWindow.Presenter;
        Closed += (_, _) => StopMonitor();
    }

    public void Open(StartupOptions options)
    {
        switch (options.Mode)
        {
            case StartupMode.Setup:
                var startup = StartupConfiguration.Resolve(configPath);
                if (startup.OpenMonitor) ShowConfiguredMonitor(startup.GameDirectory!);
                else ShowSetup(startup.GameDirectory, startup.Message);
                break;
            case StartupMode.Monitor:
                ShowMonitor(options.SourcePath!, options.Demo, options.UseLog);
                break;
            case StartupMode.Error:
                Title = "RS2 · Campaign Monitor";
                var ok = new Button { Content = "OK" };
                ok.Click += (_, _) => Close();
                Content = new StackPanel
                {
                    Padding = new Thickness(24), Spacing = 16,
                    Children = { new TextBlock { Text = options.Error, TextWrapping = TextWrapping.Wrap }, ok }
                };
                AppWindow.ResizeClient(new SizeInt32(480, 160));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(options));
        }
    }

    void ShowSetup(string? current, string message)
    {
        if (monitor is not null)
        {
            StopMonitor();
            var reset = Transparency.Apply(0);
            if (reset.Error is not null) message += "\n" + reset.Error;
        }
        presenter.IsAlwaysOnTop = false;
        Title = "RS2 · Game folder setup";
        Resize(660, 400, 640, 400);
        Content = new SetupView(AppWindow.Id, current, message, root =>
        {
            Configuration.Save(configPath, new(root));
            ShowConfiguredMonitor(root);
        });
    }

    void ShowConfiguredMonitor(string root) =>
        ShowMonitor(Path.Combine(Configuration.Ue4ssRoot(root), "UE4SS.log"), false, true, root);

    void ShowMonitor(string path, bool demo, bool logSource, string? gameDirectory = null)
    {
        StopMonitor();
        presenter.IsAlwaysOnTop = false;
        Title = $"RS2 · Campaign Monitor · Lilychic {BuildIdentity.Version}";
        Resize(700, 680, 660, 620);
        monitor = new MonitorView(path, demo, logSource, gameDirectory, presenter, Transparency,
            () => ShowSetup(gameDirectory, "Select your game folder. Capture is disabled during setup."));
        Content = monitor;
    }

    void Resize(int width, int height, int minimumWidth, int minimumHeight)
    {
        presenter.PreferredMinimumWidth = minimumWidth;
        presenter.PreferredMinimumHeight = minimumHeight;
        AppWindow.ResizeClient(new SizeInt32(width, height));
    }

    void StopMonitor()
    {
        if (monitor is null) return;
        monitor.Stop();
        monitor = null;
    }
}

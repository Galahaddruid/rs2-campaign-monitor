using Microsoft.UI.Xaml;

namespace RS2Monitor;

public partial class App : Application
{
    readonly StartupOptions options;
    MainWindow? window;
    internal int ExitCode { get; private set; } = 1;

    internal App(StartupOptions options)
    {
        this.options = options;
        InitializeComponent();
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        if (options.Mode == StartupMode.SelfTest)
        {
            // Verify closing the last window before returning the test result to Main.
            DispatcherShutdownMode = DispatcherShutdownMode.OnExplicitShutdown;
            try { ExitCode = await SelfTest.RunAsync(); }
            catch (Exception e) { System.Diagnostics.Debug.WriteLine(e); }
            Exit();
            return;
        }

        window = new MainWindow(Configuration.FilePath);
        window.Open(options);
        if (options.Mode != StartupMode.Error) ExitCode = 0;
        window.Activate();
    }
}

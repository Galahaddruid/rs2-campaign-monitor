using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace RS2Monitor;

internal static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        var options = StartupOptions.Parse(args);
        WinRT.ComWrappersSupport.InitializeComWrappers();
        App? app = null;
        Application.Start(callbackArgs =>
        {
            var queue = DispatcherQueue.GetForCurrentThread();
            SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(queue));
            app = new App(options);
        });
        return app?.ExitCode ?? 1;
    }
}

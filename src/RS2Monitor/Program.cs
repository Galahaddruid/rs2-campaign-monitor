using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Reflection;

namespace RS2Monitor;

internal static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        var options = StartupOptions.Parse(args);

        if (options.Mode == StartupMode.SelfTest)
            return SelfTest.Run();

        if (options.Mode == StartupMode.Setup)
        {
            Application.Run(new MonitorApplication());
            return 0;
        }

        if (options.Mode == StartupMode.Error)
        {
            MessageBox.Show(options.Error!);
            return 1;
        }

        Application.Run(new MonitorForm(
            options.SourcePath!, options.Demo, options.UseLog));
        return 0;
    }
}

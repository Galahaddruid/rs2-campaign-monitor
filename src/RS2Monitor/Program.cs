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
        if (args.Contains("--self-test")) return SelfTest.Run();
        if (args.Length == 0)
        {
            Application.Run(new MonitorApplication());
            return 0;
        }
        var useLog = !args.Contains("--file");
        var index = Array.IndexOf(args, useLog ? "--log" : "--file");
        if (index >= 0 && index + 1 == args.Length)
        {
            MessageBox.Show("Provide a path after --file or --log.");
            return 1;
        }
        if (index < 0 && !args.Contains("--demo"))
        { MessageBox.Show("Use no arguments for normal setup, or --demo, --log <path>, --file <path>."); return 1; }
        var path = index >= 0 ? Path.GetFullPath(args[index + 1]) : Path.Combine(Path.GetTempPath(), "rs2-demo.json");
        Application.Run(new MonitorForm(path, args.Contains("--demo"), useLog));
        return 0;
    }
}

namespace RS2Monitor;

internal enum StartupMode
{
    SelfTest,
    Setup,
    Monitor,
    Error
}

internal sealed record StartupOptions(
    StartupMode Mode,
    string? SourcePath = null,
    bool Demo = false,
    bool UseLog = true,
    string? Error = null)
{
    public static StartupOptions Parse(string[] args)
    {
        if (args.Contains("--self-test"))
            return new(StartupMode.SelfTest);

        if (args.Length == 0)
            return new(StartupMode.Setup);

        var useLog = !args.Contains("--file");
        var index = Array.IndexOf(args, useLog ? "--log" : "--file");
        var demo = args.Contains("--demo");

        if (index >= 0 && index + 1 == args.Length)
            return new(StartupMode.Error,
                Error: "Provide a path after --file or --log.");

        if (index < 0 && !demo)
            return new(StartupMode.Error,
                Error: "Use no arguments for normal setup, or --demo, --log <path>, --file <path>.");

        var path = index >= 0
            ? Path.GetFullPath(args[index + 1])
            : Path.Combine(Path.GetTempPath(), "rs2-demo.json");

        return new(StartupMode.Monitor, path, demo, useLog);
    }
}

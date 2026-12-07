namespace RS2Monitor;

internal sealed record StartupConfiguration(
    bool OpenMonitor,
    string? GameDirectory,
    string Message)
{
    public static StartupConfiguration Resolve(string configPath)
    {
        var config = Configuration.Load(configPath, out var loadError);

        if (Configuration.Validate(config.GameDirectory, out var root, out var error)
            && loadError is null)
            return new(true, root, "");

        return new(false, config.GameDirectory, loadError ?? error);
    }
}

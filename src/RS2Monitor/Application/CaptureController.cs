namespace RS2Monitor;

internal sealed class CaptureController
{
    readonly string? controlPath;
    long lastLease;

    public bool IsAvailable => controlPath is not null;
    public string? Error { get; private set; }

    public CaptureController(
        string path, bool demo, bool logSource, string? gameDirectory)
    {
        controlPath = !demo && logSource
            ? Path.Combine(
                Configuration.CaptureControlDirectory(path, gameDirectory),
                "RS2-auto-capture.txt")
            : null;
    }

    public void Update(bool enabled, int intervalMs, bool force = false)
    {
        if (controlPath is null) return;
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (!force && (!enabled || now == lastLease)) return;
        try
        {
            File.WriteAllText(controlPath,
                enabled ? $"v1 {intervalMs} {now + 5}\n" : "off\n");
            lastLease = now;
            Error = null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        { Error = "Could not configure auto-capture"; }
    }

    public void Stop(bool enabled)
    {
        if (enabled && controlPath is not null)
        {
            try { File.WriteAllText(controlPath, "off\n"); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }
}

namespace RS2Monitor;

internal sealed class MonitorDataSource(string path, bool logSource)
{
    readonly Reader reader = new(path, logSource);

    public string Ue4ssVersion => reader.Ue4ssVersion;
    public string LogTimeZone => reader.LogTimeZone;

    public (Snapshot? Snapshot, string StatusText, bool IsHealthy)
        Poll(long now, decimal intervalMs, bool autoCaptureEnabled,
            string? controlError)
    {
        reader.Poll();
        var s = reader.Last;
        var fresh = reader.IsFresh(now,
            Math.Max(3, (double)intervalMs / 1000 + 2));
        var manual = s?.Mode == "manual";

        var statusText = manual
            ? "MANUAL CAPTURE · press F6 in-game to update"
            : !fresh
                ? "NO CURRENT DATA · " + (reader.Error ?? "capture stopped")
                : reader.Error ?? s?.Status switch
                {
                    "ok" => "LIVE",
                    "unavailable" => "Connected · waiting for game state",
                    _ => "Connected · Lua reader error"
                };

        var isHealthy = !manual && fresh &&
            reader.Error is null && s?.Status == "ok";

        if ((!manual && !fresh) || s?.Status != "ok") s = null;

        if (autoCaptureEnabled)
        {
            var active = fresh && reader.Error is null &&
                s?.Mode == "automatic";

            statusText = controlError ?? (active
                ? "AUTO-CAPTURE · active"
                : "AUTO-CAPTURE · " + (reader.Error ?? "waiting for game data"));

            isHealthy = controlError is null && active;
        }

        return (s, statusText, isHealthy);
    }
}

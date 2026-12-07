namespace RS2Monitor;

internal sealed class DemoSnapshotSource
{
    long ticks;

    public Snapshot Next(long now)
    {
        return new Snapshot(2, ++ticks, now, "ok",
            ticks / 4, 41 + ticks / 4, 7, 6, 7);
    }
}

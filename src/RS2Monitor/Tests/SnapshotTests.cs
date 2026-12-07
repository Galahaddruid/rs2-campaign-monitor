using System.Text.Json;
using static RS2Monitor.TestAssert;

namespace RS2Monitor;

internal static class SnapshotTests
{
    public static Snapshot Run(string path)
    {
        var reader = new Reader(path);
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        reader.Poll(); Check(reader.Last is null && !reader.IsFresh(now));
        File.WriteAllText(path, JsonSerializer.Serialize(new Snapshot(2, 1, now, "ok", 37, 78, 7, 6, 7)));
        reader.Poll(); Check(reader.IsFresh(now) && reader.Last?.BattleMod16 == 5 && reader.Last.BattlesToNextMultiple16 == 11);
        File.WriteAllText(path, "{\"schemaVersion\":");
        reader.Poll(); Check(reader.Last?.PeriodBattles == 37 && reader.Error is not null);
        Check(!reader.IsFresh(now + 4));
        File.WriteAllText(path, JsonSerializer.Serialize(new Snapshot(2, 0, now + 1, "unavailable", null, null, null, null, null)));
        reader.Poll(); Check(reader.Last?.PeriodBattles is null && reader.Error is null);
        var demoSource = new DemoSnapshotSource();
        for (var i = 1; i <= 8; i++)
        {
            var battles = i < 4 ? 0 : i < 8 ? 1 : 2;
            Check(demoSource.Next(now + i) ==
                new Snapshot(2, i, now + i, "ok",
                    battles, 41 + battles, 7, 6, 7));
        }
        Check(new DemoSnapshotSource().Next(now) ==
            new Snapshot(2, 1, now, "ok", 0, 41, 7, 6, 7));

        var valid = new Snapshot(2, 1, now, "ok", 0, 41, 6, 5, 6);
        foreach (var jp in new long[] { 7, 8, 14, 15 })
        foreach (var battles in new long[] { 0, 8, 9, 14, 15, 16, 24, 25, 30, 31 })
            Check((valid with { CurrentJumpPoint = jp, PeriodBattles = battles }).HighlightBattleCounter ==
                (jp >= 8 && jp <= 14 && battles % 16 <= jp));
        Check(Snapshot.Parse(JsonSerializer.Serialize(valid)).BattlesToNextMultiple16 == 16);

        var precise = valid with { TimestampUtcMilliseconds = now * 1000 + 376 };
        Check(Snapshot.Parse(JsonSerializer.Serialize(precise))
            .TimestampUtcMilliseconds == now * 1000 + 376);

        var measured = valid with { CaptureIntervalMs = 103 };
        Check(Snapshot.Parse(JsonSerializer.Serialize(measured))
            .CaptureIntervalMs == 103);
        Check(Snapshot.Parse(JsonSerializer.Serialize(valid)).CaptureIntervalMs is null);

        foreach (var invalidInterval in new[]
        {
            valid with { CaptureIntervalMs = -1 },
            valid with { Mode = "manual", CaptureIntervalMs = 103 }
        })
        {
            bool rejected = false;
            try { Snapshot.Parse(JsonSerializer.Serialize(invalidInterval)); }
            catch (JsonException) { rejected = true; }
            Check(rejected);
        }

        foreach (var invalidMilliseconds in new long[]
            { -1, (now + 1) * 1000, 253402300800000 })
        {
            bool rejected = false;
            try
            {
                Snapshot.Parse(JsonSerializer.Serialize(
                    valid with { TimestampUtcMilliseconds = invalidMilliseconds }));
            }
            catch (JsonException) { rejected = true; }
            Check(rejected);
        }

        foreach (var json in new[] { "{}", "null", JsonSerializer.Serialize(valid with { SchemaVersion = 1 }), JsonSerializer.Serialize(valid with { PeriodBattles = -1 }), JsonSerializer.Serialize(valid with { TotalBattles = null }), JsonSerializer.Serialize(valid with { PeriodBattles = 42 }) })
        {
            bool rejected = false;
            try { Snapshot.Parse(json); } catch (JsonException) { rejected = true; }
            Check(rejected);
        }
        // Exercise Lua's lowercase field names and the live form's reader.
        File.WriteAllText(path, "{\"schemaVersion\":2,\"sequence\":2,\"timestampUtc\":" + now + ",\"status\":\"ok\",\"periodBattles\":9,\"totalBattles\":50,\"currentJumpPoint\":7,\"preJumpPoint\":6,\"totalJumpPoint\":7}");
        reader.Poll(); Check(reader.Last?.CurrentJumpPoint == 7 && reader.Last.TotalBattles == 50);
        Check(reader.Last is { TimestampUtcMilliseconds: null });
        return valid;
    }
}

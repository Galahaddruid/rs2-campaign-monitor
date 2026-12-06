using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Reflection;

namespace RS2Monitor;

internal sealed class Reader(string path, bool logSource = false)
{
    public Snapshot? Last { get; private set; }
    public ProbeLogHeader Header { get; private set; } = new(null, null);
    public string Ue4ssVersion => logSource ? Header.Version ?? "unknown" : "n/a";
    public string LogTimeZone => logSource ? Header.TimeZoneLabel : "n/a";

    readonly Stopwatch changed = Stopwatch.StartNew();
    public string? Error { get; private set; }

    public void Poll()
    {
        Header = new(null, null);

        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);

            if (!logSource && stream.Length > 16384)
                throw new IOException("File exceeds 16 KB.");

            TimeZoneInfo? timeZone = null;

            if (logSource)
            {
                // Read a bounded header for loader metadata.
                var buffer = new byte[16384];
                var count = stream.ReadAtLeast(buffer, buffer.Length,
                    throwOnEndOfStream: false);

                Header = ProbeLogHeader.Parse(
                    System.Text.Encoding.UTF8.GetString(buffer, 0, count));

                timeZone = Header.ResolveTimeZone();

                // Read only a bounded tail for capture data.
                stream.Seek(Math.Max(0, stream.Length - 131072), SeekOrigin.Begin);
            }

            using var reader = new StreamReader(stream);
            var contents = reader.ReadToEnd();

            var next = logSource
                ? ProbeLog.Parse(contents, timeZone)
                : Snapshot.Parse(contents);

            if (next is null)
            {
                Last = null;
                Error = "Waiting for a complete capture";
                return;
            }

            if (Last is null || next.Sequence != Last.Sequence ||
                next.TimestampUtc != Last.TimestampUtc ||
                next.TimestampUtcMilliseconds != Last.TimestampUtcMilliseconds)
                changed.Restart();

            Last = next;
            Error = null;
        }
        catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            Last = null;
            Error = $"Unsupported log timezone: {Header.TimeZoneId}";
        }
        catch (FormatException e)
        {
            Last = null;
            Error = e.Message;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        { Error = e is FileNotFoundException or DirectoryNotFoundException ? "Waiting for the game log" : "Incomplete or unavailable data"; }
    }
    public bool IsFresh(long now, double maxAge = 3) => Last is not null && changed.Elapsed.TotalSeconds <= maxAge &&
        now - Last.TimestampUtc <= maxAge && now - Last.TimestampUtc >= -2;
}

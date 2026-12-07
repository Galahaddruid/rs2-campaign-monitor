namespace RS2Monitor;

internal static class SelfTest
{
    public static int Run()
    {
        var testDirectory = Path.Combine(Path.GetTempPath(), "rs2-test-" + Guid.NewGuid());
        Directory.CreateDirectory(testDirectory);
        var path = Path.Combine(testDirectory, "capture.json");
        try
        {
            BuildIdentityTests.Run();
            ConfigurationTests.Run(testDirectory);
            var valid = SnapshotTests.Run(path);
            var fixture = ProbeLogTests.Run(path);
            MonitorFormTests.Run(testDirectory, path, valid, fixture);

            return 0;
        }
        catch (Exception e) { File.WriteAllText(path + ".failure.txt", e.ToString()); return 1; }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
            var controlFile = Path.Combine(testDirectory, "RS2-auto-capture.txt");
            if (File.Exists(controlFile)) File.Delete(controlFile);
            if (!Directory.EnumerateFileSystemEntries(testDirectory).Any()) Directory.Delete(testDirectory);
        }
    }
}

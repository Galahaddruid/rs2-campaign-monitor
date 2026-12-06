namespace RS2Monitor;

internal static class ConfigurationTests
{
    public static void Run(string temp)
    {
        static void Check(bool condition) { if (!condition) throw new Exception("Configuration test failed"); }
        var configPath = Path.Combine(temp, "config.json");
        Check(Configuration.Load(configPath, out var error).GameDirectory == "" && error is null);
        Check(!Configuration.Validate("", out _, out _));
        Check(!Configuration.Validate("relative/path", out _, out _));
        Check(!Configuration.Validate("bad\0path", out _, out _));
        File.WriteAllText(configPath, "{");
        Configuration.Load(configPath, out error);
        Check(error is not null);
        var root = Path.Combine(temp, "Game with spaces — test");
        var win64 = Configuration.Win64(root);
        var paks = Path.Combine(root, "Game", "Content", "Paks");
        Directory.CreateDirectory(win64);
        Directory.CreateDirectory(paks);
        // UE4SS 3.0.1 layout.
        var legacyLog = Path.Combine(win64, "UE4SS.log");
        Check(Configuration.Ue4ssRoot(root) == win64);
        Check(Configuration.CaptureControlDirectory(legacyLog, root) == win64);
        Check(Configuration.CaptureControlDirectory(legacyLog) == win64);

        // UE4SS 4.0.0 layout.
        var nested = Path.Combine(win64, "ue4ss");
        Directory.CreateDirectory(nested);
        var nestedDll = Path.Combine(nested, "UE4SS.dll");
        var nestedLog = Path.Combine(nested, "UE4SS.log");

        Check(Configuration.Ue4ssRoot(root) == win64);
        File.WriteAllText(nestedDll, "fixture");

        Check(Configuration.Ue4ssRoot(root) == nested);
        Check(Configuration.CaptureControlDirectory(nestedLog, root) == win64);
        Check(Configuration.CaptureControlDirectory(nestedLog) == win64);

        // Preserve arbitrary log-path behavior.
        var customLog = Path.Combine(temp, "custom.log");
        Check(Configuration.CaptureControlDirectory(customLog) == temp);

        // Restore the original test directory structure.
        File.Delete(nestedDll);
        Directory.Delete(nested);
        Check(Configuration.Ue4ssRoot(root) == win64);
        var executable = Path.Combine(win64, "Romancing SaGa 2 RotS-Win64.exe");
        Check(!Configuration.Validate(root, out _, out _));
        File.WriteAllText(executable, "fixture");
        Check(Configuration.Validate(root, out var normalized, out _));
        Configuration.Save(configPath, new(normalized));
        Check(Configuration.Load(configPath, out error).GameDirectory == normalized && error is null);

        File.Delete(executable);
        Check(!Configuration.Validate(Configuration.Load(configPath, out _).GameDirectory, out _, out _));
        using var setup = new SetupForm("", "Select game folder.", _ => throw new Exception("Invalid folder accepted"));
        setup.Show();
        Application.DoEvents();
        var panel = (FlowLayoutPanel)setup.Controls[0];
        Check(!panel.Controls.OfType<CheckBox>().Single().Enabled);
        panel.Controls.OfType<Button>().Last().PerformClick();
        var preview = Environment.GetEnvironmentVariable("RS2_SETUP_PREVIEW");
        if (!string.IsNullOrEmpty(preview))
        {
            using var bitmap = new Bitmap(setup.Width, setup.Height);
            setup.DrawToBitmap(bitmap, new Rectangle(Point.Empty, setup.Size));
            bitmap.Save(preview);
        }
        setup.Close();

        // Run additional setup interactions after the baseline preview.
        File.WriteAllText(executable, "fixture");

        // Save through the setup form using the isolated fixture.
        string? acceptedRoot = null;
        using (var validSetup = new SetupForm(" " + normalized + " ",
            "Select game folder.", selected =>
            {
                Configuration.Save(configPath, new(selected));
                acceptedRoot = selected;
            }))
        {
            validSetup.Show();
            Application.DoEvents();
            var validPanel = (FlowLayoutPanel)validSetup.Controls[0];
            validPanel.Controls.OfType<Button>().Last().PerformClick();
            Check(acceptedRoot == normalized);
            Check(Configuration.Load(configPath, out error).GameDirectory == normalized && error is null);
            validSetup.Close();
        }

        // Preserve the setup error message when saving fails.
        var saveAttempted = false;
        using (var failedSetup = new SetupForm(normalized,
            "Select game folder.", _ =>
            {
                saveAttempted = true;
                throw new IOException("Simulated save failure");
            }))
        {
            failedSetup.Show();
            Application.DoEvents();
            var failedPanel = (FlowLayoutPanel)failedSetup.Controls[0];
            failedPanel.Controls.OfType<Button>().Last().PerformClick();
            Check(saveAttempted);
            Check(failedPanel.Controls.OfType<Label>().Any(label =>
                label.Text == "Cannot save config.json. Place the monitor in a folder you can write to."));
            failedSetup.Close();
        }
        Check(Configuration.Load(configPath, out error).GameDirectory == normalized && error is null);

        // Startup argument behavior.
        Check(StartupOptions.Parse([]).Mode == StartupMode.Setup);
        Check(StartupOptions.Parse(["--file", "--self-test"]).Mode == StartupMode.SelfTest);

        var demo = StartupOptions.Parse(["--demo"]);
        Check(demo.Mode == StartupMode.Monitor && demo.Demo && demo.UseLog);
        Check(demo.SourcePath == Path.Combine(Path.GetTempPath(), "rs2-demo.json"));

        var log = StartupOptions.Parse(["--log", "sample.log"]);
        Check(log.Mode == StartupMode.Monitor && log.UseLog && !log.Demo);
        Check(log.SourcePath == Path.GetFullPath("sample.log"));

        var file = StartupOptions.Parse(["--file", "sample.json", "--demo"]);
        Check(file.Mode == StartupMode.Monitor && !file.UseLog && file.Demo);
        Check(file.SourcePath == Path.GetFullPath("sample.json"));

        var mixed = StartupOptions.Parse(["--log", "sample.log", "--file", "sample.json"]);
        Check(mixed.Mode == StartupMode.Monitor && !mixed.UseLog);
        Check(mixed.SourcePath == Path.GetFullPath("sample.json"));

        var repeated = StartupOptions.Parse(["--log", "first.log", "--log", "second.log"]);
        Check(repeated.SourcePath == Path.GetFullPath("first.log"));

        foreach (var flag in new[] { "--file", "--log" })
        {
            var missingPath = StartupOptions.Parse([flag]);
            Check(missingPath.Mode == StartupMode.Error);
            Check(missingPath.Error == "Provide a path after --file or --log.");
        }

        var invalid = StartupOptions.Parse(["--invalid"]);
        Check(invalid.Mode == StartupMode.Error);
        Check(invalid.Error == "Use no arguments for normal setup, or --demo, --log <path>, --file <path>.");

        Check(StartupOptions.Parse(["--DEMO"]).Mode == StartupMode.Error);

        // Initial screen selection without creating a form.
        var configured = StartupConfiguration.Resolve(configPath);
        Check(configured.OpenMonitor && configured.GameDirectory == normalized);
        Check(configured.Message == "");

        var missing = StartupConfiguration.Resolve(Path.Combine(temp, "missing-startup-config.json"));
        Check(!missing.OpenMonitor && missing.GameDirectory == "");
        Check(missing.Message == "Select the game's installation folder (the folder containing Game).");

        File.Delete(executable);

        var moved = StartupConfiguration.Resolve(configPath);
        Check(!moved.OpenMonitor && moved.GameDirectory == normalized);
        Check(moved.Message == "Game files were not found here. The game may have moved. Select its installation folder again.");

        File.WriteAllText(configPath, "{");

        var unreadable = StartupConfiguration.Resolve(configPath);
        Check(!unreadable.OpenMonitor && unreadable.GameDirectory == "");
        Check(unreadable.Message == "The configuration could not be read. Select your game folder again.");

        File.Delete(configPath);
        Directory.Delete(win64);
        Directory.Delete(Path.GetDirectoryName(win64)!);
        Directory.Delete(paks);
        Directory.Delete(Path.GetDirectoryName(paks)!);
        Directory.Delete(Path.Combine(root, "Game"));
        Directory.Delete(root);
    }
}

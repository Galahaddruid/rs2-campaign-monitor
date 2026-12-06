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
        File.Delete(configPath);
        Directory.Delete(win64);
        Directory.Delete(Path.GetDirectoryName(win64)!);
        Directory.Delete(paks);
        Directory.Delete(Path.GetDirectoryName(paks)!);
        Directory.Delete(Path.Combine(root, "Game"));
        Directory.Delete(root);
    }
}

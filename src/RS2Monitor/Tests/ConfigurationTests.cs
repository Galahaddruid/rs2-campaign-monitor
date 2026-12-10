using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace RS2Monitor;

internal static class ConfigurationTests
{
    public static async Task RunAsync(string temp, MainWindow window)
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
        var normalStartup = StartupOptions.Parse([]);
        window.Open(normalStartup);
        window.Activate();
        var setup = (SetupView)window.Content;
        Check(!SelfTest.Control<ToggleSwitch>(setup, "AutoCapture").IsEnabled);
        var folder = SelfTest.Control<TextBox>(setup, "FolderBox");
        Check(folder.Text == normalized);
        folder.Text = "";
        var save = SelfTest.Control<Button>(setup, "SaveButton");
        await SelfTest.InvokeAsync(save);
        Check(window.Content == setup && SelfTest.Control<TextBlock>(setup, "StatusText").Text ==
            "Select the game's installation folder (the folder containing Game).");
        var preview = Environment.GetEnvironmentVariable("RS2_SETUP_PREVIEW");
        if (!string.IsNullOrEmpty(preview)) await SelfTest.RenderPreviewAsync(setup, preview);

        // Save through the real setup view using the isolated fixture.
        File.WriteAllText(executable, "fixture");
        File.Delete(configPath);
        folder.Text = " " + normalized + " ";
        await SelfTest.InvokeAsync(save);
        var monitor = (MonitorView)window.Content;
        Check(SelfTest.Control<TextBox>(monitor, "GameDirectoryBox").Text == normalized);
        Check(Configuration.Load(configPath, out error).GameDirectory == normalized && error is null);
        Check(!SelfTest.Control<ToggleSwitch>(monitor, "AutoCapture").IsEnabled);
        Check(!SelfTest.Control<NumberBox>(monitor, "CaptureInterval").IsEnabled);
        Check(SelfTest.Control<TextBlock>(monitor, "WarningText").Visibility == Visibility.Visible);
        var initialSlider = SelfTest.Control<Slider>(monitor, "TransparencySlider");
        await SelfTest.WaitForLoadedAsync(initialSlider);
        initialSlider.Value = 70;
        Check(window.Transparency.ReadAlpha() == 77);
        await SelfTest.InvokeAsync(SelfTest.Control<Button>(monitor, "ChangeButton"));
        Check(!monitor.IsMonitoring);
        setup = (SetupView)window.Content;
        Check(window.Transparency.ReadAlpha() == 255);
        Check(SelfTest.Control<TextBox>(setup, "FolderBox").Text == normalized);
        save = SelfTest.Control<Button>(setup, "SaveButton");

        // Hold the staging file open to exercise the actual save failure and retry.
        using (File.Open(configPath + ".tmp", FileMode.Create, FileAccess.Write, FileShare.None))
        {
            await SelfTest.InvokeAsync(save);
            Check(window.Content == setup && SelfTest.Control<TextBlock>(setup, "StatusText").Text ==
                "Cannot save config.json. Place the monitor in a folder you can write to.");
        }
        Check(Configuration.Load(configPath, out error).GameDirectory == normalized && error is null);

        var modDirectory = Path.Combine(win64, "Mods", "RS2ConsoleProbe", "scripts");
        Directory.CreateDirectory(modDirectory);
        var modEntry = Path.Combine(modDirectory, "main.lua");
        File.WriteAllText(modEntry, "");
        await SelfTest.InvokeAsync(save);
        monitor = (MonitorView)window.Content;
        var slider = SelfTest.Control<Slider>(monitor, "TransparencySlider");
        Check(slider.Value == 0 && SelfTest.Control<TextBlock>(monitor, "TransparencyValue").Text == "0%");
        Check(window.Transparency.ReadAlpha() == 255);
        var auto = SelfTest.Control<ToggleSwitch>(monitor, "AutoCapture");
        Check(auto.IsEnabled && monitor.IsMonitoring);
        auto.IsOn = true;
        var controlFile = Path.Combine(win64, "RS2-auto-capture.txt");
        Check(File.ReadAllText(controlFile).StartsWith("v1 500 "));
        var onTop = SelfTest.Control<ToggleSwitch>(monitor, "OnTop");
        await SelfTest.WaitForLoadedAsync(onTop);
        Check(onTop.Focus(FocusState.Programmatic));
        var focused = FocusManager.GetFocusedElement(onTop.XamlRoot);
        var presenter = (OverlappedPresenter)window.AppWindow.Presenter;
        onTop.IsOn = true;
        Check(presenter.IsAlwaysOnTop && focused is not null && FocusManager.GetFocusedElement(onTop.XamlRoot) == focused);
        slider.Value = 35;
        Check(window.Transparency.ReadAlpha() == 166 && auto.IsOn && presenter.IsAlwaysOnTop);
        Check(FocusManager.GetFocusedElement(onTop.XamlRoot) == focused);
        onTop.IsOn = false;
        Check(!presenter.IsAlwaysOnTop && FocusManager.GetFocusedElement(onTop.XamlRoot) == focused);
        onTop.IsOn = true;
        await SelfTest.InvokeAsync(SelfTest.Control<Button>(monitor, "ChangeButton"));
        Check(window.Content is SetupView && !monitor.IsMonitoring && !presenter.IsAlwaysOnTop);
        Check(window.Transparency.ReadAlpha() == 255);
        Check(File.ReadAllText(controlFile) == "off\n");
        File.Delete(controlFile);
        File.Delete(modEntry);
        Directory.Delete(modDirectory);
        Directory.Delete(Path.Combine(win64, "Mods", "RS2ConsoleProbe"));
        Directory.Delete(Path.Combine(win64, "Mods"));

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

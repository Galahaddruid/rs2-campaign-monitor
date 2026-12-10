using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace RS2Monitor;

internal static class SelfTest
{
    public static async Task<int> RunAsync()
    {
        var testDirectory = Path.Combine(Path.GetTempPath(), "rs2-test-" + Guid.NewGuid());
        Directory.CreateDirectory(testDirectory);
        var path = Path.Combine(testDirectory, "capture.json");
        MainWindow? window = null;
        var closed = false;
        try
        {
            BuildIdentityTests.Run();
            window = new MainWindow(Path.Combine(testDirectory, "config.json"));
            window.Closed += (_, _) => closed = true;
            TestAssert.Check(window.DispatcherQueue.HasThreadAccess);
            await ConfigurationTests.RunAsync(testDirectory, window);
            var valid = SnapshotTests.Run(path);
            var fixture = ProbeLogTests.Run(path);
            await MonitorViewTests.RunAsync(window, testDirectory, path, valid, fixture);

            return 0;
        }
        catch (Exception e) { File.WriteAllText(path + ".failure.txt", e.ToString()); return 1; }
        finally
        {
            if (!closed) window?.Close();
            if (File.Exists(path)) File.Delete(path);
            var controlFile = Path.Combine(testDirectory, "RS2-auto-capture.txt");
            if (File.Exists(controlFile)) File.Delete(controlFile);
            if (!Directory.EnumerateFileSystemEntries(testDirectory).Any()) Directory.Delete(testDirectory);
        }
    }

    internal static T Control<T>(FrameworkElement view, string name) where T : FrameworkElement =>
        view.FindName(name) as T ?? throw new Exception($"Missing {typeof(T).Name}: {name}");

    internal static async Task WaitForLoadedAsync(FrameworkElement element)
    {
        if (element.IsLoaded) return;
        var loaded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnLoaded(object sender, RoutedEventArgs args) => loaded.TrySetResult();
        element.Loaded += OnLoaded;
        try { await loaded.Task.WaitAsync(TimeSpan.FromSeconds(10)); }
        finally { element.Loaded -= OnLoaded; }
    }

    internal static async Task InvokeAsync(Button button)
    {
        await WaitForLoadedAsync(button);
        var queue = button.DispatcherQueue;
        ((IInvokeProvider)new ButtonAutomationPeer(button)).Invoke();
        // Let the Click and resulting navigation run before inspecting the view.
        var dispatched = new TaskCompletionSource();
        if (!queue.TryEnqueue(DispatcherQueuePriority.Low, () => dispatched.SetResult()))
            throw new InvalidOperationException("The UI dispatcher is shutting down.");
        await dispatched.Task;
    }

    internal static async Task RenderPreviewAsync(FrameworkElement view, string? path)
    {
        view.UpdateLayout();
        var bitmap = new RenderTargetBitmap();
        await bitmap.RenderAsync(view);
        TestAssert.Check(bitmap.PixelWidth > 0 && bitmap.PixelHeight > 0);
        if (string.IsNullOrEmpty(path)) return;

        using var pixels = DataReader.FromBuffer(await bitmap.GetPixelsAsync());
        var bytes = new byte[pixels.UnconsumedBufferLength];
        pixels.ReadBytes(bytes);
        using var file = File.Create(path);
        using var stream = file.AsRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
        var dpi = 96 * view.XamlRoot.RasterizationScale;
        encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied,
            (uint)bitmap.PixelWidth, (uint)bitmap.PixelHeight, dpi, dpi, bytes);
        await encoder.FlushAsync();
    }
}

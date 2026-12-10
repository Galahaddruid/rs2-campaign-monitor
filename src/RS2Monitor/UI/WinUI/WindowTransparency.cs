using System.ComponentModel;
using System.Runtime.InteropServices;
using WinRT.Interop;

namespace RS2Monitor;

internal sealed class WindowTransparency(MainWindow window)
{
    const int GwlExStyle = -20;
    const int WsExLayered = 0x00080000;
    const uint LwaAlpha = 0x00000002;

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    static extern nint GetWindowLongPtrW(nint hwnd, int index);

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    static extern nint SetWindowLongPtrW(nint hwnd, int index, nint value);

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool SetLayeredWindowAttributes(nint hwnd, uint colorKey, byte alpha, uint flags);

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool GetLayeredWindowAttributes(nint hwnd, out uint colorKey, out byte alpha, out uint flags);

    internal static byte ToAlpha(int percent)
    {
        if (percent is < 0 or > 70) throw new ArgumentOutOfRangeException(nameof(percent));
        return (byte)Math.Round(255.0 * (100 - percent) / 100, MidpointRounding.AwayFromZero);
    }

    internal (int? Percent, string? Error) Apply(int percent)
    {
        var error = TrySetAlpha(ToAlpha(percent));
        if (error is null) return (percent, null);

        var message = $"Could not set transparency to {percent}%. {error}";
        var recoveryError = TrySetAlpha(255);
        if (recoveryError is null) return (0, $"{message} Restored to 0% (opaque).");
        return (null, $"{message} Opaque recovery also failed. {recoveryError} Current transparency is unknown.");
    }

    nint GetHandle()
    {
        if (!window.DispatcherQueue.HasThreadAccess)
            throw new InvalidOperationException("Window transparency requires the UI thread.");
        var hwnd = WindowNative.GetWindowHandle(window);
        if (hwnd == 0) throw new InvalidOperationException("The window handle is unavailable.");
        return hwnd;
    }

    string? TrySetAlpha(byte expected)
    {
        try
        {
            var hwnd = GetHandle();
            var style = GetWindowLongPtrW(hwnd, GwlExStyle);
            var error = Marshal.GetLastPInvokeError();
            // Zero is a valid style. .NET clears last error before each SetLastError=true import.
            if (style == 0 && error != 0) throw NativeError(nameof(GetWindowLongPtrW), error);
            if ((style & WsExLayered) == 0)
            {
                var previous = SetWindowLongPtrW(hwnd, GwlExStyle, style | WsExLayered);
                error = Marshal.GetLastPInvokeError();
                if (previous == 0 && error != 0) throw NativeError(nameof(SetWindowLongPtrW), error);
            }
            if (!SetLayeredWindowAttributes(hwnd, 0, expected, LwaAlpha))
                throw NativeError(nameof(SetLayeredWindowAttributes), Marshal.GetLastPInvokeError());
            var actual = ReadAlpha(hwnd);
            return actual == expected ? null : $"Expected window alpha {expected}, but read {actual}.";
        }
        catch (Exception e) when (e is ExternalException or InvalidOperationException)
        { return e.Message; }
    }

    internal byte ReadAlpha() => ReadAlpha(GetHandle());

    static byte ReadAlpha(nint hwnd)
    {
        if (!GetLayeredWindowAttributes(hwnd, out _, out var alpha, out var flags))
            throw NativeError(nameof(GetLayeredWindowAttributes), Marshal.GetLastPInvokeError());
        if ((flags & LwaAlpha) == 0)
            throw new InvalidOperationException("Window alpha was not enabled on readback.");
        return alpha;
    }

    static Win32Exception NativeError(string api, int code) => new(code, $"{api} failed (Win32 error {code}).");
}

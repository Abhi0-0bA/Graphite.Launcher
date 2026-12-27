// Publisher: Abhiraj Singh
using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace GraphiteLauncher.Editor;

// WPF deactivation covers normal windows and Alt+Tab. The PowerToys Dock
// can receive clicks without activating, so watch button transitions only
// while a panel is visible. No keyboard hooks or pointer-leave dismissal.
internal sealed partial class FlyoutLifetime
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(24) };
    private readonly Window _window;
    private readonly Func<bool> _hold;
    private bool _pressed, _closing, _finished;
    internal bool Closing => _closing;
    [LibraryImport("user32")] private static partial short GetAsyncKeyState(int key);
    private static bool ButtonDown() => GetAsyncKeyState(1) < 0 || GetAsyncKeyState(2) < 0 || GetAsyncKeyState(4) < 0;

    internal FlyoutLifetime(Window window, Func<bool> hold)
    {
        _window = window;
        _hold = hold;
        PopupMotion.Enter(window);
        window.Loaded += (_, _) => { _pressed = ButtonDown(); _timer.Start(); };
        window.Closed += (_, _) => _timer.Stop();
        window.Deactivated += (_, _) =>
        {
            _ = window.Dispatcher.InvokeAsync(() =>
            {
                if (!window.IsActive && window.IsVisible && !_closing && !_hold()) window.Close();
            }, DispatcherPriority.Background);
        };
        window.Closing += (_, e) =>
        {
            if (_finished || !window.IsVisible || !SystemParameters.ClientAreaAnimation || window.Dispatcher.HasShutdownStarted) return;
            e.Cancel = true;
            if (_closing) return;
            _closing = true;
            _timer.Stop();
            PopupMotion.Exit(window, () =>
            {
                _finished = true;
                _ = window.Dispatcher.InvokeAsync(() => { if (window.IsVisible) window.Close(); });
            });
        };
        _timer.Tick += (_, _) => CheckClick();
    }

    private void CheckClick()
    {
        bool down = ButtonDown(), clicked = down && !_pressed;
        _pressed = down;
        if (!clicked || !_window.IsVisible || _hold() || GetCursorPos(out var p) == 0) return;
        var point = _window.PointFromScreen(new Point(p.X, p.Y));
        if (point.X < 0 || point.Y < 0 || point.X >= _window.ActualWidth || point.Y >= _window.ActualHeight)
            _window.Close();
    }

    [StructLayout(LayoutKind.Sequential)] private struct PointPx { internal int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct Bounds { internal int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct MonitorInfo { internal int Size; internal Bounds Screen, Work; internal uint Flags; }
    [LibraryImport("user32")] private static partial int GetCursorPos(out PointPx point);
    [LibraryImport("user32")] private static partial nint MonitorFromPoint(PointPx point, uint flags);
    [LibraryImport("user32", EntryPoint = "GetMonitorInfoW")] private static partial int GetMonitorInfo(nint monitor, ref MonitorInfo info);
    [LibraryImport("user32")] private static partial int SetWindowPos(nint hwnd, nint after, int x, int y, int width, int height, uint flags);
    [LibraryImport("shcore")] private static partial int GetDpiForMonitor(nint monitor, int type, out uint x, out uint y);

    internal static void Position(Window window)
    {
        GetCursorPos(out var cursor);
        var monitor = MonitorFromPoint(cursor, 2);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (GetMonitorInfo(monitor, ref info) == 0) { window.WindowStartupLocation = WindowStartupLocation.CenterScreen; return; }
        double scale = GetDpiForMonitor(monitor, 0, out var dpi, out _) == 0 ? dpi / 96d : 1;
        var r = info.Work;
        int gap = (int)(8 * scale);
        window.Width = Math.Min(window.Width, (r.Right - r.Left - 2 * gap) / scale);
        window.Height = Math.Min(window.Height, (r.Bottom - r.Top - 2 * gap) / scale);
        int w = (int)(window.Width * scale), h = (int)(window.Height * scale);
        int x = Math.Clamp(cursor.X - w / 2, r.Left + gap, r.Right - w - gap);
        int y = cursor.Y + h + 2 * gap < r.Bottom ? cursor.Y + gap : cursor.Y - h - gap;
        y = Math.Clamp(y, r.Top + gap, r.Bottom - h - gap);
        _ = SetWindowPos(new WindowInteropHelper(window).EnsureHandle(), -1, x, y, w, h, 0x10);
    }
}

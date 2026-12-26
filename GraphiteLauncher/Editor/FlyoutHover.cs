using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace GraphiteLauncher.Editor;

// One hover lifetime for all Graphite flyouts. A short grace period lets the
// pointer travel from the dock to the panel, and interactive permission prompts
// can temporarily suspend dismissal.
internal sealed partial class FlyoutHover
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(50) };
    private long _outsideSince;
    private long _graceUntil;
    private readonly nint _dock;
    private nint _flyout;
    private const double EdgePadding = 8; // DIPs, scaled to native screen pixels.
    private const double MaxBridgeGap = 48;

    internal FlyoutHover(Window window, Func<bool> hold)
    {
        _dock = DockHoverZone.Capture();
        window.Loaded += (_, _) => { _flyout = new WindowInteropHelper(window).Handle; Grace(350); _timer.Start(); };
        window.Closed += (_, _) => _timer.Stop();
        _timer.Tick += (_, _) =>
        {
            if (!window.IsVisible || hold() || window.IsMouseOver || DockHoverZone.IsHovering(_dock) || IsInHotZone() ||
                Environment.TickCount64 < _graceUntil) { _outsideSince = 0; return; }
            if (_outsideSince == 0) _outsideSince = Environment.TickCount64;
            else if (Environment.TickCount64 - _outsideSince >= FlyoutAppearance.Current.HoverDelay) window.Close();
        };
    }

    internal void Grace(int milliseconds) => _graceUntil = Environment.TickCount64 + milliseconds;

    private bool IsInHotZone()
    {
        if (_flyout == 0 || GetCursorPos(out var cursor) == 0 || !TryBounds(_flyout, out var panel)) return false;
        var dpi = GetDpiForWindow(_flyout);
        double scale = dpi == 0 ? 1 : dpi / 96d;
        var dock = TryBounds(_dock, out var dockBounds) ? dockBounds : Rect.Empty;
        return ContainsHotZone(panel, dock, new Point(cursor.X, cursor.Y), EdgePadding * scale, MaxBridgeGap * scale);
    }

    // This is geometry only: the invisible margin and bridge never intercept
    // mouse clicks or alter the window's size. Limit the bridge to the shared
    // span of the two windows, including docks on the left/right or bottom.
    internal static bool ContainsHotZone(Rect panel, Rect dock, Point cursor, double padding, double maxGap)
    {
        if (panel.IsEmpty) return false;
        var margin = panel;
        margin.Inflate(padding, padding);
        if (margin.Contains(cursor)) return true;
        if (dock.IsEmpty) return false;

        double left = Math.Max(panel.Left, dock.Left), right = Math.Min(panel.Right, dock.Right);
        if (right > left)
        {
            double top = Math.Min(panel.Bottom, dock.Bottom), bottom = Math.Max(panel.Top, dock.Top);
            if (bottom >= top && bottom - top <= maxGap && cursor.X >= left - padding && cursor.X <= right + padding &&
                cursor.Y >= top && cursor.Y <= bottom) return true;
        }

        double upper = Math.Max(panel.Top, dock.Top), lower = Math.Min(panel.Bottom, dock.Bottom);
        if (lower > upper)
        {
            double start = Math.Min(panel.Right, dock.Right), end = Math.Max(panel.Left, dock.Left);
            if (end >= start && end - start <= maxGap && cursor.Y >= upper - padding && cursor.Y <= lower + padding &&
                cursor.X >= start && cursor.X <= end) return true;
        }
        return false;
    }

    private static bool TryBounds(nint hwnd, out Rect bounds)
    {
        bounds = Rect.Empty;
        if (hwnd == 0 || IsWindowVisible(hwnd) == 0 || GetWindowRect(hwnd, out var rect) == 0 ||
            rect.Right <= rect.Left || rect.Bottom <= rect.Top) return false;
        bounds = new Rect(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top);
        return true;
    }

    [StructLayout(LayoutKind.Sequential)] private struct PointPx { internal int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct Bounds { internal int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct MonitorInfo { internal int Size; internal Bounds Screen, Work; internal uint Flags; }
    [LibraryImport("user32")] private static partial int GetCursorPos(out PointPx point);
    [LibraryImport("user32")] private static partial int GetWindowRect(nint hwnd, out Bounds bounds);
    [LibraryImport("user32")] private static partial int IsWindowVisible(nint hwnd);
    [LibraryImport("user32")] private static partial uint GetDpiForWindow(nint hwnd);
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

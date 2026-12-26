using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace GraphiteLauncher.Editor;

// Capture the real host HWND rather than guessing a desktop strip.
internal static partial class DockHoverZone
{
    private static nint _lastRoot;
    private static long _lastSeen;
    [StructLayout(LayoutKind.Sequential)] private struct Point { internal int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct Rect { internal int Left, Top, Right, Bottom; }
    [LibraryImport("user32")] private static partial int GetCursorPos(out Point point);
    [LibraryImport("user32")] private static partial nint WindowFromPoint(Point point);
    [LibraryImport("user32")] private static partial nint GetAncestor(nint window, uint flags);
    [LibraryImport("user32")] private static partial int GetWindowRect(nint window, out Rect rect);
    [LibraryImport("user32")] private static partial int IsWindowVisible(nint window);
    [LibraryImport("user32")] private static partial uint GetWindowThreadProcessId(nint window, out uint pid);

    internal static void Remember(nint host)
    {
        var root = GetAncestor(host, 2);
        if (root == 0) return;
        Volatile.Write(ref _lastRoot, root);
        Interlocked.Exchange(ref _lastSeen, Environment.TickCount64);
    }
    internal static nint Capture()
    {
        if (GetCursorPos(out var p) == 0) return 0;
        var root = GetAncestor(WindowFromPoint(p), 2);
        if (IsHost(root)) { Remember(root); return root; }
        var last = Volatile.Read(ref _lastRoot);
        return Environment.TickCount64 - Interlocked.Read(ref _lastSeen) < 3000 && Contains(last, p) && IsHost(last) ? last : 0;
    }
    private static bool IsHost(nint window)
    {
        if (window == 0) return false;
        GetWindowThreadProcessId(window, out uint pid);
        try
        {
            using var process = Process.GetProcessById((int)pid);
            return process.ProcessName is "Microsoft.CmdPal.UI" or "PowerToys.CommandPalette" or "CommandPalette";
        }
        catch (Exception) { return false; }
    }
    private static bool Contains(nint window, Point p) => window != 0 && IsWindowVisible(window) != 0 &&
        GetWindowRect(window, out var rect) != 0 && p.X >= rect.Left && p.X < rect.Right && p.Y >= rect.Top && p.Y < rect.Bottom;
    internal static bool IsHovering(nint dock)
    {
        if (dock == 0 || GetCursorPos(out var point) == 0 || !Contains(dock, point)) return false;
        var root = GetAncestor(WindowFromPoint(point), 2);
        if (root == dock) return true;
        // Host tooltips and Graphite's volume overlay may cover the actual dock.
        GetWindowThreadProcessId(root, out uint hoveredPid);
        GetWindowThreadProcessId(dock, out uint dockPid);
        return dockPid != 0 && (hoveredPid == dockPid || hoveredPid == Environment.ProcessId);
    }
}

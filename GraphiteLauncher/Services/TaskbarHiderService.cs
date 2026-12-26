using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace GraphiteLauncher.Services;

// Optional, extension-lifetime taskbar hider. Only hide Explorer's real taskbars;
// ManagedShell can create another window with the same class name.
internal sealed partial class TaskbarHiderService : IDisposable
{
    internal const string LegacyToggle = @"Local\Graphite.TaskbarHider.Toggle";
    private readonly object _gate = new();
    private readonly Timer _timer;
    private readonly Dictionary<nint, uint> _hidden = [];
    private bool _enabled, _disposed;
    private long _pauseUntil;

    internal TaskbarHiderService() => _timer = new Timer(_ => Tick(), null, Timeout.Infinite, Timeout.Infinite);

    internal static bool LegacyRunning()
    {
        try { using var request = EventWaitHandle.OpenExisting(LegacyToggle); return true; }
        catch (WaitHandleCannotBeOpenedException) { return false; }
        catch (UnauthorizedAccessException) { return true; }
    }

    internal void SetEnabled(bool enabled)
    {
        lock (_gate)
        {
            if (_disposed || _enabled == enabled) return;
            _enabled = enabled;
            _pauseUntil = 0;
            _timer.Change(enabled ? 0 : Timeout.Infinite, enabled ? 500 : Timeout.Infinite);
            if (!enabled) Restore();
        }
    }

    // Keep the existing five-minute pause interaction, but never run two hiders.
    internal bool TogglePause()
    {
        lock (_gate)
        {
            if (_disposed || !_enabled || LegacyRunning()) return false;
            if (_pauseUntil > Environment.TickCount64) _pauseUntil = 0;
            else { _pauseUntil = Environment.TickCount64 + 300000; Restore(); }
            return true;
        }
    }

    private void Tick()
    {
        lock (_gate)
        {
            if (_disposed || !_enabled) return;
            if (LegacyRunning() || _pauseUntil > Environment.TickCount64) { Restore(); return; }
            var taskbars = NativeTaskbars();
            foreach (var (window, owner) in taskbars)
            {
                if (IsWindowVisible(window) != 0 && ShowWindowAsync(window, 0) != 0)
                    _hidden[window] = owner;
            }
        }
    }

    private void Restore()
    {
        var taskbars = NativeTaskbars();
        foreach (var (window, owner) in _hidden)
            if (taskbars.TryGetValue(window, out uint currentOwner) && owner == currentOwner)
                _ = ShowWindowAsync(window, 4); // SW_SHOWNOACTIVATE; never restore another process's window.
        _hidden.Clear();
    }

    private static Dictionary<nint, uint> NativeTaskbars()
    {
        var result = new Dictionary<nint, uint>();
        var shell = GetShellWindow();
        if (shell == 0 || GetWindowThreadProcessId(shell, out uint explorer) == 0 || explorer == 0) return result;
        foreach (var name in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" })
        {
            nint window = 0;
            while ((window = FindWindowEx(0, window, name, null)) != 0)
            {
                if (GetWindowThreadProcessId(window, out uint owner) != 0 && owner == explorer)
                    result[window] = owner;
            }
        }
        return result;
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _timer.Dispose();
            Restore();
        }
    }

    [LibraryImport("user32")] private static partial nint GetShellWindow();
    [LibraryImport("user32")] private static partial uint GetWindowThreadProcessId(nint window, out uint processId);
    [LibraryImport("user32", EntryPoint = "FindWindowExW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint FindWindowEx(nint parent, nint after, string className, string? title);
    [LibraryImport("user32")] private static partial int IsWindowVisible(nint window);
    [LibraryImport("user32")] private static partial int ShowWindowAsync(nint window, int command);
}

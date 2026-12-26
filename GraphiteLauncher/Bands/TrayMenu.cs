using System;
using System.Threading;
using GraphiteLauncher.Editor;
using GraphiteLauncher.Services;

namespace GraphiteLauncher.Bands;

internal static class TrayMenu
{
    private const string Toggle = @"Local\Graphite.TaskbarHider.Toggle";

    internal static void Open() => _ = Desktop.Dispatcher.InvokeAsync(TrayWindow.Open);

    // An explicit user-requested pause remains available, but icon actions never reveal the taskbar.
    internal static bool ToggleTaskbar()
    {
        try
        {
            using var request = EventWaitHandle.OpenExisting(Toggle);
            return request.Set();
        }
        catch (WaitHandleCannotBeOpenedException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    // Snapshot-only fallback: focus a currently existing window, never launch a cache entry.
    // Actual native tray callbacks are handled by ManagedTraySession on the tray window STA.
    internal static bool Run(TrayEntry entry, bool menu) => !menu &&
        WindowFocus.TryFocus(new("tray", entry.Name, "path", entry.Path, ""));
}

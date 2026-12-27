// Publisher: Abhiraj Singh
using System;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace GraphiteLauncher.Services;

// Install and remove out-of-context hooks on the same message-pumping thread.
internal static class WindowChanges
{
    private delegate void Callback(nint hook, uint kind, nint hwnd, int obj, int child, uint thread, uint time);
    private static readonly Callback Listener = OnEvent;
    private static nint _windows, _foreground;
    private static Action? _changed;
    private static DispatcherTimer? _batch;

    [DllImport("user32.dll")]
    private static extern nint SetWinEventHook(uint first, uint last, nint module, Callback callback,
        uint process, uint thread, uint flags);
    [DllImport("user32.dll")]
    private static extern int UnhookWinEvent(nint hook);
    [DllImport("user32.dll")]
    private static extern nint GetAncestor(nint hwnd, uint flags);

    internal static void Subscribe(Action action)
    {
        _changed -= action;
        _changed += action;
        if (_batch != null) return;
        _batch = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(45) };
        _batch.Tick += Flush;
        _windows = SetWinEventHook(0x8001, 0x8003, 0, Listener, 0, 0, 0); // destroy, show, hide
        _foreground = SetWinEventHook(3, 3, 0, Listener, 0, 0, 0);
    }

    internal static void Unsubscribe(Action action)
    {
        _changed -= action;
        if (_changed != null || _batch == null) return;
        _batch.Stop();
        _batch.Tick -= Flush;
        _batch = null;
        if (_windows != 0) _ = UnhookWinEvent(_windows);
        if (_foreground != 0) _ = UnhookWinEvent(_foreground);
        _windows = _foreground = 0;
    }

    private static void OnEvent(nint hook, uint kind, nint hwnd, int obj, int child, uint thread, uint time)
    {
        if (hwnd == 0 || obj != 0 || child != 0 || _batch is not { IsEnabled: false } batch) return;
        var root = GetAncestor(hwnd, 2);
        if (root == hwnd || (root == 0 && kind == 0x8001)) batch.Start();
    }

    private static void Flush(object? sender, EventArgs e)
    {
        _batch?.Stop();
        _changed?.Invoke();
    }
}

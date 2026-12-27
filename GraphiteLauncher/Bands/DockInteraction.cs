// Publisher: Abhiraj Singh
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using GraphiteLauncher.Editor;

namespace GraphiteLauncher.Bands;

// CmdPal owns the Dock HWND. The SDK supplies click commands only. Identify
// the two gesture targets through their accessible tooltips in the host window.
// Never infer a target from an absolute coordinate or capture global input.
internal sealed partial class DockInteraction : IDisposable
{
    internal const string VolumeHint = "Graphite volume";
    internal const string PaletteHint = "Graphite Launcher · Command Palette";
    private readonly MediaBand _media;
    private readonly Timer _timer;
    private int _busy;
    private volatile bool _disposed;
    private uint _pid;
    private bool _isHost;
    private long _entered;
    private string _hover = "";
    private VolumeSurface? _surface;
    private NativePoint _lastPoint;
    private nint _lastWindow;
    private long _nextCheck;

    internal DockInteraction(MediaBand media)
    {
        _media = media;
        _timer = new Timer(_ => Tick(), null, 500, 125);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint { internal int X, Y; }

    [LibraryImport("user32")]
    private static partial int GetCursorPos(out NativePoint point);
    [LibraryImport("user32")]
    private static partial nint WindowFromPoint(NativePoint point);
    [LibraryImport("user32")]
    private static partial uint GetWindowThreadProcessId(nint window, out uint pid);

    internal static string Gesture(string? hint)
    {
        // WinUI can expose the tooltip as either the help text or the name.
        // The host joins a visible title and subtitle with a newline.
        if (string.IsNullOrEmpty(hint)) return "";
        var line = hint[(hint.LastIndexOf('\n') + 1)..];
        if (line == PaletteHint) return PaletteHint;
        return line == VolumeHint || line.StartsWith(VolumeHint + " · ", StringComparison.Ordinal)
            ? VolumeHint : "";
    }

    private static string Identify(Point point, uint pid, out Rect bounds)
    {
        bounds = Rect.Empty;
        var el = AutomationElement.FromPoint(point);
        for (var i = 0; el != null && i < 7; i++, el = TreeWalker.RawViewWalker.GetParent(el))
        {
            var current = el.Current;
            if (current.ProcessId != pid) break;
            var rect = current.BoundingRectangle;
            if (rect.Width > 240 || rect.Height > 160) break;
            if (rect.Width < 6 || rect.Height < 6 || !rect.Contains(point)) continue;
            var target = Gesture(current.HelpText);
            if (target.Length == 0) target = Gesture(current.Name);
            if (target.Length > 0)
            {
                bounds = rect;
                return target;
            }
        }
        return "";
    }

    private void Tick()
    {
        if (_disposed || Interlocked.Exchange(ref _busy, 1) != 0) return;
        try
        {
            if (GetCursorPos(out var p) == 0) return;
            var window = WindowFromPoint(p);
            var now = Environment.TickCount64;
            if (window == _lastWindow && p.X == _lastPoint.X && p.Y == _lastPoint.Y && now < _nextCheck) return;
            _lastPoint = p;
            _lastWindow = window;
            _nextCheck = now + 1000;
            _ = GetWindowThreadProcessId(window, out var pid);
            if (pid != _pid)
            {
                var wasHost = _isHost;
                _pid = pid;
                _isHost = false;
                if (pid > 0 && pid != Environment.ProcessId)
                {
                    using var process = Process.GetProcessById((int)pid);
                    _isHost = process.ProcessName is "Microsoft.CmdPal.UI" or "PowerToys.CommandPalette" or "CommandPalette";
                }
                if (wasHost != _isHost && !_disposed)
                    _timer.Change(_isHost ? 50 : 125, _isHost ? 50 : 125);
            }
            if (!_isHost)
            {
                if (pid != Environment.ProcessId) _hover = "";
                return;
            }

            var target = Identify(new Point(p.X, p.Y), pid, out var rect);
            if (target != _hover)
            {
                _entered = now;
                _hover = target;
            }
            if (target == PaletteHint && _entered != 0)
            {
                _nextCheck = now + 100;
                if (now - _entered < 450) return;
                _entered = 0;
                if (!_disposed) BandCommand.Open("x-cmdpal://");
            }
            else if (target == VolumeHint && !_disposed)
            {
                var state = _media.Adjust();
                _ = Desktop.Dispatcher.InvokeAsync(() =>
                {
                    if (_disposed || GetCursorPos(out var at) == 0 || WindowFromPoint(at) != window ||
                        !rect.Contains(at.X, at.Y)) return;
                    _surface ??= new VolumeSurface(_media);
                    _surface.Place(rect, state);
                });
            }
        }
        catch (Exception) { _hover = ""; } // Host is hidden, restarting, or inaccessible.
        finally { Volatile.Write(ref _busy, 0); }
    }

    public void Dispose()
    {
        _disposed = true;
        _timer.Dispose();
        if (_surface != null) _ = Desktop.Dispatcher.InvokeAsync(_surface.Close);
    }
}

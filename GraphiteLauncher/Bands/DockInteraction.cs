using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using GraphiteLauncher.Editor;

namespace GraphiteLauncher.Bands;

// CmdPal owns the Dock HWND. The SDK supplies click commands only. Identify
// just our two icon-only cells via their accessible titles in the host window.
// Never infer a target from an absolute coordinate or capture global input.
internal sealed partial class DockInteraction : IDisposable
{
    // Distinct zero-width titles keep compact mode icon-only. The readable
    // command names and subtitles remain available to the palette.
    internal const string VolumeTitle = "\u200B\u2060\u2060\u200B";
    internal const string PaletteTitle = "\u200B\u2060\u200B\u2060";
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
            var name = current.Name;
            if (name == VolumeTitle || name == PaletteTitle)
            {
                bounds = rect;
                return name;
            }
            // Some WinUI builds hit-test the item rather than its named grid.
            var grid = el.FindFirst(TreeScope.Children, new OrCondition(
                new PropertyCondition(AutomationElement.NameProperty, VolumeTitle),
                new PropertyCondition(AutomationElement.NameProperty, PaletteTitle)));
            if (grid != null && grid.Current.BoundingRectangle.Contains(point))
            {
                bounds = grid.Current.BoundingRectangle;
                return grid.Current.Name;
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
                _pid = pid;
                _isHost = false;
                if (pid > 0 && pid != Environment.ProcessId)
                {
                    using var process = Process.GetProcessById((int)pid);
                    _isHost = process.ProcessName is "Microsoft.CmdPal.UI" or "PowerToys.CommandPalette" or "CommandPalette";
                }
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
            if (target == PaletteTitle && _entered != 0)
            {
                _nextCheck = now + 100;
                if (now - _entered < 450) return;
                _entered = 0;
                if (!_disposed) BandCommand.Open("x-cmdpal://");
            }
            else if (target == VolumeTitle && !_disposed)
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

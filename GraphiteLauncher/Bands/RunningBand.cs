// Publisher: Abhiraj Singh
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using GraphiteLauncher.Artwork;
using GraphiteLauncher.Models;
using GraphiteLauncher.Services;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace GraphiteLauncher.Bands;

// Track individual top-level windows. No enumeration while the band is disabled.
internal sealed class RunningBand : IDisposable
{
    private readonly Timer _timer;
    private readonly object _gate = new();
    private readonly Dictionary<(nint, uint), ListItem> _items = [];
    private readonly Dictionary<string, IconInfo> _icons = new(StringComparer.OrdinalIgnoreCase);
    private readonly string _path;
    private int _busy;
    private volatile bool _enabled;
    private readonly Dictionary<uint, (string Path, string AppId)> _processes = [];
    internal WrappedDockItem Band { get; } = new([], "org.graphite.launcher.running", "Graphite Launcher: Running Applications")
        { Icon = GraphiteIcons.For("graphite:app") };

    internal RunningBand(string path)
    {
        _path = path;
        _timer = new Timer(_ => Refresh());
    }

    internal void Enable(bool enabled)
    {
        lock (_gate)
        {
            if (_enabled == enabled) return;
            _enabled = enabled;
            _timer.Change(enabled ? 0 : Timeout.Infinite, enabled ? 1500 : Timeout.Infinite);
            if (!enabled) { _items.Clear(); _icons.Clear(); Band.Items = []; }
        }
    }

    private void Refresh()
    {
        if (!_enabled || Interlocked.Exchange(ref _busy, 1) != 0) return;
        try
        {
            // One lookup per process per scan, including multi-window browsers.
            _processes.Clear();
            var windows = WindowFocus.Windows(_processes);
            lock (_gate)
            {
                if (!_enabled) return;
                var live = windows.Select(w => (w.Handle, w.Pid)).ToHashSet();
                bool changed = false;
                foreach (var key in _items.Keys.Where(k => !live.Contains(k)).ToArray()) changed |= _items.Remove(key);
                foreach (var w in windows)
                {
                    if (_items.TryGetValue((w.Handle, w.Pid), out var existing))
                    {
                        if (existing.Subtitle != w.Caption) existing.Subtitle = w.Caption;
                        continue;
                    }
                    _items.Add((w.Handle, w.Pid), Create(w));
                    changed = true;
                }
                if (changed) Band.Items = [.. _items.Values];
            }
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
        finally { _processes.Clear(); Volatile.Write(ref _busy, 0); }
    }

    private DockListItem Create(RunningWindow w)
    {
        if (!_icons.TryGetValue(w.Path, out var icon))
        {
            if (_icons.Count >= 64) _icons.Clear();
            icon = GraphiteIcons.For("graphite:app");
            try
            {
                using var native = System.Drawing.Icon.ExtractAssociatedIcon(w.Path);
                if (native != null)
                {
                    var image = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(native.Handle,
                        System.Windows.Int32Rect.Empty, System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
                    image.Freeze();
                    icon = DockIconFile.Create(ManagedTraySession.Grayscale(image));
                }
            }
            catch (Exception) { }
            _icons[w.Path] = icon;
        }
        string id = $"running.{w.Pid}.{w.Handle:X}";
        var focus = new BandCommand(id, "Bring to front", "app", () => WindowFocus.Act(w, false)) { Icon = icon };
        var pin = new BandCommand(id + ".pin", "Pin to Main Applications", "app", () => Pin(w));
        var close = new BandCommand(id + ".close", "Close window", "app", () => WindowFocus.Act(w, true));
        return new DockListItem(focus) { Title = "", Subtitle = w.Caption, Icon = icon,
            MoreCommands = [new CommandContextItem(focus), new CommandContextItem(pin), new CommandContextItem(close)] };
    }

    private void Pin(RunningWindow window)
    {
        var before = File.ReadAllText(_path);
        var config = JsonSerializer.Deserialize(before, LauncherJsonContext.Default.LauncherConfiguration)!;
        var entry = window.Shortcut;
        if (config.Launchers.Any(x => x.Target.Equals(entry.Target, StringComparison.OrdinalIgnoreCase))) return;
        config.Launchers.Add(entry);
        new ConfigurationStore(_path).Save(config, before);
        Editor.Desktop.Dispatcher.InvokeAsync(() => Editor.LauncherWindow.Pinned(before, entry));
    }

    public void Dispose() { Enable(false); _timer.Dispose(); }
}

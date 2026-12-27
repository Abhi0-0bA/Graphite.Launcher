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

// Launchers are the persistent, ordered pins. Live applications fill the remaining slots.
internal sealed class RunningBand : IDisposable
{
    internal sealed record Slot(LauncherEntry? Pin, RunningWindow? Window)
    {
        internal string Name => Pin?.Name ?? Window!.Name;
    }

    private readonly ConfigurationStore _store;
    private readonly Timer _timer;
    private readonly object _gate = new();
    private readonly Dictionary<string, IconInfo> _icons = new(StringComparer.OrdinalIgnoreCase);
    private LauncherEntry[] _pins = [];
    private Slot[] _last = [];
    private bool _enabled, _labels, _disposed;
    private int _busy, _version;
    internal WrappedDockItem Band { get; } = new([], "org.graphite.launcher.running", "Graphite Launcher: Running Applications")
        { Icon = GraphiteIcons.For("graphite:app") };

    internal RunningBand(ConfigurationStore store)
    {
        _store = store;
        _timer = new Timer(_ => Refresh());
    }

    internal static string Key(LauncherEntry entry)
    {
        try
        {
            if (entry.Kind == "browser") return LauncherPresets.BrowserPath();
            if (entry.Kind == "path")
            {
                var path = Environment.ExpandEnvironmentVariables(entry.Target);
                if (path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
                    path = WindowFocus.ShortcutExecutable(path) ?? path;
                return Path.GetFullPath(path);
            }
        }
        catch (Exception) { }
        return string.IsNullOrEmpty(entry.Target) ? entry.Id : entry.Target;
    }

    internal static Slot[] Merge(IEnumerable<LauncherEntry> pins, IEnumerable<RunningWindow> windows)
    {
        var apps = windows.GroupBy(w => w.AppId.Contains('!') ? w.AppId : w.Path, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First()).ToList();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<Slot>();
        foreach (var pin in pins)
        {
            var key = Key(pin);
            if (!seen.Add(key)) continue;
            var live = apps.FirstOrDefault(w => key.Equals(w.Path, StringComparison.OrdinalIgnoreCase) ||
                key.Equals(w.AppId, StringComparison.OrdinalIgnoreCase));
            if (live != null)
            {
                apps.Remove(live);
                if (!live.AppId.Contains('!')) seen.Add(live.Path);
                if (live.AppId.Length != 0) seen.Add(live.AppId);
            }
            result.Add(new(pin, live));
        }
        foreach (var w in apps.OrderBy(x => x.Pid)) result.Add(new(null, w));
        return [.. result];
    }

    internal void Configure(IEnumerable<LauncherEntry> entries, bool enabled, bool labels)
    {
        lock (_gate)
        {
            _version++;
            _pins = entries.ToArray();
            _enabled = enabled;
            _labels = labels;
            _timer.Change(0, enabled ? 1500 : Timeout.Infinite);
        }
    }

    private void Refresh()
    {
        if (Interlocked.Exchange(ref _busy, 1) != 0) return;
        int version = -1;
        try
        {
            LauncherEntry[] pins;
            bool enabled, labels;
            lock (_gate)
            {
                if (_disposed) return;
                version = _version;
                pins = _pins;
                enabled = _enabled;
                labels = _labels;
            }
            var slots = Merge(pins, enabled ? WindowFocus.Windows() : []);
            if (version == _published && slots.SequenceEqual(_last)) return;
            var items = slots.Select(slot => Create(slot, labels)).ToArray();
            lock (_gate)
            {
                if (_disposed || version != _version) return;
                Band.Items = items;
                _last = slots;
                _published = version;
            }
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
        finally
        {
            lock (_gate)
            {
                Volatile.Write(ref _busy, 0);
                if (!_disposed && version != _version) _timer.Change(0, _enabled ? 1500 : Timeout.Infinite);
            }
        }
    }

    private int _published = -1;

    private IconInfo IconFor(string path)
    {
        if (!_icons.TryGetValue(path, out var icon))
        {
            if (_icons.Count >= 64) _icons.Clear();
            icon = GraphiteIcons.For("graphite:app");
            try
            {
                using var native = System.Drawing.Icon.ExtractAssociatedIcon(path);
                if (native != null)
                {
                    var image = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(native.Handle,
                        System.Windows.Int32Rect.Empty, System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
                    image.Freeze();
                    icon = DockIconFile.Create(ManagedTraySession.Grayscale(image));
                }
            }
            catch (Exception) { }
            _icons[path] = icon;
        }
        return icon;
    }

    internal DockListItem Create(Slot slot, bool labels)
    {
        var w = slot.Window;
        var pin = slot.Pin;
        var entry = pin ?? w!.Shortcut;
        var path = w?.Path ?? (entry.Kind == "path" ? Environment.ExpandEnvironmentVariables(entry.Target) : "");
        var icon = entry.IconPath == "graphite:app" && path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? IconFor(path) : GraphiteIcons.For(entry.IconPath);
        var id = pin != null ? "app." + pin.Id : $"running.{w!.Pid}.{w.Handle:X}";
        var action = new BandCommand(id + (pin == null ? ".pin" : ".unpin"), pin == null ? "Pin" : "Unpin", "app",
            () => SetPinned(entry, pin == null));
        var item = new DockListItem(w == null ? new LaunchApplicationCommand(entry, _store) :
            new BandCommand(id, "Bring to front", "app", () => WindowFocus.Act(w, false)) { Icon = icon })
            { Title = labels ? slot.Name : "", Subtitle = w?.Caption ?? slot.Name, Icon = icon };
        // The host already provides the primary command as the first menu action.
        item.MoreCommands = w == null ? [new CommandContextItem(action)] :
            [new CommandContextItem(action), new CommandContextItem(new BandCommand(id + ".close", "Close window", "app", () => WindowFocus.Act(w, true)))];
        return item;
    }

    internal void SetPinned(LauncherEntry entry, bool add)
    {
        lock (_gate)
        {
            var before = File.ReadAllText(_store.FilePath);
            var config = JsonSerializer.Deserialize(before, LauncherJsonContext.Default.LauncherConfiguration)!;
            var key = Key(entry);
            bool Same(LauncherEntry other) => Key(other).Equals(key, StringComparison.OrdinalIgnoreCase);
            if (add == config.Launchers.Exists(Same)) return;
            if (add) config.Launchers.Add(entry);
            else config.Launchers.RemoveAll(Same);
            new ConfigurationStore(_store.FilePath).Save(config, before);
            Configure(config.Launchers, config.RunningApps, config.RunningLabels);
            Editor.Desktop.Dispatcher.InvokeAsync(() => Editor.LauncherWindow.PinsChanged(before, config, entry, add));
        }
    }

    public void Dispose()
    {
        lock (_gate) { _disposed = true; _timer.Dispose(); Band.Items = []; }
    }
}

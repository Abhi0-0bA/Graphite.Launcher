// Publisher: Abhiraj Singh
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GraphiteLauncher.Editor;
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
        internal bool IsMinimized { get; } = Window != null && WindowFocus.Minimized(Window);
        internal RunningWindow[] Others { get; init; } = [];
        internal bool Matches(Slot other) => Pin == other.Pin && Window == other.Window && IsMinimized == other.IsMinimized &&
            Others.AsSpan().SequenceEqual(other.Others);

    }

    private readonly ConfigurationStore _store;
    private readonly Timer _timer;
    private readonly object _gate = new();
    private static readonly Dictionary<(string, string, bool, bool), BitmapSource> Icons = new();
    private LauncherEntry[] _pins = [];
    private Slot[] _last = [];
    private DockListItem[] _lastItems = [];
    private bool _enabled, _labels, _disposed;
    private int _busy, _version, _pending;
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

    internal static Slot[] Merge(IEnumerable<LauncherEntry> pins, IEnumerable<RunningWindow> windows, bool includeUnpinned = true)
    {
        var apps = windows.GroupBy(w => w.IsEditor || w.AppId.Contains('!') ? w.AppId : w.Path, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.DistinctBy(w => w.Handle).ToArray()).ToList();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<Slot>();
        foreach (var pin in pins)
        {
            var key = Key(pin);
            if (!seen.Add(key)) continue;
            var group = apps.FirstOrDefault(g => g.Any(w => key.Equals(w.Path, StringComparison.OrdinalIgnoreCase) ||
                key.Equals(w.AppId, StringComparison.OrdinalIgnoreCase)));
            var live = group?[0];
            if (live != null)
            {
                apps.Remove(group!);
                if (!live.AppId.Contains('!')) seen.Add(live.Path);
                if (live.AppId.Length != 0) seen.Add(live.AppId);
            }
            result.Add(new(pin, live) { Others = group == null ? [] : group[1..] });
        }
        // EnumWindows returns Z order. Switching windows must not reorder the app icons.
        if (includeUnpinned)
            foreach (var group in apps.OrderBy(g => g.Min(w => w.Pid)))
                result.Add(new(null, group[0]) { Others = group[1..] });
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
            _timer.Change(0, PollInterval);
            _ = Desktop.Dispatcher.InvokeAsync(UpdateSubscription);
        }
    }

    internal void Resize()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _version++;
            _timer.Change(0, PollInterval);
        }
    }

    private int PollInterval => !_enabled && _pins.Length == 0 ? Timeout.Infinite : 4000;

    private void UpdateSubscription()
    {
        if (_disposed || PollInterval == Timeout.Infinite) WindowChanges.Unsubscribe(RequestRefresh);
        else WindowChanges.Subscribe(RequestRefresh);
    }

    private void RequestRefresh()
    {
        lock (_gate)
        {
            if (_disposed) return;
            if (_busy != 0) _pending = 1;
            else _timer.Change(0, PollInterval);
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
            var slots = Merge(pins, enabled || pins.Length != 0 ? WindowFocus.Windows() : [], enabled);
            // Most window events affect just one slot. Reuse the other commands,
            // icons and context menus until the profile or presentation changes.
            bool reuse = version == _published;
            DockListItem[]? items = reuse && slots.Length == _last.Length ? null : new DockListItem[slots.Length];
            for (int i = 0; i < slots.Length; i++)
            {
                if (reuse && i < _last.Length && slots[i].Matches(_last[i]))
                {
                    if (items != null) items[i] = _lastItems[i];
                    continue;
                }
                items ??= (DockListItem[])_lastItems.Clone();
                items[i] = Create(slots[i], labels);
            }
            if (items is null) return;
            lock (_gate)
            {
                if (_disposed || version != _version) return;
                Band.Items = items;
                _last = slots;
                _lastItems = items;
                _published = version;
            }
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
        finally
        {
            lock (_gate)
            {
                Volatile.Write(ref _busy, 0);
                if (!_disposed && (version != _version || _pending != 0)) _timer.Change(0, PollInterval);
                _pending = 0;
            }
        }
    }

    private int _published = -1;

    // Use the saved identity even while open, so closing an app only changes the indicator.
    internal static BitmapSource ArtworkFor(Slot slot, bool? defaultSize = null)
    {
        var large = defaultSize ?? DockPresentation.Current.DefaultSize;
        var entry = slot.Pin ?? slot.Window!.Shortcut;
        if (entry.Kind == "editor" && entry.IconPath == "graphite:app")
            entry = entry with { IconPath = "Assets/Graphite/Graphite.ico" };
        var colour = GraphiteIcons.Coloured;
        var live = slot.Window != null;
        var identity = entry.Kind + ":" + entry.Target;
        var variant = large && live ? (slot.Others.Length > 0 ? "group:" : "default:") : "";
        var key = (variant + identity, entry.IconPath, colour, live);
        return Desktop.Dispatcher.Invoke(() =>
        {
            if (Icons.TryGetValue(key, out var cached)) return cached;
            BitmapSource? image = null;
            bool automatic = entry.IconPath.StartsWith("graphite:", StringComparison.Ordinal);
            bool native = entry.IconPath == "graphite:app" || colour &&
                (automatic || entry.IconPath.StartsWith("Assets/Graphite/", StringComparison.OrdinalIgnoreCase));
            try
            {
                if (native && entry.Kind != "editor")
                {
                    if (entry.Kind == "appId") image = ShellAppIdentity.RegisteredIcon(entry.Target);
                    var path = entry.Kind is "path" or "browser" ? Key(entry) : slot.Window?.Path;
                    if (image == null && path != null) image = ShellAppIdentity.ExecutableIcon(path);
                    if (image != null && !colour) image = ManagedTraySession.Grayscale(image);
                }
                if (image == null && !automatic)
                {
                    using var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory,
                        Environment.ExpandEnvironmentVariables(entry.IconPath)));
                    image = BitmapDecoder.Create(file, BitmapCreateOptions.IgnoreImageCache,
                        BitmapCacheOption.OnLoad).Frames.OrderByDescending(x => x.PixelWidth).First();
                    image.Freeze();
                }
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
            image ??= GraphiteIcons.Image(automatic ? entry.IconPath[GraphiteIcons.Prefix.Length..] : "app");
            // Give the host the same 96px PNG-backed ICO format in both states.
            if (image.PixelWidth != 96 || image.PixelHeight != 96 || image is BitmapFrame)
            {
                var visual = new DrawingVisual();
                using (var dc = visual.RenderOpen())
                    dc.DrawImage(image, new System.Windows.Rect(0, 0, 96, 96));
                var normalized = new RenderTargetBitmap(96, 96, 96, 96, PixelFormats.Pbgra32);
                normalized.Render(visual);
                normalized.Freeze();
                image = normalized;
            }
            if (Icons.Count >= 192) Icons.Clear();
            if (live)
            {
                // Retain the unmodified artwork if the shell cannot resolve the ID after exit.
                Icons[(identity, entry.IconPath, colour, false)] = image;
                image = Highlight(image, large, slot.Others.Length > 0);
            }
            return Icons[key] = image;
        });
    }

    internal static BitmapSource Highlight(BitmapSource source, bool large = false, bool grouped = false)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawImage(source, large ? new System.Windows.Rect(7, 1, 82, 82) : new System.Windows.Rect(6, 0, 84, 84));
            if (large && grouped)
            {
                dc.DrawRoundedRectangle(Brushes.White, null, new System.Windows.Rect(29, 88, 22, 6), 3, 3);
                dc.DrawRoundedRectangle(Brushes.White, null, new System.Windows.Rect(56, 88, 11, 6), 3, 3);
            }
            else if (large) dc.DrawRoundedRectangle(Brushes.White, null, new System.Windows.Rect(33, 88, 30, 6), 3, 3);
            else dc.DrawRoundedRectangle(Brushes.White, null, new System.Windows.Rect(30, 88, 36, 8), 4, 4);
        }
        var result = new RenderTargetBitmap(96, 96, 96, 96, PixelFormats.Pbgra32);
        result.Render(visual);
        result.Freeze();
        return result;
    }

    internal DockListItem Create(Slot slot, bool labels)
    {
        var w = slot.Window;
        var pin = slot.Pin;
        var entry = pin ?? w!.Shortcut;
        var icon = DockIconFile.Create(ArtworkFor(slot));
        var id = pin != null ? "app." + pin.Id : $"running.{w!.Pid}.{w.Handle:X}";
        var multiple = slot.Others.Length > 0;
        var count = slot.Others.Length + 1;
        var primary = multiple ? WindowName(w!, 1) : "Bring to front";
        var item = new DockListItem(w == null ? new LaunchApplicationCommand(entry, _store) { Icon = icon } :
            new BandCommand(id, primary, "app", () => WindowFocus.Act(w, false)) { Icon = icon })
            { Title = labels ? slot.Name : "", Subtitle = multiple ? $"{slot.Name} · {count} windows" : w?.Caption ?? slot.Name };

        // The host supplies the primary row, including its Enter shortcut.
        var menu = new List<Microsoft.CommandPalette.Extensions.IContextItem>();
        void Add(string suffix, string name, Action invoke)
        {
            var glyph = suffix switch
            {
                "open" or "new" or "terminal" => "new-window", "private" => "private-window",
                "location" => "folder-open", "liked" => "heart", "search" => "search",
                "pin" or "unpin" or "minimize" or "close" => suffix,
                "close-all" => "close", "minimize-all" => "minimize", _ => "window"
            };
            menu.Add(new CommandContextItem(new BandCommand(id + "." + suffix, name, glyph, invoke)));
        }

        for (var index = 0; index < slot.Others.Length; index++)
        {
            var target = slot.Others[index];
            Add($"window.{target.Pid}.{target.Handle:X}", WindowName(target, index + 2),
                () => WindowFocus.Act(target, false));
        }
        if (multiple) menu.Add(new Separator("Window controls"));
        if (w != null)
        {
            if (!slot.IsMinimized) Add("minimize", multiple ? "Minimize window 1" : "Minimize", () => WindowFocus.Minimize(w));
            if (multiple) Add("minimize-all", "Minimize all windows", () => ApplyGroup(slot, false));
        }
        var tasks = new List<(string Id, string Name, Action Run)>();
        AppTasks.Append(entry, w, (key, label, run) => tasks.Add((key, label, run)));
        if (tasks.Count > 0)
        {
            menu.Add(new Separator("App shortcuts"));
            foreach (var task in tasks) Add(task.Id, task.Name, task.Run);
        }
        menu.Add(new Separator("Dock"));
        Add(pin == null ? "pin" : "unpin", pin == null ? "Pin to Dock" : "Unpin from Dock",
            () => SetPinned(entry, pin == null));
        if (w != null)
        {
            menu.Add(new Separator("Close"));
            Add("close", multiple ? "Close window 1" : "Close window", () => WindowFocus.Act(w, true));
            if (multiple) Add("close-all", $"Close all {count} windows", () => ApplyGroup(slot, true));
        }
        item.MoreCommands = [.. menu];
        return item;
    }

    private static string WindowName(RunningWindow window, int index) =>
        $"{index} · {window.Caption.ReplaceLineEndings(" ").Trim()}";

    private static void ApplyGroup(Slot slot, bool close)
    {
        if (close && !Desktop.Dispatcher.Invoke(() => System.Windows.MessageBox.Show(
            $"Close all {slot.Others.Length + 1} windows of {slot.Name}?", "Graphite Launcher",
            System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Question,
            System.Windows.MessageBoxResult.No) == System.Windows.MessageBoxResult.Yes)) return;
        int failed = 0;
        foreach (var target in slot.Others.Prepend(slot.Window!))
        {
            try
            {
                if (close) WindowFocus.Act(target, true);
                else if (!WindowFocus.Minimized(target)) WindowFocus.Minimize(target);
            }
            catch (InvalidOperationException) { failed++; }
        }
        if (failed > 0) throw new InvalidOperationException($"{failed} window(s) no longer available.");
    }

    internal void SetPinned(LauncherEntry entry, bool add)
    {
        lock (_gate)
        {
            var before = File.ReadAllText(_store.FilePath);
            var config = JsonSerializer.Deserialize(before, LauncherJsonContext.Default.LauncherConfiguration)!;
            if (!config.EditorShortcutConfigured)
                config = config with { Launchers = _store.MainWithEditor(config.Launchers), EditorShortcutConfigured = true };
            if (add) entry = LauncherPresets.Unique(entry, config.Launchers);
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
        _ = Desktop.Dispatcher.InvokeAsync(() => WindowChanges.Unsubscribe(RequestRefresh));
        lock (_gate) { _disposed = true; _timer.Dispose(); Band.Items = []; }
    }
}

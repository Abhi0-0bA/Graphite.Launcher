// Publisher: Abhiraj Singh
using System;
using System.Collections.Generic;
using GraphiteLauncher.Artwork;
using GraphiteLauncher.Models;
using GraphiteLauncher.Services;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace GraphiteLauncher.Bands;

// Keep live command instances across saves. A custom icon masks, but never
// replaces, the latest live value so switching back to Automatic is immediate.
internal sealed class BandLayout(WrappedDockItem band, string prefix)
{
    private readonly object _gate = new();
    private readonly Dictionary<ListItem, IconInfo> _liveIcons = [];
    private readonly Dictionary<ListItem, string> _values = [];
    private readonly Dictionary<ListItem, LauncherEntry> _settings = [];
    private List<(LauncherEntry Entry, ListItem Item)> _ordered = [];
    private (ListItem Item, string Value)[] _devices = [];
    private bool? _coloured;
    private bool _large;
    private bool _compactBatteries;
    private string _batteryGlyph = "battery";
    private string _wifiGlyph = "wifi";
    private string? _renderedBattery;

    internal static ListItem App(LauncherEntry entry, ConfigurationStore store, string prefix)
    {
        var command = new LaunchApplicationCommand(entry, store, prefix);
        var title = ControlPresets.ShowsLabel(entry) ? entry.Name : string.Empty;
        var hint = entry.Kind == "palette" ? DockInteraction.PaletteHint :
            title.Length == 0 ? entry.Name : string.Empty;
        return new DockListItem(command) { Title = title, Subtitle = hint, Icon = command.Icon };
    }

    internal void Apply(IEnumerable<LauncherEntry> entries, ConfigurationStore store, Func<string, ListItem> find)
    {
        lock (_gate)
        {
            if (_coloured != GraphiteIcons.Coloured || _large != DockPresentation.Current.DefaultSize)
            {
                _large = DockPresentation.Current.DefaultSize;
                if (_coloured != GraphiteIcons.Coloured) _liveIcons.Clear();
                else
                {
                    // Keep live source artwork while resizing the transport glyphs.
                    foreach (var pair in _settings)
                        if (pair.Value.Target != "media.track") _liveIcons.Remove(pair.Key);
                }
                _coloured = GraphiteIcons.Coloured;
            }
            _ordered = [];
            _compactBatteries = !_large && store.Appearance.CompactBatteries;
            _settings.Clear();
            foreach (var entry in entries)
            {
                if (entry.Kind != "control")
                {
                    _ordered.Add((entry, App(entry, store, prefix + ".app")));
                    continue;
                }

                var item = find(entry.Target);
                var command = (BandCommand)item.Command!;
                if (!_liveIcons.ContainsKey(item))
                    _liveIcons[item] = GraphiteIcons.Control(entry.Target == "system.wifi" ? _wifiGlyph : command.Glyph);
                _values.TryAdd(item, item.Title);
                command.Name = entry.Name;
                _settings[item] = entry;
                item.Icon = entry.IconPath.Length == 0 ? _liveIcons[item] : GraphiteIcons.For(entry.IconPath);
                if (entry.Target == "system.clock")
                {
                    if (entry.IconPath.Length == 0)
                    {
                        var size = DockPresentation.Current;
                        item.Icon = !size.Labels ? GraphiteIcons.Clock(DateTime.Now) :
                            size.DefaultSize ? GraphiteIcons.For("graphite:clock") : new IconInfo(string.Empty);
                    }
                    command.Icon = (IconInfo)item.Icon!;
                }
                if (entry.Target == "system.battery")
                {
                    _renderedBattery = null;
                    RefreshBattery(item, entry);
                }
                if (entry.Target != "system.clock") command.Icon = (IconInfo)item.Icon!;
                var live = ControlPresets.HasValue(entry.Target);
                item.Title = !ControlPresets.ShowsLabel(entry) ? string.Empty :
                    live ? _values[item] : entry.Name;
                if (!live && entry.Target is not ("media.mute" or "system.wifi")) item.Subtitle = entry.Name;
                _ordered.Add((entry, item));
            }
            Publish();
        }
    }

    private IconInfo BatteryArtwork(BandCommand command) => _compactBatteries ? GraphiteIcons.CompactBattery(command.Glyph) : (IconInfo)command.Icon!;

    internal void Wifi(ListItem item, bool connected)
    {
        string glyph = connected ? "wifi" : "wifi-off";
        lock (_gate)
        {
            if (_wifiGlyph == glyph && _liveIcons.ContainsKey(item)) return;
            Icon(item, GraphiteIcons.Control(glyph));
            _wifiGlyph = glyph;
        }
    }

    internal void Battery(ListItem item, int? percent, bool plugged = false)
    {
        lock (_gate)
        {
            _batteryGlyph = GraphiteIcons.BatteryGlyph(percent, plugged);
            RefreshBattery(item, _settings.GetValueOrDefault(item));
        }
    }

    private void RefreshBattery(ListItem item, LauncherEntry? entry)
    {
        if (entry is { IconPath.Length: > 0 } || _renderedBattery == _batteryGlyph) return;
        var normal = GraphiteIcons.For("graphite:" + _batteryGlyph);
        _liveIcons[item] = normal;
        item.Icon = _compactBatteries && entry != null && ControlPresets.ShowsLabel(entry)
            ? GraphiteIcons.CompactBattery(_batteryGlyph) : normal;
        ((BandCommand)item.Command!).Icon = (IconInfo)item.Icon;
        _renderedBattery = _batteryGlyph;
    }

    internal void Icon(ListItem item, IconInfo icon)
    {
        lock (_gate)
        {
            _liveIcons[item] = icon;
            if (!_settings.TryGetValue(item, out var entry) || entry.IconPath.Length == 0)
            {
                item.Icon = icon;
                ((BandCommand)item.Command!).Icon = icon;
            }
        }
    }

    internal void Value(ListItem item, string value)
    {
        lock (_gate)
        {
            _values[item] = value;
            var title = _settings.TryGetValue(item, out var entry) && !ControlPresets.ShowsLabel(entry)
                ? string.Empty : value;
            if (item.Title != title) item.Title = title;
        }
    }

    internal void Devices(ListItem[] items)
    {
        lock (_gate)
        {
            _devices = Array.ConvertAll(items, item => (item, item.Title));
            Publish();
        }
    }

    private void Publish()
    {
        var result = new List<ListItem>();
        foreach (var (entry, item) in _ordered)
        {
            if (entry.Kind != "control" || entry.Target != "system.devices")
            {
                result.Add(item);
                continue;
            }
            foreach (var (device, value) in _devices)
            {
                var command = (BandCommand)device.Command!;
                device.Icon = entry.IconPath.Length == 0 ? (ControlPresets.ShowsLabel(entry)
                    ? BatteryArtwork(command) : command.Icon) : item.Icon;
                device.Title = ControlPresets.ShowsLabel(entry) ? value : string.Empty;
                device.Subtitle = entry.Name + " · " + command.Name;
                result.Add(device);
            }
        }
        band.Items = [.. result];
    }
}

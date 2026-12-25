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

    internal static ListItem App(LauncherEntry entry, ConfigurationStore store, string prefix)
    {
        var command = new LaunchApplicationCommand(entry, store, prefix);
        var title = entry.Kind == "palette" ? DockInteraction.PaletteTitle :
            entry.ShowLabel == false ? " " : entry.Name;
        return new ListItem(command) { Title = title, Subtitle = title == entry.Name ? "" : entry.Name, Icon = command.Icon };
    }

    internal void Apply(IEnumerable<LauncherEntry> entries, ConfigurationStore store, Func<string, ListItem> find)
    {
        lock (_gate)
        {
            _ordered = [];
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
                _liveIcons.TryAdd(item, (IconInfo)command.Icon!);
                _values.TryAdd(item, item.Title);
                command.Name = entry.Name;
                _settings[item] = entry;
                item.Icon = entry.IconPath.Length == 0 ? _liveIcons[item] : GraphiteIcons.For(entry.IconPath);
                if (entry.Target != "media.mute")
                    item.Title = ControlPresets.HasValue(entry.Target)
                        ? entry.ShowLabel == false ? " " : _values[item]
                        : entry.ShowLabel == true ? entry.Name : " ";
                if (!ControlPresets.HasValue(entry.Target)) item.Subtitle = entry.Name;
                _ordered.Add((entry, item));
            }
            Publish();
        }
    }

    internal void Icon(ListItem item, IconInfo icon)
    {
        lock (_gate)
        {
            _liveIcons[item] = icon;
            if (!_settings.TryGetValue(item, out var entry) || entry.IconPath.Length == 0) item.Icon = icon;
        }
    }

    internal void Value(ListItem item, string value)
    {
        lock (_gate)
        {
            _values[item] = value;
            if (!_settings.TryGetValue(item, out var entry) || entry.ShowLabel != false) item.Title = value;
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
                device.Icon = entry.IconPath.Length == 0 ? command.Icon : item.Icon;
                device.Title = entry.ShowLabel == false ? " " : value;
                device.Subtitle = entry.Name + " · " + command.Name;
                result.Add(device);
            }
        }
        band.Items = [.. result];
    }
}

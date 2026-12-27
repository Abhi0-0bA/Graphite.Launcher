// Publisher: Abhiraj Singh
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using GraphiteLauncher.Models;

namespace GraphiteLauncher.Services;

internal sealed class ConfigurationStore
{
    internal Dictionary<string, SenderRule> Senders { get; private set; } = new(StringComparer.OrdinalIgnoreCase);
    internal bool EditorShortcutConfigured { get; private set; }
    internal List<LauncherEntry> MainWithEditor(IReadOnlyList<LauncherEntry> apps)
    {
        var result = apps.ToList();
        if (!EditorShortcutConfigured && !result.Any(x => x.Kind == "editor"))
            result.Add(LauncherPresets.Unique(LauncherPresets.Create("Graphite Launcher", []), result));
        return result;
    }
    internal bool RunningApps { get; private set; }
    internal bool HardwareAcceleration { get; private set; } = true;
    internal WidgetSettings Widgets { get; private set; } = new();
    internal List<LauncherEntry> Media { get; private set; } = [.. ControlPresets.Media];
    internal List<LauncherEntry> SystemInfo { get; private set; } = [.. ControlPresets.SystemInfo];
    internal bool CloseToTray { get; private set; } = true;
    internal HotkeySettings Hotkeys { get; private set; } = new();
    internal bool LiveTrayEnabled { get; private set; }
    internal bool HideTaskbar { get; private set; }
    internal AppearanceSettings Appearance { get; private set; } = new();
    public string FilePath { get; }
    public string? Error { get; private set; }

    internal ConfigurationStore(string filePath) => FilePath = filePath;

    public IReadOnlyList<LauncherEntry> Load(bool explicitRetry = false, bool deferDiscovery = false)
    {
        Error = null;
        try
        {
            if (!File.Exists(FilePath))
            {
                var apps = deferDiscovery ? Array.Empty<RegisteredApp>() : AppDiscovery.Discover();
                var defaults = new LauncherConfiguration(3, LauncherPresets.Defaults(apps),
                    [.. ControlPresets.Media], [.. ControlPresets.SystemInfo], EditorShortcutConfigured: true);
                EditorShortcutConfigured = true;
                Save(defaults);
                Media = [.. ControlPresets.Media];
                SystemInfo = [.. ControlPresets.SystemInfo];
                LiveTrayEnabled = HideTaskbar = false;
                CloseToTray = true;
                Hotkeys = new();
                Appearance = new();
                return defaults.Launchers;
            }

            var original = File.ReadAllText(FilePath);
            var config = JsonSerializer.Deserialize(original,
                LauncherJsonContext.Default.LauncherConfiguration)
                ?? throw new InvalidDataException("Configuration is empty.");
            if (config.Version is not (1 or 2 or 3) || config.Launchers is null)
                throw new InvalidDataException("Expected version 1, 2 or 3 and a launchers array.");
            Validate(config);
            var changed = config.Version == 1;
            if (changed) config = LauncherPresets.Upgrade(config);
            // Repair existing blank targets at startup. Retry on demand with a longer timeout.

            var lists = new[] { config.Launchers, config.Media ?? [], config.SystemInfo ?? [] };
            foreach (var list in lists) changed |= LauncherPresets.UpgradeCommandBrowser(list);
            if (!deferDiscovery && lists.SelectMany(x => x).Any(x =>
                x.Kind == "appId" && string.IsNullOrWhiteSpace(x.Target)))
            {
                var apps = AppDiscovery.Discover(timeoutMs: explicitRetry ? 20000 : 8000);
                foreach (var list in lists) changed |= TargetResolver.ResolveMissing(list, apps);
            }
            if (changed) Save(config, original);
            Media = config.Media ?? [.. ControlPresets.Media];
            SystemInfo = config.SystemInfo ?? [.. ControlPresets.SystemInfo];
            RunningApps = config.RunningApps;
            HardwareAcceleration = config.HardwareAcceleration;
            Widgets = config.Widgets ?? new();
            LiveTrayEnabled = config.LiveTrayEnabled;
            HideTaskbar = config.HideTaskbar;
            CloseToTray = config.CloseToTray;
            Hotkeys = config.Hotkeys ?? new();
            Appearance = config.Appearance ?? new();
            Senders = new(config.Senders ?? [], StringComparer.OrdinalIgnoreCase);
            EditorShortcutConfigured = config.EditorShortcutConfigured;
            return config.Launchers;
        }
        catch (Exception ex)
        {
            Error = ex.Message;
            return [];
        }
    }

    internal static void Validate(LauncherConfiguration config)
    {
        if (config.Version is not (1 or 2 or 3) || config.Launchers is null) throw new InvalidDataException("Invalid profile version or launchers.");
        if (config.Senders?.Any(x => string.IsNullOrWhiteSpace(x.Key) || x.Value is null || string.IsNullOrWhiteSpace(x.Value.Name) || x.Value.MutedUntil < 0 ||
                (x.Value.MutedUntil > DateTimeOffset.MaxValue.UtcTicks && x.Value.MutedUntil != long.MaxValue)) == true)
            throw new InvalidDataException("Invalid notification sender.");
        if (config.Hotkeys is { } keys && (keys.WinKey is not ("Palette" or "Start") ||
            keys.WinE is not ("Files" or "Explorer" or "Custom") || keys.CustomPath is null ||
            (keys.WinE == "Custom" && (!Path.IsPathFullyQualified(keys.CustomPath) ||
                !keys.CustomPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
                keys.CustomPath.IndexOfAny(['"', '\r', '\n']) >= 0))))
            throw new InvalidDataException("Choose a valid local executable for Win + E.");
        ValidateList(config.Launchers, []);
        ValidateList(config.Media ?? [], ControlPresets.Media);
        ValidateList(config.SystemInfo ?? [], ControlPresets.SystemOptions);
        if (config.Widgets is { } w && (w.MediaSize is < 75 or > 150 || w.GameSize is < 75 or > 150 ||
            w.ClusterSize is < 75 or > 150 || w.Shortcuts?.Any(string.IsNullOrWhiteSpace) == true))
            throw new InvalidDataException("Invalid widget settings.");
        if (config.Appearance is { } a && (a.MenuOpacity is < 65 or > 100 || a.BannerOpacity is < 65 or > 100 ||
            a.CornerRadius is < 0 or > 24 || a.BannerSeconds is < 2 or > 10 || a.Surface is not ("Graphite" or "Charcoal" or "Slate" or "Custom") ||
            a.CustomColor is not { Length: 7 } || a.CustomColor[0] != '#' || !a.CustomColor.Skip(1).All(char.IsAsciiHexDigit)))
            throw new InvalidDataException("Invalid appearance settings.");
    }

    private static void ValidateList(List<LauncherEntry> entries, LauncherEntry[] controls)
    {
        var targets = new HashSet<string>();
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in entries)
        {
            if (item is null || string.IsNullOrWhiteSpace(item.Id) ||
                !item.Id.All(c => char.IsAsciiLetterOrDigit(c) || c == '-' || c == '_') ||
                !ids.Add(item.Id) || string.IsNullOrWhiteSpace(item.Name) ||
                item.Target is null || item.IconPath is null ||
                (item.Kind == "control"
                    ? !controls.Any(c => c.Target == item.Target) || !targets.Add(item.Target)
                    : item.Kind is not ("appId" or "path" or "palette" or "browser" or "editor")))
                throw new InvalidDataException("Each launcher needs a unique ID, name, kind, target and iconPath.");
        }
    }

    internal void Save(LauncherConfiguration config, string? expected = null)
    {
        Validate(config);
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var temp = FilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(config, LauncherJsonContext.Default.LauncherConfiguration));
            if (expected is not null && File.ReadAllText(FilePath) != expected)
                throw new IOException("Configuration changed elsewhere. Reopen the editor to load those changes.");
            File.Move(temp, FilePath, overwrite: expected is not null);
            CloseToTray = config.CloseToTray;
            Hotkeys = config.Hotkeys ?? new();
        }
        finally { File.Delete(temp); }
    }
}

// Publisher: Abhiraj Singh
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace GraphiteLauncher.Models;

internal sealed record LauncherEntry(
    string Id, string Name, string Kind, string Target, string IconPath, bool? ShowLabel = null);

internal sealed record LauncherConfiguration(int Version, List<LauncherEntry> Launchers,
    List<LauncherEntry>? Media = null, List<LauncherEntry>? SystemInfo = null,
    bool LiveTrayEnabled = false, bool HideTaskbar = false, AppearanceSettings? Appearance = null, Dictionary<string, SenderRule>? Senders = null, bool EditorShortcutConfigured = false,
    bool CloseToTray = true, HotkeySettings? Hotkeys = null, bool RunningApps = false,
    bool HardwareAcceleration = true, WidgetSettings? Widgets = null);

internal sealed record WidgetSettings(bool Media = false, bool Visualizer = false, bool Game = false,
    bool Cluster = false, int MediaSize = 100, int GameSize = 100, int ClusterSize = 100,
    string[]? Shortcuts = null);

internal sealed record HotkeySettings(bool Enabled = false, string WinKey = "Palette",
    string WinE = "Files", string CustomPath = "");

internal sealed record SenderRule(string Name, bool Enabled = true, bool Banner = true, bool Center = true, long MutedUntil = 0)
{
    internal bool CanBanner(long created) => Enabled && Banner && created > MutedUntil;
    internal bool InCenter => Enabled && Center;
    internal static long Deadline(int minutes, System.DateTimeOffset now) => minutes switch
    {
        -1 => long.MaxValue, 0 => now.UtcTicks, 15 or 30 or 60 => now.AddMinutes(minutes).UtcTicks,
        _ => throw new System.ArgumentOutOfRangeException(nameof(minutes))
    };
}

internal sealed record AppearanceSettings(int MenuOpacity = 92, int BannerOpacity = 88, int CornerRadius = 20,
    int HoverDelay = 120, string Surface = "Graphite", bool CompactBatteries = true, int BannerSeconds = 4, string CustomColor = "#1D1D1F");

// Control targets are stable command suffixes. Empty artwork follows the current state.
internal static class ControlPresets
{
    private static LauncherEntry Control(string id, string name) =>
        new(id.Replace('.', '-'), name, "control", id, "");

    internal static readonly LauncherEntry[] Media = [
        Control("media.previous", "Previous track"), Control("media.toggle", "Play or pause"),
        Control("media.next", "Next track"), Control("media.mute", "Volume"),
        Control("media.track", "Now playing")];

    internal static readonly LauncherEntry[] SystemInfo = [
        Control("system.tray", "System tray"), Control("system.wifi", "Wi-Fi networks"), Control("system.bluetooth", "Bluetooth"),
        Control("system.battery", "Battery usage"),
        Control("system.clock", "Date and time"), Control("system.notifications", "Notification center")];

    internal static readonly LauncherEntry[] SystemOptions = [.. SystemInfo, Control("system.devices", "Device batteries")];

    internal static string Preview(LauncherEntry entry) =>
        entry.Kind != "control" || entry.IconPath.Length > 0 ? entry.IconPath : "graphite:" + (entry.Target switch
        {
            "media.toggle" => "play", "media.mute" => "volume", "media.track" => "music",
            "system.devices" => "headphones", "system.notifications" => "bell",
            _ => entry.Target.Split('.')[1],
        });

    internal static bool ShowsLabel(LauncherEntry entry) =>
        entry.Kind == "control" && entry.Target == "system.clock" && entry.IconPath.Length == 0 ? true :
        entry.ShowLabel ?? (entry.Kind == "control" ? HasValue(entry.Target) : entry.Kind != "palette");

    internal static bool HasValue(string target) => target is "media.track" or "system.devices" or "system.battery" or "system.clock";
}

[JsonSourceGenerationOptions(WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(LauncherConfiguration))]
[JsonSerializable(typeof(List<RegisteredApp>))]
internal sealed partial class LauncherJsonContext : JsonSerializerContext { }

internal sealed record RegisteredApp(string Name, string AppID);


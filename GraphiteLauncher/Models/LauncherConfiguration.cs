using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace GraphiteLauncher.Models;

internal sealed record LauncherEntry(
    string Id, string Name, string Kind, string Target, string IconPath, bool? ShowLabel = null);

internal sealed record LauncherConfiguration(int Version, List<LauncherEntry> Launchers,
    List<LauncherEntry>? Media = null, List<LauncherEntry>? SystemInfo = null);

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
        Control("system.wifi", "Wi-Fi networks"), Control("system.bluetooth", "Bluetooth"),
        Control("system.devices", "Device batteries"), Control("system.battery", "Battery usage"),
        Control("system.clock", "Date and time"), Control("system.notifications", "Notification center")];

    internal static readonly LauncherEntry[] SystemOptions = [.. SystemInfo, Control("system.tray", "System tray")];

    internal static string Preview(LauncherEntry entry) =>
        entry.Kind != "control" || entry.IconPath.Length > 0 ? entry.IconPath : "graphite:" + (entry.Target switch
        {
            "media.toggle" => "play", "media.mute" => "volume", "media.track" => "music",
            "system.devices" => "headphones", "system.notifications" => "bell",
            _ => entry.Target.Split('.')[1],
        });

    internal static bool ShowsLabel(LauncherEntry entry) =>
        entry.ShowLabel ?? (entry.Kind == "control" ? HasValue(entry.Target) : entry.Kind != "palette");

    internal static bool HasValue(string target) => target is "media.track" or "system.devices" or "system.battery";
}

[JsonSourceGenerationOptions(WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(LauncherConfiguration))]
[JsonSerializable(typeof(List<RegisteredApp>))]
internal sealed partial class LauncherJsonContext : JsonSerializerContext { }

internal sealed record RegisteredApp(string Name, string AppID);


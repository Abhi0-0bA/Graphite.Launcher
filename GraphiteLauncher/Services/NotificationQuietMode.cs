// Publisher: Abhiraj Singh
using System;
using System.Globalization;
using System.IO;

namespace GraphiteLauncher.Services;

// One local state shared by the standalone editor and the provider process.
// The transition time prevents replay of notifications received during DND.
internal readonly record struct QuietState(bool Enabled, long ChangedAtUtcTicks)
{
    internal bool AllowsBanner(long creationUtcTicks) => !Enabled && creationUtcTicks > ChangedAtUtcTicks;
}

internal static class NotificationQuietMode
{
    private static string StatePath(string? configPath) => Path.Combine(
        Path.GetDirectoryName(configPath ?? GraphiteLauncherCommandsProvider.GetConfigurationPath())!, "notification-dnd.state");

    // UI-only cache: banner delivery always uses Read to enforce the cutoff.
    private static readonly object DisplayGate = new();
    private static string? _displayPath;
    private static DateTime _displayStamp;
    private static long _displayLength;
    private static QuietState _displayState;

    internal static QuietState ReadForDisplay(string? configPath = null)
    {
        var path = StatePath(configPath);
        lock (DisplayGate)
        {
            var info = new FileInfo(path);
            if (!info.Exists) { _displayPath = null; return default; }
            var stamp = info.LastWriteTimeUtc;
            var length = info.Length;
            if (_displayPath == path && _displayStamp == stamp && _displayLength == length)
                return _displayState;
            var state = Read(configPath);
            _displayPath = path;
            _displayStamp = stamp;
            _displayLength = length;
            _displayState = state;
            return state;
        }
    }

    internal static QuietState Read(string? configPath = null)
    {
        string value;
        try
        {
            using var file = File.Open(StatePath(configPath), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(file);
            value = reader.ReadToEnd();
        }
        catch (FileNotFoundException) { return default; }
        catch (DirectoryNotFoundException) { return default; }
        var parts = value.Split('|');
        if (parts.Length != 2 || parts[0] is not ("0" or "1") || !long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out long changed))
            throw new InvalidDataException("Invalid Graphite Do Not Disturb state.");
        return new(parts[0] == "1", changed);
    }

    internal static void Set(bool enabled, string? configPath = null)
    {
        if (Read(configPath).Enabled == enabled) return;
        var path = StatePath(configPath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, (enabled ? "1|" : "0|") + DateTimeOffset.UtcNow.UtcTicks.ToString(CultureInfo.InvariantCulture));
            File.Move(temporary, path, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using GraphiteLauncher.Models;

namespace GraphiteLauncher.Services;

internal sealed class ConfigurationStore
{
    private static readonly string[] DefaultNames = ["Command Palette", "Windows Terminal", "Spotify", "ChatGPT", "Files"];
    internal List<LauncherEntry> Media { get; private set; } = [.. ControlPresets.Media];
    internal List<LauncherEntry> SystemInfo { get; private set; } = [.. ControlPresets.SystemInfo];
    public string FilePath { get; }
    public string? Error { get; private set; }

    internal ConfigurationStore(string filePath) => FilePath = filePath;

    public IReadOnlyList<LauncherEntry> Load(bool explicitRetry = false)
    {
        Error = null;
        try
        {
            if (!File.Exists(FilePath))
            {
                var apps = AppDiscovery.Discover();
                var defaults = new LauncherConfiguration(3, DefaultNames
                    .Select(name => LauncherPresets.Create(name, apps)).ToList(), [.. ControlPresets.Media], [.. ControlPresets.SystemInfo]);
                Save(defaults);
                Media = [.. ControlPresets.Media];
                SystemInfo = [.. ControlPresets.SystemInfo];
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
            if (lists.SelectMany(x => x).Any(x =>
                x.Kind == "appId" && string.IsNullOrWhiteSpace(x.Target)))
            {
                var apps = AppDiscovery.Discover(timeoutMs: explicitRetry ? 20000 : 8000);
                foreach (var list in lists) changed |= TargetResolver.ResolveMissing(list, apps);
            }
            if (changed) Save(config, original);
            Media = config.Media ?? [.. ControlPresets.Media];
            SystemInfo = config.SystemInfo ?? [.. ControlPresets.SystemInfo];
            return config.Launchers;
        }
        catch (Exception ex)
        {
            Error = ex.Message;
            return [];
        }
    }

    private static void Validate(LauncherConfiguration config)
    {
        ValidateList(config.Launchers, []);
        ValidateList(config.Media ?? [], ControlPresets.Media);
        ValidateList(config.SystemInfo ?? [], ControlPresets.SystemOptions);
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
                    : item.Kind is not ("appId" or "path" or "palette" or "browser")))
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
        }
        finally { File.Delete(temp); }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using GraphiteLauncher.Models;

namespace GraphiteLauncher.Services;

internal sealed class ConfigurationStore
{
    public string FilePath { get; }
    public string? Error { get; private set; }

    public ConfigurationStore()
    {
        string root;
        try { root = Windows.Storage.ApplicationData.Current.LocalFolder.Path; }
        catch (Exception) { root = Path.Combine(Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData), "GraphiteLauncher"); }
        FilePath = Path.Combine(root, "launchers.json");
    }

    public IReadOnlyList<LauncherEntry> Load(bool resolveMissingTargets = false)
    {
        Error = null;
        try
        {
            if (!File.Exists(FilePath))
            {
                var apps = AppDiscovery.Discover();
                var defaults = new LauncherConfiguration(1,
                [
                    Default("terminal", "Windows Terminal", "Terminal.ico", apps, "Terminal", "Windows Terminal"),
                    Default("spotify", "Spotify", "Music.ico", apps, "Spotify"),
                    Default("chatgpt", "ChatGPT", "Chat.ico", apps, "ChatGPT"),
                    Default("files", "Files", "Files.ico", apps, "Files"),
                ]);
                Save(defaults);
                return defaults.Launchers;
            }

            var config = JsonSerializer.Deserialize(File.ReadAllText(FilePath),
                LauncherJsonContext.Default.LauncherConfiguration)
                ?? throw new InvalidDataException("Configuration is empty.");
            if (config.Version != 1 || config.Launchers is null)
                throw new InvalidDataException("Expected configuration version 1 and a launchers array.");
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in config.Launchers)
            {
                if (item is null || string.IsNullOrWhiteSpace(item.Id) ||
                    !item.Id.All(c => char.IsAsciiLetterOrDigit(c) || c == '-' || c == '_') ||
                    !ids.Add(item.Id) || string.IsNullOrWhiteSpace(item.Name) ||
                    item.Kind is not ("appId" or "path") || item.Target is null || item.IconPath is null)
                    throw new InvalidDataException("Each launcher needs a unique ID, name, kind, target and iconPath.");
            }
            // Initial discovery can time out while Windows is starting. Retry
            // on an explicit reload without blocking every extension startup.
            if (resolveMissingTargets && config.Launchers.Any(x =>
                x.Kind == "appId" && string.IsNullOrWhiteSpace(x.Target)))
            {
                var apps = AppDiscovery.Discover(timeoutMs: 20000);
                if (TargetResolver.ResolveMissing(config.Launchers, apps))
                    Save(config);
            }

            return config.Launchers;
        }
        catch (Exception ex)
        {
            Error = ex.Message;
            return [];
        }
    }

    private void Save(LauncherConfiguration config)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var temp = FilePath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(config, LauncherJsonContext.Default.LauncherConfiguration));
        File.Move(temp, FilePath, true);
    }

    private static LauncherEntry Default(string id, string name, string icon,
        IReadOnlyList<RegisteredApp> apps, params string[] names) =>
        new(id, name, "appId", AppDiscovery.FindUnique(apps, names), "Assets/Graphite/" + icon);
}

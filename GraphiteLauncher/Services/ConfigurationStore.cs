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



    internal ConfigurationStore(string filePath) => FilePath = filePath;

    public IReadOnlyList<LauncherEntry> Load(bool explicitRetry = false)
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

            var original = File.ReadAllText(FilePath);
            var config = JsonSerializer.Deserialize(original,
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
            // Repair existing blank targets at startup. Retry on demand with a longer timeout.

            if (config.Launchers.Any(x =>
                x.Kind == "appId" && string.IsNullOrWhiteSpace(x.Target)))
            {
                var apps = AppDiscovery.Discover(timeoutMs: explicitRetry ? 20000 : 8000);
                if (TargetResolver.ResolveMissing(config.Launchers, apps))
                {
                    if (File.ReadAllText(FilePath) != original)
                        throw new IOException("Configuration changed during discovery. Reload launchers to retry.");
                    Save(config);
                }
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

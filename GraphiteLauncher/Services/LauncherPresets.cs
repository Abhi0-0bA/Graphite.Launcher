// Publisher: Abhiraj Singh
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using GraphiteLauncher.Models;

namespace GraphiteLauncher.Services;

internal static partial class LauncherPresets
{
    internal static readonly string[] Names = ["Command browser", "Command Palette", "Windows Terminal", "Spotify",
        "ChatGPT", "Claude", "Default browser", "Files", "File Explorer", "Graphite Launcher", "Custom shortcut"];

    internal static LauncherEntry Create(string preset, IReadOnlyList<RegisteredApp> apps)
    {
        LauncherEntry App(string id, string icon, params string[] aliases) =>
            new(id, preset, "appId", AppDiscovery.FindUnique(apps, [preset, .. aliases]), icon);
        return preset switch
        {
            "Graphite Launcher" => new("graphite-editor", preset, "editor", "configure", "Assets/Graphite/Graphite.ico", false),
            "Command browser" => new("palette", "Browser", "browser", "https", "graphite:command", false),
            "Command Palette" => new("command-palette", preset, "palette", "x-cmdpal://", "graphite:command"),
            "Windows Terminal" => App("terminal", "Assets/Graphite/Terminal.ico", "Terminal"),
            "Spotify" => App("spotify", "graphite:spotify"),
            "ChatGPT" => App("chatgpt", "graphite:openai"),
            "Claude" => App("claude", "graphite:claude"),
            "Files" => App("files", "Assets/Graphite/Files.ico"),
            "File Explorer" => new("explorer", preset, "path", @"%WINDIR%\explorer.exe", "Assets/Graphite/Files.ico"),
            "Default browser" => new("browser", "Browser", "browser", "https", "graphite:browser"),
            _ => new("custom-" + Guid.NewGuid().ToString("N"), "", "path", "", "graphite:app"),
        };
    }

    internal static List<LauncherEntry> Defaults(IReadOnlyList<RegisteredApp> apps)
    {
        LauncherEntry Choose(string[] names, LauncherEntry fallback)
        {
            foreach (var name in names)
            {
                var id = AppDiscovery.FindUnique(apps, name);
                if (id.Length > 0)
                    return name is "Spotify" or "ChatGPT" or "Claude" ? Create(name, apps)
                        : new("music", name, "appId", id, "graphite:music");
            }
            return fallback;
        }
        var terminal = Create("Windows Terminal", apps);
        return [Create("Command browser", apps),
            terminal.Target.Length > 0 ? terminal : terminal with { Kind = "path", Name = "Terminal", Target = @"%WINDIR%\System32\cmd.exe" },
            Choose(["ChatGPT", "Claude"], Create("ChatGPT", apps)),
            Choose(["Spotify", "Apple Music", "Media Player", "Windows Media Player"], Create("Spotify", apps)),
            Create("File Explorer", apps)];
    }

    internal static LauncherEntry Unique(LauncherEntry entry, IEnumerable<LauncherEntry> entries) =>
        entries.Any(x => string.Equals(x.Id, entry.Id, StringComparison.OrdinalIgnoreCase))
        ? entry with { Id = entry.Id + "-" + Guid.NewGuid().ToString("N") } : entry;

    // Convert the original stock Command shortcut while keeping its dock identity.
    internal static bool UpgradeCommandBrowser(List<LauncherEntry> entries)
    {
        bool changed = false;
        for (int i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            if (entry.Id != "palette" || entry.Kind != "palette" ||
                entry.Target != "x-cmdpal://" || entry.IconPath != "graphite:command") continue;
            entries[i] = entry with
            {
                Name = entry.Name == "Command Palette" ? "Browser" : entry.Name,
                Kind = "browser", Target = "https", ShowLabel = entry.ShowLabel ?? false,
            };
            changed = true;
        }
        return changed;
    }

    // Upgrade stock artwork. Once saved as v2, removing the default shortcut is permanent.
    internal static LauncherConfiguration Upgrade(LauncherConfiguration old)
    {
        var entries = old.Launchers.Select(item => (item.Id, item.IconPath.Replace('\\', '/')) switch
        {
            ("spotify", "Assets/Graphite/Music.ico") => item with { IconPath = "graphite:spotify" },
            ("chatgpt", "Assets/Graphite/Chat.ico") => item with { IconPath = "graphite:openai" },
            _ => item,
        }).ToList();
        UpgradeCommandBrowser(entries);
        if (!entries.Any(x => x.Kind == "palette" || (x.Id == "palette" && x.Kind == "browser")))
            entries.Insert(0, Unique(Create("Command browser", []), entries));
        return new(2, entries);
    }

    // Ask the Windows association service for the current HTTPS handler on every launch.
    [LibraryImport("shlwapi.dll", EntryPoint = "AssocQueryStringW", StringMarshalling = StringMarshalling.Utf16)]
    private static unsafe partial int AssocQueryString(uint flags, uint query, string association, string verb,
        char* output, ref uint length);

    internal static unsafe string BrowserPath()
    {
        uint length = 2048;
        char* path = stackalloc char[(int)length];
        if (AssocQueryString(0x1000, 2, "https", "open", path, ref length) != 0 || length < 2)
            throw new InvalidOperationException("Choose a browser from Installed apps in Configure Main Applications.");
        return new string(path);
    }
}

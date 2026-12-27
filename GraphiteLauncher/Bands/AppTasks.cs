// Publisher: Abhiraj Singh
using System;
using System.Diagnostics;
using System.IO;
using GraphiteLauncher.Models;
using GraphiteLauncher.Services;

namespace GraphiteLauncher.Bands;

// Taskbar-style shortcuts. The host owns the popup and supplies its primary action.
internal static class AppTasks
{
    internal static void Append(LauncherEntry entry, RunningWindow? window, Action<string, string, Action> add)
    {
        if (entry.Kind is "editor" or "palette") return;
        var target = RunningBand.Key(entry);
        var path = entry.Kind is "browser" or "path" ? target : window?.Path;
        var exe = Path.GetFileName(path)?.ToLowerInvariant();
        if (entry.Target.StartsWith("Microsoft.WindowsTerminal", StringComparison.OrdinalIgnoreCase) ||
            exe == "windowsterminal.exe")
        {
            var alias = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Microsoft", "WindowsApps", "wt.exe");
            if (File.Exists(alias))
                add("terminal", "New Terminal window", () => Start(alias, "-w", "new"));
            else if (window != null) add("open", "Open Terminal", () => ApplicationLauncher.Launch(entry));
        }
        else if (exe == "spotify.exe" || MediaSource.Executable(entry.Target) == "spotify.exe")
        {
            add("search", "Search Spotify", () => BandCommand.Open("spotify:search"));
            add("liked", "Liked Songs", () => BandCommand.Open("spotify:collection:tracks"));
        }
        else if (path != null && MediaSource.IsBrowser(exe ?? ""))
        {
            var firefox = exe == "firefox.exe";
            add("new", "New window", () => Start(path, firefox ? "-new-window" : "--new-window", "about:blank"));
            add("private", exe == "msedge.exe" ? "New InPrivate window" : "New private window",
                () => Start(path, exe switch
                {
                    "msedge.exe" => "--inprivate", "firefox.exe" => "-private-window",
                    "opera.exe" => "--private", _ => "--incognito"
                }));
        }
        else if (window != null && entry.Kind is "path" or "appId")
            add("open", exe == "explorer.exe" ? "New window" : "Launch again",
                () => ApplicationLauncher.Launch(entry));

        if (entry.Kind is "path" or "browser" && path != null && Path.IsPathFullyQualified(path))
            add("location", "Open file location", () =>
                Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"),
                    "/select,", path));
    }

    private static void Start(string file, params string[] arguments)
    {
        if (!Path.IsPathFullyQualified(file) || !File.Exists(file) ||
            !file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Application executable unavailable.");
        var info = new ProcessStartInfo(file) { UseShellExecute = false };
        foreach (var arg in arguments) info.ArgumentList.Add(arg);
        Process.Start(info)?.Dispose();
    }
}

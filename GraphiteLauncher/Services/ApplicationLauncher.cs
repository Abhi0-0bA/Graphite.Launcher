using System;
using System.Diagnostics;
using System.IO;
using GraphiteLauncher.Models;

namespace GraphiteLauncher.Services;

internal static class ApplicationLauncher
{
    public static void Launch(LauncherEntry entry)
    {
        if (string.IsNullOrWhiteSpace(entry.Target))
            throw new InvalidOperationException("Application not detected. Set its target in launchers.json.");
        if (entry.Kind == "appId")
        {
            if (entry.Target.Contains('\r') || entry.Target.Contains('\n') || entry.Target.Contains('"'))
                throw new InvalidOperationException("Invalid application ID.");
            var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            var info = new ProcessStartInfo(explorer) { UseShellExecute = false };
            info.ArgumentList.Add("shell:AppsFolder\\" + entry.Target);
            Process.Start(info)?.Dispose();
        }
        else if (entry.Kind == "path")
        {
            var path = Environment.ExpandEnvironmentVariables(entry.Target);
            if (!Path.IsPathFullyQualified(path) || !File.Exists(path) ||
                !(path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
                  path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Use an existing absolute .exe or .lnk path.");
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose();
        }
        else throw new InvalidOperationException("Unsupported launcher type.");
    }
}


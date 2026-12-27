// Publisher: Abhiraj Singh
using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace GraphiteLauncher.Services;

// An explicit repair for a persisted PowerToys layout, never an automatic
// write on provider activation. Operate only on exact duplicate Graphite pins
// within one location. Custom monitor layouts and other providers stay intact.
internal static class DockPinRepair
{
    internal static string Settings => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Packages", "Microsoft.CommandPalette_8wekyb3d8bbwe", "LocalState", "settings.json");

    internal static int Deduplicate(JsonObject settings)
    {
        int removed = 0;
        if (settings["DockSettings"] is not JsonObject dock) return 0;
        foreach (string group in new[] { "StartBands", "CenterBands", "EndBands" })
        {
            if (dock[group] is not JsonArray pins) continue;
            for (int i = pins.Count - 1; i > 0; i--)
            {
                if (pins[i] is not JsonObject pin ||
                    pin["CommandId"]?.GetValue<string>() is not ("org.graphite.launcher.dock" or "org.graphite.launcher.media" or "org.graphite.launcher.system" or "org.graphite.launcher.running") ||
                    pin["ProviderId"]?.GetValue<string>() is not string provider ||
                    !(provider.StartsWith("GraphiteLauncher_", StringComparison.OrdinalIgnoreCase) ||
                      provider.StartsWith("AbhirajSingh.GraphiteLauncherforDock_", StringComparison.OrdinalIgnoreCase))) continue;
                for (int j = 0; j < i; j++)
                {
                    if (!JsonNode.DeepEquals(pins[j], pin)) continue;
                    pins.RemoveAt(i);
                    removed++;
                    break;
                }
            }
        }
        return removed;
    }

    internal static string Repair(string path)
    {
        var original = File.ReadAllText(path);
        var settings = JsonNode.Parse(original)?.AsObject() ?? throw new InvalidDataException("No Dock settings found.");
        var count = Deduplicate(settings);
        if (count == 0) return "No duplicate Graphite pins found.";
        using var current = Process.GetCurrentProcess();
        foreach (var process in Process.GetProcessesByName("Microsoft.CmdPal.UI"))
        {
            using (process)
                if (process.SessionId == current.SessionId)
                    throw new InvalidOperationException("Exit PowerToys, then run Repair again. Restart PowerToys after the repair.");
        }
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, settings.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            if (File.ReadAllText(path) != original) throw new IOException("The layout changed. Reopen the editor and try again.");
            File.Replace(temp, path, path + ".graphite-" + DateTime.UtcNow.Ticks + ".bak");
        }
        finally { File.Delete(temp); }
        return $"Removed {count} duplicate pins. Backup saved beside settings.json. Restart PowerToys.";
    }
}

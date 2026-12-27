// Publisher: Abhiraj Singh
using System;
using System.Collections.Generic;
using GraphiteLauncher.Models;

namespace GraphiteLauncher.Services;

internal static class TargetResolver
{
    // A blank registered-app target is unresolved, not an instruction to launch
    // a different application. Never replace a target the user has set.
    public static bool ResolveMissing(List<LauncherEntry> entries, IReadOnlyList<RegisteredApp> apps)
    {
        var changed = false;
        for (var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            if (entry.Kind != "appId" || !string.IsNullOrWhiteSpace(entry.Target))
                continue;

            var names = string.Equals(entry.Name, "Windows Terminal", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(entry.Name, "Terminal", StringComparison.OrdinalIgnoreCase)
                ? new[] { "Terminal", "Windows Terminal" }
                : new[] { entry.Name };

            var target = AppDiscovery.FindUnique(apps, names);
            if (string.IsNullOrWhiteSpace(target)) continue;

            entries[i] = entry with { Target = target };
            changed = true;
        }

        return changed;
    }
}

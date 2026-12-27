// Publisher: Abhiraj Singh
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using GraphiteLauncher.Models;

namespace GraphiteLauncher.Services;

internal static class AppDiscovery
{
    // Get-StartApps uses the Windows shell's registered application catalog,
    // including packaged apps and conventional Start menu shortcuts.
    private static readonly object Gate = new();
    private static IReadOnlyList<RegisteredApp> _catalog = [];
    private static long _expires;
    public static IReadOnlyList<RegisteredApp> Discover(int timeoutMs = 8000)
    {
        lock (Gate)
        {
            if (Environment.TickCount64 < _expires) return _catalog;
            _catalog = ReadCatalog(timeoutMs);
            _expires = Environment.TickCount64 + (_catalog.Count == 0 ? 1500 : 30000);
            return _catalog;
        }
    }

    private static IReadOnlyList<RegisteredApp> ReadCatalog(int timeoutMs)
    {
        var ps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            "System32", "WindowsPowerShell", "v1.0", "powershell.exe");
        try
        {
            var info = new ProcessStartInfo(ps)
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = System.Text.Encoding.UTF8,
            };
            foreach (var arg in new[] { "-NoProfile", "-NonInteractive", "-Command",
                "$ErrorActionPreference='Stop'; [Console]::OutputEncoding=[System.Text.Encoding]::UTF8; ConvertTo-Json -InputObject @(Get-StartApps | Select-Object Name,AppID) -Compress" })
                info.ArgumentList.Add(arg);

            using var process = Process.Start(info);
            if (process is null) return [];
            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(timeoutMs)) { process.Kill(); return []; }
            if (process.ExitCode != 0) return [];
            return ParseApps(output.GetAwaiter().GetResult());
        }
        catch (Exception) { return []; }
    }

    internal static IReadOnlyList<RegisteredApp> ParseApps(string output)
    {
        using var document = JsonDocument.Parse(output.TrimStart('\uFEFF'));
        if (document.RootElement.ValueKind != JsonValueKind.Array) return [];

        var apps = new List<RegisteredApp>();
        foreach (var item in document.RootElement.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object ||
                !item.TryGetProperty("Name", out var name) ||
                !item.TryGetProperty("AppID", out var id) ||
                name.ValueKind != JsonValueKind.String || id.ValueKind != JsonValueKind.String)
                continue;

            var app = new RegisteredApp(name.GetString() ?? "", id.GetString() ?? "");
            if (!string.IsNullOrWhiteSpace(app.Name) && !string.IsNullOrWhiteSpace(app.AppID))
                apps.Add(app);
        }
        return apps;
    }

    public static string FindUnique(IReadOnlyList<RegisteredApp> apps, params string[] names)
    {
        var matches = apps.Where(a => names.Any(n =>
            string.Equals(n, a.Name, StringComparison.OrdinalIgnoreCase)))
            .Select(a => a.AppID).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        return matches.Length == 1 ? matches[0] : "";
    }
}

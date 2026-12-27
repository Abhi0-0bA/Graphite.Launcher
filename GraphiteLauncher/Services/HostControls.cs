// Publisher: Abhiraj Singh
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Automation;
using GraphiteLauncher.Bands;

namespace GraphiteLauncher.Services;

internal static class HostControls
{
    private const string Palette = "Microsoft.CmdPal.UI";
    private static readonly string[] Hosts = ["PowerToys", Palette, "PowerToys.CommandPalette"];
    private static bool IsCurrentHost(Process process, int session)
    {
        if (process.SessionId != session || process.Id == Environment.ProcessId) return false;
        string path = process.MainModule?.FileName ?? "";
        return path.Contains(@"\PowerToys\", StringComparison.OrdinalIgnoreCase) ||
            path.Contains(@"\Microsoft.CommandPalette_", StringComparison.OrdinalIgnoreCase) ||
            path.Contains(@"\Microsoft.PowerToys_", StringComparison.OrdinalIgnoreCase);
    }

    // Operate the host's actual settings switch. Never edit a live settings file.
    internal static async Task<bool> DisableDock()
    {
        using var self = Process.GetCurrentProcess();
        int session = self.SessionId;
        var ids = new System.Collections.Generic.HashSet<int>();
        foreach (var host in Process.GetProcessesByName(Palette))
        {
            using (host)
                if (IsCurrentHost(host, session)) ids.Add(host.Id);
        }
        if (ids.Count == 0) return true;
        if (File.Exists(DockPinRepair.Settings))
        {
            using var settings = System.Text.Json.JsonDocument.Parse(File.ReadAllText(DockPinRepair.Settings));
            if (settings.RootElement.TryGetProperty("EnableDock", out var state) &&
                state.ValueKind == System.Text.Json.JsonValueKind.False) return true;
        }
        BandCommand.Open("x-cmdpal://settings/dock-enabled");
        var toggle = new PropertyCondition(AutomationElement.AutomationIdProperty, "CmdPal_DockSettingsPage_EnableDock");
        for (int attempt = 0; attempt < 16; attempt++)
        {
            await Task.Delay(180).ConfigureAwait(false);
            foreach (int pid in ids)
            {
                var windows = AutomationElement.RootElement.FindAll(TreeScope.Children,
                    new PropertyCondition(AutomationElement.ProcessIdProperty, pid));
                foreach (AutomationElement window in windows)
                {
                    try
                    {
                        var control = window.FindFirst(TreeScope.Descendants, toggle);
                        if (control == null || !control.TryGetCurrentPattern(TogglePattern.Pattern, out var pattern)) continue;
                        var button = (TogglePattern)pattern;
                        if (button.Current.ToggleState == ToggleState.On) button.Toggle();
                        await Task.Delay(200).ConfigureAwait(false);
                        return button.Current.ToggleState == ToggleState.Off;
                    }
                    catch (ElementNotAvailableException) { }
                }
            }
        }
        return false;
    }

    internal static async Task<string[]> StopHosts()
    {
        using var self = Process.GetCurrentProcess();
        var failed = new System.Collections.Generic.List<string>();
        foreach (string name in Hosts)
        foreach (var host in Process.GetProcessesByName(name))
        {
            using (host)
            {
                try
                {
                    if (host.SessionId != self.SessionId) continue;
                    if (!IsCurrentHost(host, self.SessionId)) { failed.Add(name); continue; }
                    host.Kill(entireProcessTree: false);
                    await host.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(3)).ConfigureAwait(false);
                }
                catch (InvalidOperationException) { /* Already exited. */ }
                catch (Exception) { failed.Add(name); }
            }
        }
        return failed.Distinct().ToArray();
    }
}

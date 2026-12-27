// Publisher: Abhiraj Singh
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Automation;
using GraphiteLauncher.Bands;
using Windows.System.Power;

namespace GraphiteLauncher.Services;

// The WinRT property is read-only. Only operate a positively identified
// Quick Settings toggle. Other languages/builds retain the Settings shortcut.
internal static partial class EnergySaverShortcut
{
    [LibraryImport("user32")] private static partial nint GetForegroundWindow();

    internal static async Task<bool> Set(bool enabled)
    {
        if ((PowerManager.EnergySaverStatus == EnergySaverStatus.On) == enabled) return true;
        BandCommand.Press(0x41, windows: true);
        var names = new OrCondition(
            new PropertyCondition(AutomationElement.NameProperty, "Energy saver", PropertyConditionFlags.IgnoreCase),
            new PropertyCondition(AutomationElement.NameProperty, "Battery saver", PropertyConditionFlags.IgnoreCase));
        for (int i = 0; i < 9; i++)
        {
            await Task.Delay(125).ConfigureAwait(false);
            var hwnd = GetForegroundWindow();
            if (hwnd == 0) continue;
            var root = AutomationElement.FromHandle(hwnd);
            using var host = Process.GetProcessById(root.Current.ProcessId);
            if (host.ProcessName is not ("ShellHost" or "ShellExperienceHost") ||
                host.MainModule?.FileName?.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\",
                    StringComparison.OrdinalIgnoreCase) != true) continue;
            var button = root.FindFirst(TreeScope.Descendants, new AndCondition(names,
                new PropertyCondition(AutomationElement.IsTogglePatternAvailableProperty, true)));
            if (button == null || !button.Current.IsEnabled || button.Current.IsOffscreen ||
                GetForegroundWindow() != hwnd || !button.TryGetCurrentPattern(TogglePattern.Pattern, out var pattern)) continue;
            var toggle = (TogglePattern)pattern;
            if (toggle.Current.ToggleState == (enabled ? ToggleState.Off : ToggleState.On)) toggle.Toggle();
            for (int n = 0; n < 8; n++)
            {
                await Task.Delay(125).ConfigureAwait(false);
                if ((PowerManager.EnergySaverStatus == EnergySaverStatus.On) == enabled) return true;
            }
            break;
        }
        return false;
    }
}

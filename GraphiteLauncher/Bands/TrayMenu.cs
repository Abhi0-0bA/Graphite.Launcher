using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;

namespace GraphiteLauncher.Bands;

// Explorer has no app URI for the hidden-icons flyout. Only invoke its
// specific accessibility control, never click a guessed screen position.
internal static partial class TrayMenu
{
    [LibraryImport("user32", EntryPoint = "FindWindowW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint FindWindow(string className, string? title);
    [LibraryImport("user32")]
    private static partial int IsWindowVisible(nint window);
    [LibraryImport("user32")]
    private static partial int ShowWindowAsync(nint window, int command);

    private static bool IsOpen() =>
        IsWindowVisible(FindWindow("TopLevelWindowForOverflowXamlIsland", null)) != 0 ||
        IsWindowVisible(FindWindow("NotifyIconOverflowWindow", null)) != 0;

    private static bool TryExpand(nint bar)
    {
        try
        {
            var button = AutomationElement.FromHandle(bar).FindFirst(TreeScope.Descendants, new OrCondition(
                new PropertyCondition(AutomationElement.AutomationIdProperty, "SystemTrayChevron"),
                new PropertyCondition(AutomationElement.ClassNameProperty, "SystemTray.ChevronIcon"),
                new PropertyCondition(AutomationElement.NameProperty, "Show hidden icons")));
            if (button is null || !button.Current.IsEnabled) return false;
            if (button.TryGetCurrentPattern(ExpandCollapsePattern.Pattern, out var expand))
                ((ExpandCollapsePattern)expand).Expand();
            else if (button.TryGetCurrentPattern(InvokePattern.Pattern, out var invoke))
                ((InvokePattern)invoke).Invoke();
            else if (button.TryGetCurrentPattern(TogglePattern.Pattern, out var toggle))
                ((TogglePattern)toggle).Toggle();
            else return false;
            return SpinWait.SpinUntil(IsOpen, 400);
        }
        catch (Exception e) when (e is ElementNotAvailableException or InvalidOperationException or COMException)
        {
            return false;
        }
    }

    internal static void Open()
    {
        var bar = FindWindow("Shell_TrayWnd", null);
        if (bar == 0) throw new InvalidOperationException("Windows Explorer's taskbar is unavailable.");
        if (IsOpen() || TryExpand(bar)) return;

        // A third-party taskbar hider can remove the chevron from the UIA tree.
        // Reveal only for this request and restore the previous state on every exit.
        if (IsWindowVisible(bar) == 0)
        {
            try
            {
                _ = ShowWindowAsync(bar, 8); // SW_SHOWNA
                if (SpinWait.SpinUntil(() => IsWindowVisible(bar) != 0, 250) &&
                    (IsOpen() || TryExpand(bar))) return;
            }
            finally { _ = ShowWindowAsync(bar, 0); }
        }
        throw new InvalidOperationException("Enable Hidden icon menu in Taskbar settings and pause any taskbar hider.");
    }
}

using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;
using GraphiteLauncher.Editor;
using GraphiteLauncher.Services;

namespace GraphiteLauncher.Bands;

internal static partial class TrayMenu
{
    private const string Toggle = @"Local\Graphite.TaskbarHider.Toggle";
    private const string Reveal = @"Local\Graphite.TaskbarHider.ShowTray";

    [LibraryImport("user32", EntryPoint = "FindWindowW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint FindWindow(string className, string? title);
    [LibraryImport("user32")]
    private static partial int IsWindowVisible(nint window);
    [LibraryImport("user32")]
    private static partial int SetForegroundWindow(nint window);

    internal static void Open() => _ = Desktop.Dispatcher.InvokeAsync(TrayWindow.Open);

    internal static bool ToggleTaskbar() => Signal(Toggle);

    private static bool Signal(string name)
    {
        try
        {
            using var request = EventWaitHandle.OpenExisting(name);
            return request.Set();
        }
        catch (WaitHandleCannotBeOpenedException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    private static nint Overflow()
    {
        var panel = FindWindow("TopLevelWindowForOverflowXamlIsland", null);
        if (IsWindowVisible(panel) != 0) return panel;
        panel = FindWindow("NotifyIconOverflowWindow", null);
        return IsWindowVisible(panel) != 0 ? panel : 0;
    }

    private static bool Activate(AutomationElement button, nint panel, bool menu)
    {
        if (!button.Current.IsEnabled) return false;
        if (!menu && button.TryGetCurrentPattern(InvokePattern.Pattern, out var invoke))
        {
            ((InvokePattern)invoke).Invoke();
            return true;
        }
        if (!menu && button.TryGetCurrentPattern(ExpandCollapsePattern.Pattern, out var expand))
        {
            ((ExpandCollapsePattern)expand).Expand();
            return true;
        }
        if (!menu && button.TryGetCurrentPattern(TogglePattern.Pattern, out var toggle))
        {
            ((TogglePattern)toggle).Toggle();
            return true;
        }

        // Keyboard-only Explorer buttons. Verify UIA focus immediately before
        // the key, never send input to an unverified foreground application.
        if (!button.Current.IsKeyboardFocusable) return false;
        _ = SetForegroundWindow(panel);
        button.SetFocus();
        if (AutomationElement.FocusedElement is not { } focus ||
            !Automation.Compare(focus, button)) return false;
        BandCommand.Press(menu ? (ushort)0x5D : (ushort)0x0D);
        return true;
    }

    internal static int Match(TrayEntry entry, string[] names)
    {
        foreach (var label in new[] { entry.Tip, entry.Name })
        {
            if (string.IsNullOrWhiteSpace(label)) continue;
            var found = -1;
            for (int i = 0; i < names.Length; i++)
            {
                if (!string.Equals(names[i].Trim(), label.Trim(), StringComparison.OrdinalIgnoreCase)) continue;
                if (found >= 0) return -1;
                found = i;
            }
            if (found >= 0) return found;
        }
        return -1;
    }

    private static bool TryItem(nint panel, TrayEntry entry, bool menu)
    {
        if (panel == 0 || IsWindowVisible(panel) == 0) return false;
        bool overflow = panel == Overflow();
        var buttons = AutomationElement.FromHandle(panel).FindAll(TreeScope.Descendants,
            new OrCondition(
                new PropertyCondition(AutomationElement.AutomationIdProperty, "SystemTrayIcon"),
                new PropertyCondition(AutomationElement.ClassNameProperty, "SystemTray.NormalButton"),
                new PropertyCondition(AutomationElement.ClassNameProperty, "SystemTray.NotifyIconView"),
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button)))
            .Cast<AutomationElement>().Where(b => !b.Current.IsOffscreen &&
                (overflow || b.Current.AutomationId == "SystemTrayIcon" ||
                 b.Current.ClassName.StartsWith("SystemTray.", StringComparison.Ordinal))).ToArray();
        var index = Match(entry, buttons.Select(b => b.Current.Name).ToArray());
        return index >= 0 && Activate(buttons[index], panel, menu);
    }

    private static bool TryShell(TrayEntry entry, bool menu)
    {
        var bar = FindWindow("Shell_TrayWnd", null);
        if (TryItem(Overflow(), entry, menu)) return true;
        if (bar == 0) return false;
        if (IsWindowVisible(bar) == 0)
        {
            if (!Signal(Reveal) || !SpinWait.SpinUntil(() => IsWindowVisible(bar) != 0, 700))
                return false;
        }
        if (TryItem(bar, entry, menu)) return true;
        if (Overflow() == 0)
        {
            var button = AutomationElement.FromHandle(bar).FindFirst(TreeScope.Descendants, new OrCondition(
                new PropertyCondition(AutomationElement.AutomationIdProperty, "SystemTrayChevron"),
                new PropertyCondition(AutomationElement.ClassNameProperty, "SystemTray.ChevronIcon"),
                new PropertyCondition(AutomationElement.NameProperty, "Show hidden icons")));
            if (button is null || !Activate(button, bar, false) ||
                !SpinWait.SpinUntil(() => Overflow() != 0, 800)) return false;
        }
        // The window may appear before Explorer finishes populating its buttons.
        for (var i = 0; i < 4; i++)
        {
            Thread.Sleep(65);
            if (TryItem(Overflow(), entry, menu)) return true;
        }
        return false;
    }

    internal static bool Run(TrayEntry entry, bool menu)
    {
        try { if (TryShell(entry, menu)) return true; }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or
            ElementNotAvailableException or UnauthorizedAccessException or ArgumentException) { }
        // A registry cache value is never a command. Only focus an existing window.
        return !menu && WindowFocus.TryFocus(new("tray", entry.Name, "path", entry.Path, ""));
    }
}

// Publisher: Abhiraj Singh
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace GraphiteLauncher.Services;

// Only the old standalone builds provided with this setup are eligible. Never
// enumerate or terminate unrelated scripts, Explorer folders or scheduled jobs.
internal static partial class DesktopMigration
{
    private const string ScriptHash = "C0D21D066DD4EA6D1AC2D1E178C0E4EE9C4E2DD126917DE36B596E8FC6954795";
    private const string HelperHash = "76AE5758FBD41B4EC6FF4643C1E668DB1902F05837F4AA8D1D3846DFF4530356";
    internal static string StartupShortcut => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Command Palette.ahk.lnk");

    private static bool Matches(string path, string hash)
    {
        if (!File.Exists(path)) return false;
        using var file = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(file)) == hash;
    }

    // The original preset may have been started by Task Scheduler without a Startup link.
    // Match both its exact path and its published bytes. Never stop arbitrary AHK scripts.
    internal static bool IsOriginalScript(string title)
    {
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "AutoHotkey", "Command Palette.ahk");
        return title.StartsWith(path + " - AutoHotkey ", StringComparison.OrdinalIgnoreCase)
            && Matches(path, ScriptHash);
    }

    internal static nint OriginalWindow()
    {
        nint window = 0;
        var buffer = new char[2048];
        while ((window = FindWindowEx(0, window, "AutoHotkey", null)) != 0)
        {
            var length = GetWindowText(window, buffer, buffer.Length);
            if (length > 0 && IsOriginalScript(new string(buffer, 0, length))) return window;
        }
        return 0;
    }

    internal static async System.Threading.Tasks.Task StopOriginalAsync()
    {
        var window = OriginalWindow();
        if (window == 0) return;
        if (PostMessage(window, 0x0010, 0, 0) == 0)
            throw new InvalidOperationException("Windows blocked closing Command Palette.ahk. Exit it from its AutoHotkey tray icon, then refresh.");
        for (int i = 0; i < 15; i++)
        {
            await System.Threading.Tasks.Task.Delay(80);
            if (OriginalWindow() == 0) return;
        }
        throw new InvalidOperationException("Command Palette.ahk is still running. Check its tray icon and logon task.");
    }

    internal static string RetireShortcut()
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true)!)!;
        string target = shell.CreateShortcut(StartupShortcut).TargetPath;
        if (!Matches(target, ScriptHash))
            throw new InvalidOperationException("The old shortcut points to a different script. Disable it manually in Startup Apps.");
        var backup = Path.Combine(HotkeyService.Scripts, "Command Palette.ahk.lnk.backup");
        Directory.CreateDirectory(HotkeyService.Scripts);
        File.Move(StartupShortcut, backup, false);
        // AutoHotkey's main window title starts with its absolute script path.
        // WM_CLOSE lets the interpreter handle normal exit and OnExit callbacks.
        nint window = 0;
        while ((window = FindWindowEx(0, window, "AutoHotkey", null)) != 0)
        {
            var buffer = new char[1024];
            var length = GetWindowText(window, buffer, buffer.Length);
            if (length <= 0 || !new string(buffer, 0, length).StartsWith(target + " - AutoHotkey", StringComparison.OrdinalIgnoreCase)) continue;
            _ = PostMessage(window, 0x0010, 0, 0);
        }
        return "Startup shortcut backed up in your scripts folder. Save to apply Graphite shortcuts.";
    }

    internal static string TransferTaskbar()
    {
        dynamic scheduler = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true)!)!;
        scheduler.Connect();
        dynamic root = scheduler.GetFolder("\\");
        foreach (dynamic task in root.GetTasks(1))
        {
            dynamic actions = task.Definition.Actions;
            if (actions.Count != 1 || actions[1].Type != 0) continue;
            string path = Environment.ExpandEnvironmentVariables(((string)actions[1].Path).Trim('"'));
            if (!Path.GetFileName(path).Equals("TaskbarHider.exe", StringComparison.OrdinalIgnoreCase) ||
                !Matches(path, HelperHash)) continue;
            bool enabled = task.Enabled;
            try
            {
                task.Enabled = false;
                if (task.State == 4) task.Stop(0);
            }
            catch { if (enabled) task.Enabled = true; throw; }
            TaskbarHiderService.RevealLegacyTaskbar();
            return "Disabled " + (string)task.Name + ". Save changes to use the built-in hider.";
        }
        throw new InvalidOperationException("No matching TaskbarHider task found. Stop the old helper in Task Scheduler first.");
    }

    [LibraryImport("user32", EntryPoint = "FindWindowExW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint FindWindowEx(nint parent, nint after, string className, string? title);
    [DllImport("user32", EntryPoint = "GetWindowTextW", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(nint window, [Out] char[] title, int count);
    [LibraryImport("user32", EntryPoint = "PostMessageW")]
    private static partial int PostMessage(nint window, uint message, nuint wParam, nint lParam);
}

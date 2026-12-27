// Publisher: Abhiraj Singh
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using GraphiteLauncher.Models;

namespace GraphiteLauncher.Services;

// STA-owned. Never stop an unrelated AutoHotkey process or autostart a
// user-authored script. Only the bundled preset is managed by the switch.
internal static class HotkeyService
{
    private static readonly string[] ExeNames = ["AutoHotkey64.exe", "AutoHotkey.exe", "AutoHotkey32.exe"];
    private static Process? _process;
    private static HotkeySettings? _current;
    internal static string Template => Path.Combine(AppContext.BaseDirectory, "Assets", "CommandPalette.ahk");
    internal static string Scripts => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Graphite Launcher", "Scripts");
    internal static string? Interpreter => new[]
    {
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs"),
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
    }.SelectMany(root => ExeNames
        .Select(exe => Path.Combine(root, "AutoHotkey", "v2", exe))).FirstOrDefault(File.Exists);

    internal static bool Running => _process is { HasExited: false };
    internal static string? Error { get; private set; }

    internal static void Apply(HotkeySettings settings)
    {
        if (_current == settings && Running) return;
        Stop();
        if (Error != null) return;
        if (!settings.Enabled || (settings.WinE == "Explorer" && settings.WinKey == "Start")) return;
        try
        {
            if (DesktopMigration.OriginalWindow() != 0)
                throw new InvalidOperationException("The original Command Palette.ahk is running. Save from AutoHotkey to switch to Graphite.");
            if (File.Exists(DesktopMigration.StartupShortcut)) throw new InvalidOperationException("Retire the old Command Palette startup script first.");
            var exe = Interpreter ?? throw new FileNotFoundException("Install AutoHotkey v2 to enable shortcuts.");
            if (!File.Exists(Template)) throw new FileNotFoundException("Shortcut preset is missing.");
            if (settings.WinE == "Custom" && (!File.Exists(settings.CustomPath) ||
                !settings.CustomPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
                !Path.IsPathFullyQualified(settings.CustomPath) || settings.CustomPath.StartsWith(@"\\", StringComparison.Ordinal)))
                throw new InvalidDataException("Choose an existing local .exe for Win + E.");
            var info = new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = AppContext.BaseDirectory };
            info.ArgumentList.Add("/ErrorStdOut");
            info.ArgumentList.Add(Template);
            info.ArgumentList.Add(settings.WinKey);
            info.ArgumentList.Add(settings.WinE);
            info.ArgumentList.Add(settings.WinE == "Custom" ? settings.CustomPath : "");
            info.ArgumentList.Add(Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            _process = Process.Start(info) ?? throw new InvalidOperationException("AutoHotkey did not start.");
            _current = settings;
            var child = _process;
            child.Exited += (_, _) => _ = Editor.Desktop.Dispatcher.InvokeAsync(() =>
            {
                if (_process != child) return;
                Error = $"AutoHotkey stopped (exit {child.ExitCode}). Check the v2 installation and refresh.";
                _process = null;
                _current = null;
                child.Dispose();
            });
            child.EnableRaisingEvents = true;
        }
        catch (Exception ex) { Error = ex.Message; }
    }

    internal static void Stop()
    {
        Error = null;
        var child = _process;
        if (child is null) return;
        try
        {
            if (!child.HasExited)
            {
                child.Kill();
                if (!child.WaitForExit(1500))
                {
                    Error = "The Graphite shortcut script is still running. Save again to retry.";
                    return;
                }
            }
        }
        catch (Exception ex)
        {
            if (!child.HasExited) { Error = ex.Message; return; }
        }
        _process = null;
        _current = null;
        child.Dispose();
    }

    internal static void Install()
    {
        var winget = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Microsoft", "WindowsApps", "winget.exe");
        if (!File.Exists(winget))
        {
            Bands.BandCommand.Open("https://www.autohotkey.com/");
            return;
        }
        Process.Start(new ProcessStartInfo(winget, "install --exact --id AutoHotkey.AutoHotkey --source winget --interactive")
            { UseShellExecute = true })?.Dispose();
    }
}

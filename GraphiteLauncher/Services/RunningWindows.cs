// Publisher: Abhiraj Singh
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using GraphiteLauncher.Models;

namespace GraphiteLauncher.Services;

internal sealed record RunningWindow(nint Handle, uint Pid, string Caption, string Path, string AppId)
{
    internal bool IsEditor => Pid == Environment.ProcessId && AppId == "configure";
    internal string Name => IsEditor ? "Graphite Launcher" : System.IO.Path.GetFileNameWithoutExtension(Path);
    internal LauncherEntry Shortcut => IsEditor ? LauncherPresets.Create("Graphite Launcher", []) : new("pin-" + Guid.NewGuid().ToString("N"), Name,
        AppId.Contains('!') ? "appId" : "path", AppId.Contains('!') ? AppId : Path, "graphite:app", false);
}

internal static unsafe partial class WindowFocus
{
    private sealed record Scan(List<RunningWindow> Windows, Dictionary<uint, (string Path, string AppId)> Processes);

    internal static List<RunningWindow> Windows() => Windows([]);

    internal static List<RunningWindow> Windows(Dictionary<uint, (string Path, string AppId)> processes)
    {
        var windows = new List<RunningWindow>();
        var state = GCHandle.Alloc(new Scan(windows, processes));
        try { _ = EnumWindows(&VisitRunning, GCHandle.ToIntPtr(state)); }
        finally { state.Free(); }
        return windows;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int VisitRunning(nint hwnd, nint context)
    {
        try
        {
            if (IsWindowVisible(hwnd) == 0 || GetWindow(hwnd, 4) != 0 ||
                (GetWindowLongPtrW(hwnd, -20) & 0x80) != 0 ||
                (DwmGetWindowAttribute(hwnd, 14, out var cloaked, 4) == 0 && cloaked != 0)) return 1;
            GetWindowThreadProcessId(hwnd, out uint pid);
            var scan = (Scan)GCHandle.FromIntPtr(context).Target!;
            // Avoid querying captions across our own UI threads. Only the editor is a task.
            if (pid == Environment.ProcessId)
            {
                if (hwnd == Editor.LauncherWindow.EditorHandle)
                    scan.Windows.Add(new(hwnd, pid, "Graphite Launcher", Environment.ProcessPath ?? "", "configure"));
                return 1;
            }
            if (GetWindowTextLengthW(hwnd) == 0 || !IsAppWindow(hwnd)) return 1;
            char* buffer = stackalloc char[2048];
            if (!scan.Processes.TryGetValue(pid, out var info))
            {
                var process = OpenProcess(0x1000, 0, pid);
                if (process == 0) return 1;
                try
                {
                    uint length = 2048;
                    if (QueryFullProcessImageNameW(process, 0, buffer, ref length) == 0) return 1;
                    string path = new(buffer, 0, (int)length);
                    length = 2048;
                    string appId = GetApplicationUserModelId(process, ref length, buffer) == 0 && length > 1
                        ? new string(buffer, 0, (int)length - 1) : "";
                    scan.Processes[pid] = info = (path, appId);
                }
                finally { _ = CloseHandle(process); }
            }
            if (Path.GetFileName(info.Path.AsSpan()).Equals("Microsoft.CmdPal.UI.exe", StringComparison.OrdinalIgnoreCase)) return 1;
            int count = GetWindowTextW(hwnd, buffer, 2048);
            if (count > 0)
                scan.Windows.Add(new(hwnd, pid, new string(buffer, 0, count), info.Path, info.AppId));
        }
        catch (Exception) { }
        return 1;
    }

    private static bool IsAppWindow(nint hwnd)
    {
        char* name = stackalloc char[128];
        int n = GetClassNameW(hwnd, name, 128);
        return n > 0 && new string(name, 0, n) is not ("Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd");
    }

    internal static bool Minimized(RunningWindow item) => IsIconic(item.Handle) != 0;

    internal static void Minimize(RunningWindow item)
    {
        if (GetWindowThreadProcessId(item.Handle, out var pid) == 0 || pid != item.Pid ||
            IsWindowVisible(item.Handle) == 0 || !IsAppWindow(item.Handle))
            throw new InvalidOperationException("This window has closed.");
        _ = ShowWindowAsync(item.Handle, 6);
    }

    internal static void Act(RunningWindow item, bool close)
    {
        if (GetWindowThreadProcessId(item.Handle, out var current) == 0 || current != item.Pid ||
            IsWindowVisible(item.Handle) == 0 || !IsAppWindow(item.Handle))
            throw new InvalidOperationException("This window has closed.");
        if (!close) Focus(item.Handle);
        else if (PostMessageW(item.Handle, 0x0010, 0, 0) == 0)
            throw new InvalidOperationException("Windows blocked the close request.");
    }

    [LibraryImport("user32")] private static partial nint GetWindowLongPtrW(nint hwnd, int index);
    [LibraryImport("user32")] private static partial int GetClassNameW(nint hwnd, char* name, int size);
    [LibraryImport("user32")] private static partial int PostMessageW(nint hwnd, uint message, nuint wParam, nint lParam);
}

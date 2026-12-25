using System;
using System.IO;
using System.Runtime.InteropServices;
using GraphiteLauncher.Models;

namespace GraphiteLauncher.Services;

internal static unsafe partial class WindowFocus
{
    private sealed class Search(LauncherEntry entry)
    {
        internal readonly LauncherEntry Entry = entry;
        internal nint Window;
    }

    internal static bool TryFocus(LauncherEntry entry)
    {
        if (!OperatingSystem.IsWindows() || string.IsNullOrWhiteSpace(entry.Target)) return false;
        if (entry.Kind == "path")
        {
            var path = Environment.ExpandEnvironmentVariables(entry.Target);
            if (!Path.IsPathFullyQualified(path) || !path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                return false;
            entry = entry with { Target = Path.GetFullPath(path) };
        }
        else if (entry.Kind != "appId") return false;

        var search = new Search(entry);
        var handle = GCHandle.Alloc(search);
        try { _ = EnumWindows(&Visit, GCHandle.ToIntPtr(handle)); }
        finally { handle.Free(); }
        var window = search.Window;
        if (window == 0) return false;
        if (IsIconic(window) != 0) _ = ShowWindowAsync(window, 9);
        if (SetForegroundWindow(window) == 0) _ = FlashWindow(window, 1);
        // Windows can restrict foreground changes. Avoid creating a duplicate.
        return true;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int Visit(nint window, nint context)
    {
        try
        {
            if (IsWindowVisible(window) == 0 || GetWindow(window, 4) != 0 ||
                GetWindowTextLengthW(window) == 0) return 1;
            if (DwmGetWindowAttribute(window, 14, out var cloaked, 4) == 0 && cloaked != 0) return 1;
            _ = GetWindowThreadProcessId(window, out var pid);
            var search = (Search)GCHandle.FromIntPtr(context).Target!;
            if (!Matches(pid, search.Entry)) return 1;
            search.Window = window;
            return 0;
        }
        catch (Exception) { return 1; } // Never propagate exceptions through a native callback.
    }

    private static bool Matches(uint pid, LauncherEntry entry)
    {
        var process = OpenProcess(0x1000, 0, pid);
        if (process == 0) return false;
        try
        {
            char* buffer = stackalloc char[1024];
            uint length = 1024;
            if (entry.Kind == "appId")
            {
                if (GetApplicationUserModelId(process, ref length, buffer) != 0 || length < 2) return false;
                length--; // App IDs include the null terminator.
            }
            else if (QueryFullProcessImageNameW(process, 0, buffer, ref length) == 0) return false;
            return new ReadOnlySpan<char>(buffer, (int)length).Equals(entry.Target, StringComparison.OrdinalIgnoreCase);
        }
        finally { _ = CloseHandle(process); }
    }

    [LibraryImport("user32")] private static partial int EnumWindows(delegate* unmanaged[Stdcall]<nint,nint,int> callback, nint context);
    [LibraryImport("user32")] private static partial int IsWindowVisible(nint window);
    [LibraryImport("user32")] private static partial int IsIconic(nint window);
    [LibraryImport("user32")] private static partial int GetWindowTextLengthW(nint window);
    [LibraryImport("user32")] private static partial nint GetWindow(nint window, uint command);
    [LibraryImport("user32")] private static partial uint GetWindowThreadProcessId(nint window, out uint pid);
    [LibraryImport("user32")] private static partial int SetForegroundWindow(nint window);
    [LibraryImport("user32")] private static partial int ShowWindowAsync(nint window, int command);
    [LibraryImport("user32")] private static partial int FlashWindow(nint window, int invert);
    [LibraryImport("dwmapi")] private static partial int DwmGetWindowAttribute(nint window, uint attribute, out int value, uint size);
    [LibraryImport("kernel32")] private static partial nint OpenProcess(uint access, int inherit, uint pid);
    [LibraryImport("kernel32")] private static partial int CloseHandle(nint handle);
    [LibraryImport("kernel32")] private static partial int GetApplicationUserModelId(nint process, ref uint length, char* buffer);
    [LibraryImport("kernel32")] private static partial int QueryFullProcessImageNameW(nint process, uint flags, char* buffer, ref uint length);
}

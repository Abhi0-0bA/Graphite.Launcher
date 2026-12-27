// Publisher: Abhiraj Singh
using System;
using System.IO;
using System.Runtime.InteropServices;
using GraphiteLauncher.Models;

namespace GraphiteLauncher.Services;

internal static unsafe partial class WindowFocus
{
    private sealed class Search(LauncherEntry? entry = null, MediaSource? media = null)
    {
        internal readonly LauncherEntry? Entry = entry;
        internal readonly MediaSource? Media = media;
        internal nint Window;
        internal string? Path;
        internal int Score;
    }

    internal sealed record MediaWindow(nint Handle, string? Path);

    internal static MediaWindow? FindMediaWindow(MediaSource source)
    {
        if (!OperatingSystem.IsWindows() || string.IsNullOrWhiteSpace(source.Id)) return null;
        var search = new Search(media: source);
        Enumerate(search);
        return search.Window == 0 ? null : new(search.Window, search.Path);
    }

    internal static bool TryFocusMedia(MediaSource source) =>
        FindMediaWindow(source) is { } window && Focus(window.Handle);

    internal static bool TryFocus(LauncherEntry entry)
    {
        if (!OperatingSystem.IsWindows() || string.IsNullOrWhiteSpace(entry.Target)) return false;
        if (entry.Kind == "path")
        {
            var path = Environment.ExpandEnvironmentVariables(entry.Target);
            if (path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) && File.Exists(path))
                path = ShortcutExecutable(path) ?? path;
            if (!Path.IsPathFullyQualified(path) || !path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                return false;
            entry = entry with { Target = Path.GetFullPath(path) };
        }
        else if (entry.Kind != "appId") return false;

        var search = new Search(entry);
        Enumerate(search);
        return Focus(search.Window);
    }

    internal static string? ShortcutExecutable(string path)
    {
        object? shell = null, shortcut = null;
        try
        {
            var type = Type.GetTypeFromProgID("WScript.Shell");
            if (type == null) return null;
            shell = Activator.CreateInstance(type);
            shortcut = ((dynamic)shell!).CreateShortcut(path);
            if (!string.IsNullOrWhiteSpace((string)((dynamic)shortcut!).Arguments)) return null;
            return (string)((dynamic)shortcut).TargetPath;
        }
        catch (Exception) { return null; }
        finally
        {
            if (shortcut != null && Marshal.IsComObject(shortcut)) Marshal.ReleaseComObject(shortcut);
            if (shell != null && Marshal.IsComObject(shell)) Marshal.ReleaseComObject(shell);
        }
    }

    private static void Enumerate(Search search)
    {
        var handle = GCHandle.Alloc(search);
        try { _ = EnumWindows(&Visit, GCHandle.ToIntPtr(handle)); }
        finally { handle.Free(); }
    }

    private static bool Focus(nint window)
    {
        if (window == 0 || IsWindow(window) == 0) return false;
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
                GetWindowTextLengthW(window) == 0 || !IsAppWindow(window)) return 1;
            if (DwmGetWindowAttribute(window, 14, out var cloaked, 4) == 0 && cloaked != 0) return 1;
            _ = GetWindowThreadProcessId(window, out var pid);
            var search = (Search)GCHandle.FromIntPtr(context).Target!;
            if (search.Media is { } source)
            {
                var score = MediaScore(window, pid, source, out var path);
                if (score > search.Score)
                {
                    search.Window = window;
                    search.Path = path;
                    search.Score = score;
                }
                // Prefer a title match within the same source app over the first window.
                return 1;
            }
            var entry = search.Entry!;
            if (!Matches(pid, entry) && (entry.Kind != "appId" ||
                !string.Equals(ShellAppIdentity.WindowId(window), entry.Target, StringComparison.OrdinalIgnoreCase))) return 1;
            search.Window = window;
            return 0;
        }
        catch (Exception) { return 1; } // Never propagate exceptions through a native callback.
    }

    private static int MediaScore(nint window, uint pid, MediaSource source, out string? path)
    {
        path = null;
        string processId = "";
        var process = OpenProcess(0x1000, 0, pid);
        if (process != 0)
        {
            try
            {
                char* buffer = stackalloc char[2048];
                uint length = 2048;
                if (QueryFullProcessImageNameW(process, 0, buffer, ref length) != 0)
                    path = new string(buffer, 0, (int)length);
                length = 2048;
                if (GetApplicationUserModelId(process, ref length, buffer) == 0 && length > 1)
                    processId = new string(buffer, 0, (int)length - 1);
            }
            finally { _ = CloseHandle(process); }
        }
        string windowId;
        try { windowId = ShellAppIdentity.WindowId(window); }
        catch (Exception) { windowId = ""; }
        char* title = stackalloc char[2048];
        var count = GetWindowTextW(window, title, 2048);
        return source.WindowScore(windowId, processId, path, count > 0 ? new string(title, 0, count) : "");
    }

    internal static bool MatchesWindow(nint window, LauncherEntry entry) =>
        GetWindowThreadProcessId(window, out uint pid) != 0 && Matches(pid, entry);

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
    [LibraryImport("user32")] private static partial int IsWindow(nint window);
    [LibraryImport("user32")] private static partial int IsWindowVisible(nint window);
    [LibraryImport("user32")] private static partial int GetWindowTextW(nint window, char* text, int maxCount);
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

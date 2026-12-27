// Publisher: Abhiraj Singh
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace GraphiteLauncher.Services;

internal sealed record TrayEntry(string Name, string Tip, string Path, ImageSource? Icon, string? LiveId = null)
{
    public string Label => Name;
    public ImageSource? Artwork => Icon;
    public string Description => Tip.Length > 0 ? Tip : Name;

    internal bool Matches(string query) => Name.Contains(query, StringComparison.CurrentCultureIgnoreCase)
        || Tip.Contains(query, StringComparison.CurrentCultureIgnoreCase);

    internal bool SameIcon(TrayEntry other) => LiveId is not null || other.LiveId is not null
        ? LiveId == other.LiveId : Path == other.Path && Name == other.Name && Tip == other.Tip;
}

internal static class TrayCatalog
{
    // Explorer's notification snapshot interface is optional and undocumented.
    // Register only long enough to receive the initial list. Never write preferences.
    [ComImport, Guid("D133CE13-3537-48BA-93A7-AFCD5D2053B4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ITrayNotify
    {
        void RegisterCallback([MarshalAs(UnmanagedType.Interface)] ICallback callback, out ulong cookie);
        void UnregisterCallback(ulong cookie);
    }

    [ComVisible(true), Guid("D782CCBA-AFB0-43F1-94DB-FDA3779EACCB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICallback
    {
        void Notify(uint change, nint data);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Item
    {
        public nint Executable, Tooltip, Icon, Window;
        public uint Preference, Id;
        public Guid Guid;
    }

    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    private sealed class Snapshot : ICallback
    {
        internal readonly Dictionary<(nint, uint, Guid), TrayEntry> Entries = [];

        public void Notify(uint change, nint data)
        {
            if (data == 0) return;
            try
            {
                var item = Marshal.PtrToStructure<Item>(data);
                if (item.Window == 0 || item.Icon == 0) return;
                var path = Marshal.PtrToStringUni(item.Executable) ?? "";
                if (IsExplorerIcon(path)) return;
                var tip = (Marshal.PtrToStringUni(item.Tooltip) ?? "").Trim();
                var name = DisplayName(path, tip);
                if (name.Length == 0) return;
                var bitmap = Imaging.CreateBitmapSourceFromHIcon(item.Icon, Int32Rect.Empty,
                    BitmapSizeOptions.FromWidthAndHeight(32, 32));
                bitmap.Freeze();
                lock (Entries) Entries[(item.Window, item.Id, item.Guid)] = new(name, tip, path, bitmap);
            }
            catch (Exception) { /* The icon can disappear during enumeration. */ }
        }
    }

    internal static string DisplayName(string path, string tip)
    {
        var file = Path.GetFileNameWithoutExtension(path);
        if (tip.Length != 0 && (file.Length == 0 || file.Equals("AutoHotkey64", StringComparison.OrdinalIgnoreCase) ||
            file.Equals("AutoHotkey", StringComparison.OrdinalIgnoreCase)))
            return tip.Split(['\r', '\n'], 2)[0].Trim();
        return file;
    }

    // Explorer's own system icons duplicate Graphite's dock controls.
    internal static bool IsExplorerIcon(string path) =>
        Path.GetFileNameWithoutExtension(path).Equals("explorer", StringComparison.OrdinalIgnoreCase);

    internal enum Source { Live, Running, Saved }

    internal static (TrayEntry[] Entries, Source Origin) Read()
    {
        object? shell = null;
        try
        {
            var type = Type.GetTypeFromCLSID(new Guid("25DEAD04-1EAC-4911-9E3A-AD0A4AB560FD"), true)!;
            shell = Activator.CreateInstance(type);
            if (shell is ITrayNotify tray)
            {
                var snapshot = new Snapshot();
                tray.RegisterCallback(snapshot, out var cookie);
                try
                {
                    lock (snapshot.Entries)
                        if (snapshot.Entries.Count > 0) return (Sort(snapshot.Entries.Values), Source.Live);
                }
                finally { tray.UnregisterCallback(cookie); }
            }
        }
        catch (Exception) { /* Explorer versions without this interface use the read-only fallback. */ }
        finally { if (shell != null && Marshal.IsComObject(shell)) Marshal.ReleaseComObject(shell); }
        var active = Sort(Registrations(runningOnly: true));
        return active.Length > 0 ? (active, Source.Running) : (Sort(Registrations(runningOnly: false)), Source.Saved);
    }

    private static TrayEntry[] Sort(IEnumerable<TrayEntry> entries) =>
        entries.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(x => x.Tip).ToArray();

    // NotifyIconSettings also holds historical registrations. Prefer running
    // programs. If the process list is unavailable, label the list as saved.
    private static IEnumerable<TrayEntry> Registrations(bool runningOnly)
    {
        using var root = Registry.CurrentUser.OpenSubKey(@"Control Panel\NotifyIconSettings");
        if (root is null) yield break;
        var running = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var process in runningOnly ? Process.GetProcesses() : Array.Empty<Process>())
        {
            using (process)
            {
                try { running.Add(process.ProcessName); }
                catch (InvalidOperationException) { }
            }
        }
        var seen = new HashSet<(string Path, string Tip)>();
        foreach (string id in root.GetSubKeyNames())
        {
            using var key = root.OpenSubKey(id);
            if (key?.GetValue("ExecutablePath") is not string path ||
                IsExplorerIcon(path) ||
                (runningOnly && !running.Contains(Path.GetFileNameWithoutExtension(path)))) continue;
            var tip = (key.GetValue("InitialTooltip") as string ?? "").Trim();
            if (!seen.Add((path, tip))) continue;
            BitmapSource? image = null;
            if (key.GetValue("IconSnapshot") is byte[] { Length: > 0 and < 1048576 } bytes)
            {
                try
                {
                    using var stream = new MemoryStream(bytes);
                    image = BitmapFrame.Create(stream, BitmapCreateOptions.IgnoreImageCache, BitmapCacheOption.OnLoad);
                    image.Freeze();
                }
                catch (Exception) { image = null; }
            }
            yield return new(DisplayName(path, tip), tip, path, image);
        }
    }
}

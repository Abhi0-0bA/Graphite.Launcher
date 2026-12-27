// Publisher: Abhiraj Singh
using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace GraphiteLauncher.Services;

// Read the shell's per-window AppUserModelID and normal registered-app icons.
// No taskbar visibility, registry modifications, or undocumented tray calls.
internal static partial class ShellAppIdentity
{
    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey
    {
        public Guid Format;
        public uint Id;
    }

    // Both supported architectures have a 24-byte PROPVARIANT.
    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct PropVariant
    {
        [FieldOffset(0)] public ushort Type;
        [FieldOffset(8)] public nint Value;
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int GetAt(uint index, out PropertyKey key);
        [PreserveSig] int GetValue(in PropertyKey key, out PropVariant value);
    }

    [DllImport("shell32.dll", ExactSpelling = true)]
    private static extern int SHGetPropertyStoreForWindow(nint window, in Guid iid,
        [MarshalAs(UnmanagedType.Interface)] out IPropertyStore? store);

    [LibraryImport("ole32.dll")]
    private static partial int PropVariantClear(ref PropVariant value);

    internal static string WindowId(nint window)
    {
        IPropertyStore? store = null;
        PropVariant value = default;
        try
        {
            var iid = typeof(IPropertyStore).GUID;
            var key = new PropertyKey { Format = new("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), Id = 5 };
            if (SHGetPropertyStoreForWindow(window, in iid, out store) < 0 || store is null ||
                store.GetValue(in key, out value) < 0 || value.Type != 31) return "";
            return Marshal.PtrToStringUni(value.Value) ?? "";
        }
        finally
        {
            _ = PropVariantClear(ref value);
            if (store != null) Marshal.ReleaseComObject(store);
        }
    }

    // App IDs are not command lines. The shell parses only a child of AppsFolder.
    internal static bool IsSafeId(string id) =>
        id.Length is > 0 and <= 512 && id.IndexOfAny(['\\', '/', ':', '"', '\r', '\n', '\0']) < 0;

    private static nint ParseRegistered(string id)
    {
        if (!IsSafeId(id)) return 0;
        var result = SHParseDisplayName("shell:AppsFolder\\" + id, 0, out var pidl, 0, out _);
        if (result >= 0) return pidl;
        if (pidl != 0) Marshal.FreeCoTaskMem(pidl);
        return 0;
    }

    internal static bool IsRegistered(string id)
    {
        var pidl = ParseRegistered(id);
        if (pidl == 0) return false;
        Marshal.FreeCoTaskMem(pidl);
        return true;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct FileInfo
    {
        public nint Icon;
        public int Index;
        public uint Attributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string DisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string TypeName;
    }

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SHParseDisplayName(string name, nint binding, out nint pidl, uint mask, out uint attributes);

    [DllImport("shell32.dll", EntryPoint = "SHGetFileInfoW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern nint FileIcon(nint pidl, uint attributes, out FileInfo info, uint size, uint flags);

    [DllImport("shell32.dll", EntryPoint = "SHGetFileInfoW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern nint FileIcon(string path, uint attributes, out FileInfo info, uint size, uint flags);

    [LibraryImport("user32.dll")] private static partial int DestroyIcon(nint icon);

    internal static BitmapSource? RegisteredIcon(string id)
    {
        var pidl = ParseRegistered(id);
        if (pidl == 0) return null;
        try
        {
            _ = FileIcon(pidl, 0, out var info, (uint)Marshal.SizeOf<FileInfo>(), 0x100 | 0x8);
            return Bitmap(info.Icon);
        }
        finally { Marshal.FreeCoTaskMem(pidl); }
    }

    internal static BitmapSource? ExecutableIcon(string path)
    {
        if (!System.IO.File.Exists(path)) return null;
        _ = FileIcon(path, 0, out var info, (uint)Marshal.SizeOf<FileInfo>(), 0x100);
        return Bitmap(info.Icon);
    }

    private static BitmapSource? Bitmap(nint icon)
    {
        if (icon == 0) return null;
        try
        {
            var bitmap = Imaging.CreateBitmapSourceFromHIcon(icon, Int32Rect.Empty,
                BitmapSizeOptions.FromWidthAndHeight(96, 96));
            bitmap.Freeze();
            return bitmap;
        }
        finally { _ = DestroyIcon(icon); }
    }
}

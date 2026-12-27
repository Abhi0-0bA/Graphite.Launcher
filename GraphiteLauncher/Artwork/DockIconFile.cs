// Publisher: Abhiraj Singh
using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Windows.Media.Imaging;
using Microsoft.CommandPalette.Extensions.Toolkit;
using Windows.Storage;

namespace GraphiteLauncher.Artwork;

// The compact Dock can ignore IIconData.Data. Supply a real absolute path in
// IIconData.Icon, as we do for the original Terminal and Files icons.
internal static class DockIconFile
{
    private sealed record CachedPath(string Path);
    private static readonly ConditionalWeakTable<BitmapSource, CachedPath> Paths = new();
    private static readonly Lazy<string> Folder = new(() =>
    {
        string root;
        try { root = ApplicationData.Current.LocalCacheFolder.Path; }
        catch (InvalidOperationException) { root = Path.Combine(Path.GetTempPath(), "GraphiteLauncher"); }
        catch (System.Runtime.InteropServices.COMException) { root = Path.Combine(Path.GetTempPath(), "GraphiteLauncher"); }
        return Path.Combine(root, "DockIcons");
    });

    internal static IconInfo Create(BitmapSource bitmap, string fallback = "\uE756")
    {
        try
        {
            if (Paths.TryGetValue(bitmap, out var cached) && File.Exists(cached.Path))
                return new IconInfo(cached.Path);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var buffer = new MemoryStream();
            encoder.Save(buffer);
            var png = buffer.GetBuffer().AsSpan(0, checked((int)buffer.Length));
            var key = Convert.ToHexString(SHA256.HashData(png));
            var path = Path.Combine(Folder.Value, key + ".ico");
            if (!File.Exists(path)) WriteIcon(path, bitmap, png);
            if (bitmap.IsFrozen) _ = Paths.GetValue(bitmap, _ => new CachedPath(path));
            return new IconInfo(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or
            System.Runtime.InteropServices.COMException or NotSupportedException or InvalidOperationException)
        {
            return new IconInfo(fallback);
        }
    }

    // A single PNG-compressed image in a Windows ICO. Use content-based names
    // so a changed clock, mute state or app logo cannot hit an old host cache.
    private static void WriteIcon(string path, BitmapSource bitmap, ReadOnlySpan<byte> png)
    {
        Directory.CreateDirectory(Folder.Value);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var writer = new BinaryWriter(File.Open(temp, FileMode.CreateNew, FileAccess.Write)))
            {
                writer.Write((ushort)0);
                writer.Write((ushort)1); // icon
                writer.Write((ushort)1); // one directory entry
                // ICO stores 256-pixel dimensions as zero in its one-byte directory fields.
                writer.Write(bitmap.PixelWidth == 256 ? (byte)0 : checked((byte)bitmap.PixelWidth));
                writer.Write(bitmap.PixelHeight == 256 ? (byte)0 : checked((byte)bitmap.PixelHeight));
                writer.Write((ushort)0); // palette count and reserved byte
                writer.Write((ushort)1); // planes
                writer.Write((ushort)32);
                writer.Write(png.Length);
                writer.Write(22); // 6-byte header + 16-byte directory entry
                writer.Write(png);
            }
            try { File.Move(temp, path); }
            catch (IOException) when (File.Exists(path)) { /* Another request published this image. */ }
        }
        finally { File.Delete(temp); }
    }
}

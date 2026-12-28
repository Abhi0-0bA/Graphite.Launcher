// Publisher: Abhiraj Singh
using System;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ManagedShell.WindowsTray;

namespace GraphiteLauncher.Services;

// Experimental, lazily started on the shared UI STA. When enabled in settings,
// the receiver survives flyout dismissal to avoid repeated shell initialization.
internal sealed partial class ManagedTraySession : IDisposable
{
    private readonly TrayService _service = new();
    private readonly NotificationArea _area;
    private readonly ConditionalWeakTable<BitmapSource, BitmapSource> _monochrome = new();
    private readonly ConditionalWeakTable<BitmapSource, BitmapSource> _white = new();
    private bool _disposed;

    internal ManagedTraySession()
    {
        _area = new NotificationArea([], _service, new ExplorerTrayService());
        try
        {
            _area.Initialize();
            if (_area.IsFailed || _area.Handle == 0)
                throw new InvalidOperationException("ManagedShell could not initialize its tray.");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    internal TrayEntry[] Read(bool originalColors) => _area.TrayIcons
        .Where(x => !x.IsHidden && x.Icon != null && x.HWnd != 0 && IsWindow(x.HWnd) != 0 &&
            !TrayCatalog.IsExplorerIcon(x.Path ?? ""))
        .Select(x => new TrayEntry(TrayCatalog.DisplayName(x.Path ?? "", x.Title ?? ""),
            x.Title ?? "", x.Path ?? "", originalColors || x.Icon is not BitmapSource bitmap
                ? x.Icon : Artwork.GraphiteIcons.Coloured ? _white.GetValue(bitmap, WhiteIcon) : _monochrome.GetValue(bitmap, Grayscale), Key(x)))
        .OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(x => x.Tip).ToArray();

    private static string Key(NotifyIcon icon) => $"{icon.HWnd}:{icon.UID}:{icon.GUID:D}";

    internal bool Activate(Models.LauncherEntry entry)
    {
        if (_disposed) return false;
        var target = Environment.ExpandEnvironmentVariables(entry.Target);
        var matches = _area.TrayIcons.Where(x => !x.IsHidden && x.HWnd != 0 &&
            (entry.Kind == "path" ? string.Equals(x.Path, target, StringComparison.OrdinalIgnoreCase)
             : WindowFocus.MatchesWindow(x.HWnd, entry))).Take(2).ToArray();
        if (matches.Length != 1) return false;
        return Invoke(new TrayEntry(entry.Name, "", matches[0].Path ?? "", matches[0].Icon, Key(matches[0])), false);
    }

    internal bool Invoke(TrayEntry entry, bool menu)
    {
        if (_disposed || entry.LiveId is null) return false;
        var icon = _area.TrayIcons.FirstOrDefault(x => Key(x) == entry.LiveId && !x.IsHidden);
        if (icon is null || icon.HWnd == 0 || IsWindow(icon.HWnd) == 0 || icon.CallbackMessage == 0 ||
            GetCursorPos(out var point) == 0) return false;

        // Use ManagedShell's native notification callback, not Explorer UI Automation.
        var mouse = unchecked((uint)((point.X & 0xffff) | ((point.Y & 0xffff) << 16)));
        var button = menu ? MouseButton.Right : MouseButton.Left;
        icon.Placement = new ManagedShell.Interop.NativeMethods.Rect(point.X, point.Y, point.X + 1, point.Y + 1);
        int doubleClickTime = (int)GetDoubleClickTime();
        icon.IconMouseDown(button, mouse, doubleClickTime);
        icon.IconMouseUp(button, mouse, doubleClickTime);
        return true; // Callback sent, not a guarantee that the app opened a menu/window.
    }

    internal static BitmapSource Grayscale(BitmapSource source) => Tint(source, false);
    internal static BitmapSource WhiteIcon(BitmapSource source) => Tint(source, true);

    private static BitmapSource Tint(BitmapSource source, bool white)
    {
        var converted = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        int stride = checked(converted.PixelWidth * 4);
        byte[] pixels = new byte[checked(stride * converted.PixelHeight)];
        converted.CopyPixels(pixels, stride, 0);
        for (int i = 0; i < pixels.Length; i += 4)
        {
            byte gray = (byte)((pixels[i] * 11 + pixels[i + 1] * 59 + pixels[i + 2] * 30) / 100);
            // Keep interior detail on opaque tiles by mapping brightness to opacity.
            if (white) pixels[i + 3] = (byte)(pixels[i + 3] * (96 + gray * 159 / 255) / 255);
            pixels[i] = pixels[i + 1] = pixels[i + 2] = white ? (byte)255 : gray;
        }
        var image = BitmapSource.Create(converted.PixelWidth, converted.PixelHeight,
            converted.DpiX, converted.DpiY, PixelFormats.Bgra32, null, pixels, stride);
        image.Freeze();
        return image;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        // NotificationArea skips disposal after a failed initialization; clean up its owned tray window.
        if (_area.IsFailed) _service.Dispose();
        else _area.Dispose();
    }

    [StructLayout(LayoutKind.Sequential)] private struct PointPx { internal int X, Y; }
    [LibraryImport("user32")] private static partial int GetCursorPos(out PointPx point);
    [LibraryImport("user32")] private static partial int IsWindow(nint hwnd);
    [LibraryImport("user32")] private static partial uint GetDoubleClickTime();
}

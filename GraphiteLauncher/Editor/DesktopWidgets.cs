// Publisher: Abhiraj Singh
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using GraphiteLauncher.Bands;
using GraphiteLauncher.Models;
using GraphiteLauncher.Services;

namespace GraphiteLauncher.Editor;

// A child HWND of Explorer's desktop view, never an independent topmost window.
// If Explorer is unavailable, wait for the desktop instead of overlaying apps.
internal static partial class DesktopWidgets
{
    private static readonly List<DesktopTile> Tiles = [];
    private static readonly DispatcherTimer Watch = new(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(4) };
    private static Action<nint>? _build;
    private static nint _parent;

    static DesktopWidgets() => Watch.Tick += (_, _) => EnsureDesktop();

    internal static void Apply(ConfigurationStore store, IReadOnlyList<LauncherEntry> entries, MediaBand media)
    {
        Stop();
        var options = store.Widgets;
        if (!options.Media && !options.Game && !options.Cluster) return;
        _build = parent =>
        {
            void Add(string id, string caption, int size, Func<DesktopTile, UIElement> body)
            {
                var tile = new DesktopTile(id, Path.GetDirectoryName(store.FilePath)!, parent);
                Tiles.Add(tile);
                tile.Attach(caption, body(tile), size, Tiles.Count - 1);
            }
            if (options.Media) Add("media", "Now playing", options.MediaSize, t => t.Player(media, options.Visualizer));
            if (options.Game) Add("pairs", "Find the pairs", options.GameSize, t => t.Game());
            if (options.Cluster) Add("cluster", "Applications", options.ClusterSize,
                _ => DesktopTile.Apps(store, entries.Where(x => options.Shortcuts?.Contains(x.Id) ?? true)));
        };
        EnsureDesktop();
        Watch.Start();
    }

    private static void EnsureDesktop()
    {
        if (_build == null) return;
        if (_parent != 0 && IsWindow(_parent) != 0 && Tiles.All(t => t.Alive)) return;
        Clear();
        var shell = GetShellWindow();
        if (shell == 0) return;
        GetWindowThreadProcessId(shell, out var owner);
        nint root = 0;
        while ((root = FindWindowExW(0, root, null, null)) != 0)
        {
            GetWindowThreadProcessId(root, out var pid);
            if (owner != pid) continue;
            var view = FindWindowExW(root, 0, "SHELLDLL_DefView", null);
            if (view == 0 || FindWindowExW(view, 0, "SysListView32", "FolderView") == 0) continue;
            try { _parent = view; _build(view); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); Clear(); }
            return;
        }
    }

    private static void Clear()
    {
        foreach (var tile in Tiles) tile.Dispose();
        Tiles.Clear();
        _parent = 0;
    }

    internal static void Stop() { Watch.Stop(); _build = null; Clear(); }

    [LibraryImport("user32")] private static partial nint GetShellWindow();
    [LibraryImport("user32")] private static partial uint GetWindowThreadProcessId(nint window, out uint pid);
    [LibraryImport("user32", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint FindWindowExW(nint parent, nint after, string? name, string? title);
    [LibraryImport("user32")] internal static partial int IsWindow(nint window);
}

internal sealed partial class DesktopTile(string id, string folder, nint parent) : IDisposable
{
    private HwndSource? _source;
    private readonly DispatcherTimer _tick = new(DispatcherPriority.Background);
    private readonly AudioEndpoint.OutputMeter _meter = new();
    private string PositionFile => Path.Combine(folder, "widget-" + id + ".position");
    private int _x, _y, _width, _height;
    internal bool Alive => _source is { IsDisposed: false } && DesktopWidgets.IsWindow(_source.Handle) != 0;

    internal void Attach(string caption, UIElement body, int scale, int index)
    {
        var header = new TextBlock { Text = caption, FontSize = 13, FontWeight = FontWeights.SemiBold,
            Foreground = Brushes.LightGray, Padding = new Thickness(0, 0, 0, 10), Cursor = Cursors.SizeAll };
        var content = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        content.Children.Add(header);
        content.Children.Add(body);
        var surface = new Border { Padding = new Thickness(16), Child = content, Width = 276, Height = 184,
            LayoutTransform = new ScaleTransform(scale / 100d, scale / 100d) };
        TextElement.SetForeground(surface, Brushes.White);
        FlyoutAppearance.Style(surface);
        var parameters = new HwndSourceParameters("Graphite " + caption)
        {
            ParentWindow = parent, WindowStyle = 0x40000000 | 0x04000000 | 0x02000000,
            ExtendedWindowStyle = 0x08000000, Width = 1, Height = 1, UsesPerPixelTransparency = true,
        };
        _source = new HwndSource(parameters) { RootVisual = surface };
        var dpi = _source.CompositionTarget.TransformToDevice;
        _width = (int)Math.Ceiling(276 * scale / 100d * dpi.M11);
        _height = (int)Math.Ceiling(184 * scale / 100d * dpi.M22);
        var work = System.Windows.Forms.Screen.PrimaryScreen!.WorkingArea;
        var origin = new Pixel { X = work.Right, Y = work.Top };
        ScreenToClient(parent, ref origin);
        _x = origin.X - 28 - _width;
        _y = origin.Y + 56 + index * (int)(200 * dpi.M22);
        try
        {
            if (File.Exists(PositionFile) && File.ReadAllText(PositionFile).Split(',') is [var left, var top] &&
                int.TryParse(left, out int x) && int.TryParse(top, out int y)) { _x = x; _y = y; }
        }
        catch (Exception) { }
        Place();
        Pixel offset = default;
        header.MouseLeftButtonDown += (_, _) =>
        {
            if (GetCursorPos(out offset) == 0) return;
            offset.X -= _x; offset.Y -= _y;
            header.CaptureMouse();
        };
        header.MouseMove += (_, _) =>
        {
            if (!header.IsMouseCaptured || GetCursorPos(out var at) == 0) return;
            _x = at.X - offset.X; _y = at.Y - offset.Y;
            Place();
        };
        header.MouseLeftButtonUp += (_, _) =>
        {
            header.ReleaseMouseCapture();
            try { File.WriteAllText(PositionFile, $"{_x},{_y}"); } catch (Exception) { }
        };
    }

    private void Place()
    {
        if (!Alive || GetClientRect(parent, out var bounds) == 0) return;
        _x = Math.Clamp(_x, 0, Math.Max(0, bounds.Right - _width));
        _y = Math.Clamp(_y, 0, Math.Max(0, bounds.Bottom - _height));
        _ = SetWindowPos(_source!.Handle, 0, _x, _y, _width, _height, 0x0050);
    }

    public void Dispose()
    {
        _tick.Stop();
        _meter.Dispose();
        if (_source is { IsDisposed: false }) _source.Dispose();
    }

    [StructLayout(LayoutKind.Sequential)] private struct Pixel { internal int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct Bounds { internal int Left, Top, Right, Bottom; }
    [LibraryImport("user32")] private static partial int GetCursorPos(out Pixel point);
    [LibraryImport("user32")] private static partial int ScreenToClient(nint hwnd, ref Pixel point);
    [LibraryImport("user32")] private static partial int GetClientRect(nint hwnd, out Bounds bounds);
    [LibraryImport("user32")] private static partial int SetWindowPos(nint hwnd, nint after, int x, int y, int width, int height, uint flags);
}

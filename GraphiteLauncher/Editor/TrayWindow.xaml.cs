using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using GraphiteLauncher.Bands;
using GraphiteLauncher.Services;

namespace GraphiteLauncher.Editor;

internal sealed partial class TrayWindow : Window
{
    private static TrayWindow? _active;
    private TrayEntry[] _entries = [];
    private bool _busy;
    private int _generation;

    internal TrayWindow()
    {
        InitializeComponent();
        PreviewKeyDown += OnKey;
        ContentRendered += FirstRender;
        Deactivated += (_, _) => { if (!_busy && IsVisible) Close(); };
        Closed += (_, _) => { _generation++; if (_active == this) _active = null; };
    }

    private void FirstRender(object? sender, EventArgs e)
    {
        ContentRendered -= FirstRender;
        Activate();
        Search.Focus();
        Refresh(this, new RoutedEventArgs());
    }

    internal static void Open()
    {
        if (_active != null) { if (!_active._busy) _active.Close(); return; }
        var window = new TrayWindow();
        _active = window;
        window.Position();
        window.Show();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PointPx { internal int X, Y; }
    [StructLayout(LayoutKind.Sequential)]
    private struct Bounds { internal int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo { internal int Size; internal Bounds Screen, Work; internal uint Flags; }
    [LibraryImport("user32")] private static partial int GetCursorPos(out PointPx point);
    [LibraryImport("user32")] private static partial nint MonitorFromPoint(PointPx point, uint flags);
    [LibraryImport("user32", EntryPoint = "GetMonitorInfoW")] private static partial int GetMonitorInfo(nint monitor, ref MonitorInfo info);
    [LibraryImport("user32")] private static partial int SetWindowPos(nint hwnd, nint after, int x, int y, int width, int height, uint flags);
    [LibraryImport("shcore")] private static partial int GetDpiForMonitor(nint monitor, int type, out uint x, out uint y);

    private void Position()
    {
        GetCursorPos(out var cursor);
        var monitor = MonitorFromPoint(cursor, 2);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (GetMonitorInfo(monitor, ref info) == 0) { WindowStartupLocation = WindowStartupLocation.CenterScreen; return; }
        double scale = GetDpiForMonitor(monitor, 0, out var dpi, out _) == 0 ? dpi / 96d : 1;
        var r = info.Work;
        int gap = (int)(10 * scale);
        Width = Math.Min(Width, (r.Right - r.Left - 2 * gap) / scale);
        Height = Math.Min(Height, (r.Bottom - r.Top - 2 * gap) / scale);
        int w = (int)(Width * scale), h = (int)(Height * scale);
        int x = Math.Clamp(cursor.X - w / 2, r.Left + gap, r.Right - w - gap);
        int y = cursor.Y + h + 2 * gap < r.Bottom ? cursor.Y + gap : cursor.Y - h - gap;
        y = Math.Clamp(y, r.Top + gap, r.Bottom - h - gap);
        _ = SetWindowPos(new WindowInteropHelper(this).EnsureHandle(), -1, x, y, w, h, 0x10);
    }

    private async void Refresh(object sender, RoutedEventArgs e)
    {
        int current = ++_generation;
        Status.Text = "Refreshing…";
        try
        {
            var result = await Task.Run(TrayCatalog.Read);
            if (_generation != current) return;
            Display(result.Entries);
            Status.Text = result.Origin switch
            {
                TrayCatalog.Source.Running => "Running apps with saved tray icons",
                TrayCatalog.Source.Saved => "Saved icons only. Some apps may be offline.",
                _ => "Enter to open   ·   Right-click for menu   ·   Esc to close",
            };
        }
        catch (Exception)
        {
            if (_generation != current) return;
            Display([]);
            Status.Text = "Windows could not read the tray. Press F5 to retry.";
        }
    }

    internal void Display(TrayEntry[] entries)
    {
        _entries = entries;
        Filter(this, new RoutedEventArgs());
    }

    private void Filter(object sender, RoutedEventArgs e)
    {
        var query = Search.Text.Trim();
        Hint.Visibility = Search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        var items = _entries.Where(x => x.Matches(query)).ToArray();
        Rows.ItemsSource = items;
        Rows.SelectedIndex = items.Length == 0 ? -1 : 0;
        if (items.Length > 0) Rows.ScrollIntoView(items[0]);
        Empty.Visibility = items.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        Empty.Text = query.Length == 0 ? "No tray icons found. Check that Explorer is running and press F5." : "No matching icons";
        MenuAction.IsEnabled = OpenAction.IsEnabled = items.Length != 0;
    }

    internal void MoveSelection(int delta)
    {
        if (Rows.Items.Count == 0) return;
        Rows.SelectedIndex = Math.Clamp(Rows.SelectedIndex + delta, 0, Rows.Items.Count - 1);
        Rows.ScrollIntoView(Rows.SelectedItem);
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.Escape) Close();
        else if (e.Key == Key.F5) Refresh(sender, e);
        else if (e.Key == Key.Enter && Keyboard.FocusedElement is not Button) Run(false);
        else if (e.Key == Key.Apps || (key == Key.F10 && Keyboard.Modifiers == ModifierKeys.Shift)) Run(true);
        else if (key is Key.Down or Key.Up) MoveSelection(key == Key.Down ? 1 : -1);
        else return;
        e.Handled = true;
    }

    private void OnRow(MouseButtonEventArgs e, bool menu)
    {
        if (e.OriginalSource is not DependencyObject origin ||
            ItemsControl.ContainerFromElement(Rows, origin) is not ListBoxItem row) return;
        Rows.SelectedItem = row.Content;
        e.Handled = true;
        Run(menu);
    }

    private void OpenSelected(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left) OnRow(e, false);
    }
    private void MenuSelected(object sender, MouseButtonEventArgs e) => OnRow(e, true);
    private void Launch(object sender, RoutedEventArgs e) => Run(false);
    private void Context(object sender, RoutedEventArgs e) => Run(true);
    private void Toggle(object sender, RoutedEventArgs e) =>
        Status.Text = TrayMenu.ToggleTaskbar() ? "Taskbar toggled. A pause lasts five minutes." :
        "Start the updated TaskbarHider to use the pause button.";

    private async void Run(bool menu)
    {
        if (_busy || Rows.SelectedItem is not TrayEntry entry) return;
        _generation++;
        _busy = true;
        Hide();
        bool opened;
        try { opened = await Task.Run(() => TrayMenu.Run(entry, menu)); }
        catch (Exception) { opened = false; }
        _busy = false;
        if (opened) { Close(); return; }
        Status.Text = "Windows couldn’t reach this icon. Pause the taskbar hider, then refresh with F5.";
        Show();
        Activate();
        Search.Focus();
    }
}

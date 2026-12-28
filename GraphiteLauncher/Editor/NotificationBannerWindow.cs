// Publisher: Abhiraj Singh
using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using GraphiteLauncher.Artwork;

namespace GraphiteLauncher.Editor;

// A banner can arrive or be restacked under a stationary cursor. Compare
// screen coordinates, not layout-dependent MouseEnter events.
internal sealed class BannerLifetime(int durationMilliseconds)
{
    private Point _last;
    private long _expires;
    private bool _paused;
    internal void Start(Point screen, long now)
    {
        _last = screen;
        _expires = now + durationMilliseconds;
        _paused = false;
    }
    internal bool Expired(Point screen, bool over, long now)
    {
        if (over && screen != _last) _paused = true;
        if (!over && _paused) { _paused = false; _expires = now + durationMilliseconds; }
        _last = screen;
        return !_paused && now >= _expires;
    }
}

internal sealed partial class NotificationBannerWindow : Window
{
    private readonly DispatcherTimer _expiry = new() { Interval = TimeSpan.FromMilliseconds(75) };
    private readonly BannerLifetime _lifetime = new(FlyoutAppearance.Current.BannerSeconds * 1000);
    private bool _leaving;
    internal NotificationBannerWindow(string app, string title, string body, ImageSource? artwork = null)
    {
        Width = 376; UseLayoutRounding = true;
        WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true; Background = Brushes.Transparent;
        Topmost = true; ShowInTaskbar = false; ShowActivated = false;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        var border = new Border { BorderBrush = new SolidColorBrush(Color.FromArgb(48, 255, 255, 255)),
            BorderThickness = new Thickness(1), Padding = new Thickness(15, 13, 11, 14), Cursor = Cursors.Hand };
        FlyoutAppearance.Style(border, banner: true);
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(45) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });
        var icon = new Image { Source = artwork ?? GraphiteIcons.Image("bell"), Width = 32, Height = 32,
            Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 3, 0, 0) };
        grid.Children.Add(icon);
        var text = new StackPanel { Margin = new Thickness(0, 0, 4, 0) };
        text.Children.Add(new TextBlock { Text = app, FontSize = 12, Foreground = Brushes.LightGray, TextTrimming = TextTrimming.CharacterEllipsis });
        void AddLine(string value, bool heading)
        {
            var line = new TextBlock { FontSize = heading ? 15 : 13, FontWeight = heading ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = heading ? Brushes.White : Brushes.Gainsboro, TextWrapping = TextWrapping.Wrap,
                TextTrimming = TextTrimming.CharacterEllipsis, LineHeight = heading ? 21 : 18,
                MaxHeight = heading ? 42 : 72, Margin = new Thickness(0, 3, 0, 0) };
            NotificationArt.Preview(line, value);
            text.Children.Add(line);
        }
        if (title != app || body.Length == 0) AddLine(title, true);
        if (!string.IsNullOrWhiteSpace(body)) AddLine(body, false);
        Grid.SetColumn(text, 1); grid.Children.Add(text);
        var close = new TextBlock { Text = "\u00d7", FontSize = 18, Foreground = Brushes.LightGray, TextAlignment = TextAlignment.Center,
            Background = Brushes.Transparent, VerticalAlignment = VerticalAlignment.Top, ToolTip = "Close banner" };
        close.MouseLeftButtonUp += (_, e) => { e.Handled = true; Dismiss(); };
        Grid.SetColumn(close, 2); grid.Children.Add(close);
        border.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            Dismiss();
            if (Tag is Models.RegisteredApp sender) _ = Services.ForwardedApps.Open(sender, title);
        };
        border.Child = grid; Content = border;
        border.Measure(new Size(Width, double.PositiveInfinity));
        Height = Math.Ceiling(border.DesiredSize.Height);
        SourceInitialized += (_, _) =>
        {
            // A banner never steals focus merely by appearing.
            var handle = new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(handle)?.AddHook(PreventActivation);
            // Exclude only the transient banner from Alt+Tab before its first show.
            var style = GetWindowLongPtrW(handle, -20);
            SetWindowLongPtrW(handle, -20, (style | 0x80) & ~0x40000); // TOOLWINDOW, no APPWINDOW
        };
        PopupMotion.Enter(this, banner: true);
        _expiry.Tick += (_, _) => CheckPointer();
        MouseMove += (_, _) => CheckPointer();
        MouseLeave += (_, _) => CheckPointer();
        Loaded += (_, _) =>
        {
            _lifetime.Start(ScreenPosition(), Environment.TickCount64);
            _expiry.Start();
        };
        Closed += (_, _) => _expiry.Stop();
    }

    [LibraryImport("user32")] internal static partial nint GetWindowLongPtrW(nint hwnd, int index);
    [LibraryImport("user32")] private static partial nint SetWindowLongPtrW(nint hwnd, int index, nint value);

    private static nint PreventActivation(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message != 0x21) return 0;
        handled = true;
        return 3;
    }

    [StructLayout(LayoutKind.Sequential)] private struct CursorPoint { internal int X, Y; }
    [LibraryImport("user32")] private static partial int GetCursorPos(out CursorPoint cursor);
    private Point ScreenPosition() => GetCursorPos(out var point) != 0
        ? new Point(point.X, point.Y) : PointToScreen(Mouse.GetPosition(this));

    private void CheckPointer()
    {
        if (!_expiry.IsEnabled || !IsVisible) return;
        if (_lifetime.Expired(ScreenPosition(), IsMouseOver, Environment.TickCount64)) Dismiss();
    }

    private void Dismiss()
    {
        if (_leaving) return;
        _leaving = true;
        _expiry.Stop();
        PopupMotion.Exit(this, () => { if (IsVisible) Close(); }, banner: true);
    }
}

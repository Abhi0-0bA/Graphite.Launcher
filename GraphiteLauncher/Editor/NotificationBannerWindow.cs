using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using GraphiteLauncher.Artwork;
using GraphiteLauncher.Services;

namespace GraphiteLauncher.Editor;

// Rounded Graphite-styled notification card. It never steals keyboard focus.
internal sealed class NotificationBannerWindow : Window
{
    private readonly DispatcherTimer _expiry = new() { Interval = TimeSpan.FromMilliseconds(200) };
    private long _lastHover;

    internal NotificationBannerWindow(string app, string title, string body, ImageSource? artwork = null)
    {
        Width = 352; UseLayoutRounding = true;
        WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true; Background = Brushes.Transparent;
        Topmost = true; ShowInTaskbar = false; ShowActivated = false;
        var border = new Border { Background = new SolidColorBrush(Color.FromRgb(36, 37, 40)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(77, 79, 84)), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14), Padding = new Thickness(12) };
        FlyoutAppearance.Style(border, banner: true);
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });
        var icon = new Image { Source = artwork ?? GraphiteIcons.Image("bell"), Width = 32, Height = 32, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 8, 0) };
        Grid.SetColumn(icon, 0); grid.Children.Add(icon);
        var text = new StackPanel { Margin = new Thickness(1, 0, 4, 0) };
        text.Children.Add(new TextBlock { Text = app, FontSize = 11, Foreground = Brushes.LightGray, TextTrimming = TextTrimming.CharacterEllipsis });
        text.Children.Add(new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White,
            TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis, MaxHeight = 40, Margin = new Thickness(0, 3, 0, 0) });
        if (!string.IsNullOrWhiteSpace(body)) text.Children.Add(new TextBlock { Text = body, FontSize = 12, Foreground = Brushes.LightGray, TextWrapping = TextWrapping.Wrap,
            TextTrimming = TextTrimming.CharacterEllipsis, MaxHeight = 78, Margin = new Thickness(0, 3, 0, 0) });
        Grid.SetColumn(text, 1); grid.Children.Add(text);
        var close = new TextBlock { Text = "×", FontSize = 19, Foreground = Brushes.LightGray, HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top, Cursor = Cursors.Hand, ToolTip = "Close banner" };
        close.MouseLeftButtonUp += (_, e) => { e.Handled = true; Close(); };
        Grid.SetColumn(close, 2); grid.Children.Add(close);
        border.MouseLeftButtonUp += (_, _) => { Close(); QuickPanelWindow.Open(PanelKind.Notifications); };
        border.Child = grid;
        Content = border;
        border.Measure(new Size(Width, double.PositiveInfinity));
        Height = Math.Ceiling(border.DesiredSize.Height);
        _lastHover = Environment.TickCount64;
        _expiry.Tick += (_, _) =>
        {
            if (IsMouseOver) _lastHover = Environment.TickCount64;
            else if (Environment.TickCount64 - _lastHover >= 5000) Close();
        };
        Loaded += (_, _) => _expiry.Start();
        Closed += (_, _) => _expiry.Stop();
    }
}

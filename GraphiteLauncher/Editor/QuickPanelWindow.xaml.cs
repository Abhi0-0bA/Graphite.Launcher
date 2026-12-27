// Publisher: Abhiraj Singh
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using GraphiteLauncher.Artwork;
using GraphiteLauncher.Bands;
using GraphiteLauncher.Services;

namespace GraphiteLauncher.Editor;

internal sealed partial class QuickPanelWindow : Window
{
    private static QuickPanelWindow? _active;
    private QuickPanelData _data;
    private PanelKind _kind;
    private readonly MediaBand? _media;
    private readonly FlyoutLifetime _lifetime;
    private bool _promptOpen;
    private readonly DispatcherTimer _refresh = new() { Interval = TimeSpan.FromSeconds(3) };
    private readonly DispatcherTimer _quietRefresh = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private readonly string? _quietConfigPath;
    private PanelRow[] _rows = [];
    private PanelRow[] _rendered = [];
    private readonly Dictionary<string, VolumeBar> _bars = [];
    private bool _reading, _acting, _closed;

    internal QuickPanelWindow(PanelKind kind, MediaBand? media = null, string? quietConfigPath = null)
    {
        _kind = kind;
        _media = media;
        _quietConfigPath = quietConfigPath;
        _data = new(kind, media, RequestPassword);
        if (kind == PanelKind.Bluetooth) _refresh.Interval = TimeSpan.FromSeconds(10);
        InitializeComponent();
        FlyoutAppearance.Style((Border)Content);
        if (kind == PanelKind.Battery) { Height = 416; SearchBox.Visibility = Visibility.Collapsed; }
        if (kind == PanelKind.Notifications)
        {
            QuietRow.Visibility = Visibility.Visible;
            RefreshQuietMode();
            _quietRefresh.Tick += (_, _) => RefreshQuietMode();
            Loaded += (_, _) => _quietRefresh.Start();
            Closed += (_, _) => _quietRefresh.Stop();
        }
        Title = Heading.Text = _data.Title;
        Hint.Text = "Search " + _data.Title.ToLowerInvariant();
        HeaderIcon.Source = GraphiteIcons.Image(_data.Glyph);
        Back.Visibility = kind is PanelKind.Mixer or PanelKind.ClockPicker ? Visibility.Visible : Visibility.Collapsed;
        OutputPicker.Visibility = kind == PanelKind.Mixer ? Visibility.Visible : Visibility.Collapsed;
        _lifetime = new(this, () => _promptOpen || OutputPicker.IsDropDownOpen || _bars.Values.Any(b => b.IsMouseCaptureWithin));
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); else if (e.Key == Key.F5) _ = Read(true); };
        Loaded += async (_, _) => { Search.Focus(); await Read(true); if (!_closed) _refresh.Start(); };
        _refresh.Tick += async (_, _) => await Read(false);
        Closed += (_, _) => { _closed = true; _refresh.Stop(); if (_active == this) _active = null; };
    }

    internal static void Open(PanelKind kind, MediaBand? media = null, bool fromBanner = false) =>
        _ = Desktop.Dispatcher.InvokeAsync(() =>
        {
            if (fromBanner && _active is { _kind: PanelKind.Notifications } center && !center._lifetime.Closing)
            {
                center.Search.Clear();
                center.Scroller.ScrollToTop();
                center.Activate();
                _ = center.Read(true);
                return;
            }
            if (!fromBanner && (_active?._kind == kind || (kind == PanelKind.Audio && _active?._kind == PanelKind.Mixer))) { CloseActive(); return; }
            CloseActive();
            TrayWindow.CloseActive();
            var window = new QuickPanelWindow(kind, media);
            _active = window;
            FlyoutLifetime.Position(window);
            window.Show();
        });

    internal static void CloseActive() => _active?.Close();

    private void RefreshQuietMode()
    {
        try { QuietSwitch.IsChecked = NotificationQuietMode.Read(_quietConfigPath).Enabled; }
        catch (Exception) { /* Keep last valid state; a user click reports errors. */ }
    }

    private void QuietClicked(object sender, RoutedEventArgs e)
    {
        try
        {
            NotificationBanners.SetQuietMode(QuietSwitch.IsChecked == true, _quietConfigPath);
            Status.Text = QuietSwitch.IsChecked == true ? "Graphite banners paused." : "Do not disturb disabled.";
        }
        catch (Exception ex) { Status.Text = ex.Message; RefreshQuietMode(); }
    }

    private async Task Read(bool manual)
    {
        if (_closed || _reading || _acting || (!manual && Keyboard.FocusedElement is RichTextBox { Selection.IsEmpty: false })) return;
        _reading = true;
        if (manual) Status.Text = "Refreshing…";
        try
        {
            var rows = await _data.ReadAsync(manual);
            if (_closed) return;
            if (!manual && Keyboard.FocusedElement is RichTextBox { Selection.IsEmpty: false }) return;
            Display(rows);
            if (manual || Status.Text == "Refreshing…") Status.Text = "";
        }
        catch (Exception ex) { if (!_closed) Status.Text = "Windows data unavailable: " + ex.Message; }
        finally { _reading = false; }
    }

    internal void Display(PanelRow[] rows)
    {
        bool changed = !_rendered.Select(Signature).SequenceEqual(rows.Select(Signature));
        _rows = rows;
        if (_kind == PanelKind.Battery && rows.FirstOrDefault()?.Battery is { } power)
            HeaderIcon.Source = GraphiteIcons.Image(GraphiteIcons.BatteryGlyph(power.Percent));
        ClearAll.Visibility = _kind == PanelKind.Notifications && rows.Any(r => r.Action is not null && r.Key.Length > 0)
            ? Visibility.Visible : Visibility.Collapsed;
        if (_kind == PanelKind.Mixer)
        {
            var options = rows.Where(r => r.Section == "Output devices").Select(r => r.Title).Distinct().Prepend("All outputs").Prepend("Default device").ToArray();
            if (OutputPicker.ItemsSource is not string[] old || !old.SequenceEqual(options))
            {
                var previous = OutputPicker.SelectedItem as string;
                OutputPicker.ItemsSource = options;
                OutputPicker.SelectedItem = options.Contains(previous) ? previous : options[0];
            }
        }
        if (changed && !_bars.Values.Any(b => b.IsEditing)) Render(preserveScroll: true);
        else foreach (var row in rows)
            if (row.Volume is not null && _bars.TryGetValue(row.Key, out var bar)) bar.Update(row.Volume);
    }

    private static (string, string, string, string, bool, string, bool, bool, PanelKind?, string?, BatterySnapshot?, ImageSource?) Signature(PanelRow row) =>
        (row.Section, row.Title, row.Detail, row.Glyph, row.Action is not null, row.Key, row.Volume is not null, row.Default, row.Navigate, row.ActionLabel, row.Battery, row.Artwork);
    private void SearchChanged(object sender, TextChangedEventArgs e)
    {
        if (Hint is null || Rows is null) return;
        Hint.Visibility = Search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        Render(preserveScroll: false);
    }

    private void OutputChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Rows is not null && _kind == PanelKind.Mixer) Render(preserveScroll: false);
    }

    private void Render(bool preserveScroll)
    {
        double offset = preserveScroll ? Scroller.VerticalOffset : 0;
        Rows.Children.Clear();
        _bars.Clear();
        _rendered = _rows;
        var query = Search.Text.Trim();
        var output = _kind == PanelKind.Mixer ? OutputPicker.SelectedItem as string : null;
        var defaultOutput = _rows.FirstOrDefault(r => r.Section == "Output devices" && r.Default);
        var visible = _rows.Where(row => (row.Title + " " + row.Detail + " " + row.Section).Contains(query, StringComparison.CurrentCultureIgnoreCase) &&
            (row.Section != "Apps" || row.Volume is null || output is null or "All outputs" ||
                (output == "Default device" ? defaultOutput is not null && row.Key.StartsWith(defaultOutput.Key + "|", StringComparison.Ordinal) : row.Detail == output)));
        string? section = null;
        foreach (var row in visible)
        {
            if (row.Battery is not null) { Rows.Children.Add(new BatterySummaryView(row.Battery)); continue; }
            if (row.Received is not null)
            {
                Rows.Children.Add(NotificationCard(row));
                continue;
            }
            if (section != row.Section)
            {
                section = row.Section;
                Rows.Children.Add(new TextBlock { Text = section, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Brushes.Silver,
                    Margin = new Thickness(13, 15, 10, 6) });
            }
            var lines = new StackPanel();
            lines.Children.Add(new TextBlock { Text = row.Title, FontWeight = FontWeights.Medium, FontSize = 14, LineHeight = 20, TextWrapping = TextWrapping.Wrap });
            if (row.Detail.Length > 0) lines.Children.Add(new TextBlock { Text = row.Detail, FontSize = 12.5, LineHeight = 18,
                TextWrapping = TextWrapping.Wrap, Foreground = Brushes.LightGray, Margin = new Thickness(0, 3, 0, 0) });
            var body = new DockPanel();
            var mark = new Grid { Width = 29, Height = 29, Margin = new Thickness(0, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Center };
            mark.Children.Add(new Image { Source = row.Artwork ?? GraphiteIcons.Image(row.Glyph), Width = 22, Height = 22 });
            if (row.Default)
            {
                var badge = new Border { Width = 13, Height = 13, CornerRadius = new CornerRadius(7),
                    Background = new SolidColorBrush(Color.FromRgb(110, 218, 148)),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(34, 34, 36)), BorderThickness = new Thickness(1.5),
                    HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
                    Child = new Path { Data = Geometry.Parse("M 1,4 L 3.3,6.3 L 7.5,1.8"), Stroke = Brushes.Black,
                        StrokeThickness = 1.25, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
                mark.Children.Add(badge);
            }
            body.Children.Add(mark);
            if (row.Volume is not null)
            {
                var bar = new VolumeBar(row.Volume, row.Title, message => Status.Text = message);
                _bars[row.Key] = bar;
                lines.Children.Add(bar);
            }
            if (row.ActionLabel is not null && row.Action is not null)
            {
                var action = new Button { Content = row.ActionLabel, Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(8, 0, 0, 0) };
                DockPanel.SetDock(action, Dock.Right);
                action.Click += async (_, _) => await Act(row.Action);
                body.Children.Add(action);
            }
            body.Children.Add(lines);
            if (row.ActionLabel is null && (row.Action != null || row.Navigate is not null))
            {
                var button = new Button { Content = body, HorizontalContentAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 1, 0, 1) };
                if (_kind == PanelKind.Bluetooth && row.Section == "Paired devices")
                    button.ToolTip = row.Default ? "Disconnect" : "Connect";
                button.Click += async (_, _) =>
                {
                    var current = _rows.FirstOrDefault(r => Signature(r) == Signature(row));
                    if (current?.Action != null && !await Act(current.Action)) return;
                    if (row.Navigate is PanelKind target) await Navigate(target);
                };
                Rows.Children.Add(button);
            }
            else Rows.Children.Add(new Border { Padding = new Thickness(12, 8, 12, 8), Child = body });
        }
        if (_expandedKey is not null && !_rows.Any(r => r.Key == _expandedKey)) _expandedKey = null;
        if (Rows.Children.Count == 0) Rows.Children.Add(new TextBlock { Text = "No matching items", Margin = new Thickness(12, 20, 12, 10) });
        Scroller.UpdateLayout();
        Scroller.ScrollToVerticalOffset(offset);
    }

    private async Task<bool> Act(Func<Task<string?>> action)
    {
        if (_acting) return false;
        _acting = true;
        Status.Text = "Working…";
        string? result = null;
        try
        {
            while (_reading && !_closed) await Task.Delay(50);
            if (!_closed) result = await action();
        }
        catch (Exception ex) { result = ex.Message; }
        finally { _acting = false; }
        if (_closed) return false;
        await Read(false);
        if (!_closed) Status.Text = result ?? "";
        return result is null && !_closed;
    }

    private async void RefreshClicked(object sender, RoutedEventArgs e) => await Read(true);
    private async void ClearAllClicked(object sender, RoutedEventArgs e) => await Act(QuickPanelData.ClearNotifications);
    private void SettingsClicked(object sender, RoutedEventArgs e) { BandCommand.Open(_data.Settings); Close(); }

    private async void BackClicked(object sender, RoutedEventArgs e) => await Navigate(_kind == PanelKind.ClockPicker ? PanelKind.Clock : PanelKind.Audio);

    private async Task Navigate(PanelKind kind)
    {
        if (_acting) return;
        _acting = true;
        try
        {
            while (_reading && !_closed) await Task.Delay(50);
            if (_closed) return;
            _kind = kind;
            if (kind == PanelKind.Mixer) OutputPicker.SelectedItem = "Default device";
            _data = new(kind, _media, RequestPassword);
            Title = Heading.Text = _data.Title;
            Hint.Text = "Search " + _data.Title.ToLowerInvariant();
            HeaderIcon.Source = GraphiteIcons.Image(_data.Glyph);
            Back.Visibility = kind is PanelKind.Mixer or PanelKind.ClockPicker ? Visibility.Visible : Visibility.Collapsed;
            OutputPicker.Visibility = kind == PanelKind.Mixer ? Visibility.Visible : Visibility.Collapsed;
            _rows = [];
            Search.Text = "";
            Render(false);
        }
        finally { _acting = false; }
        await Read(true);
    }

    private string? RequestPassword(string ssid)
    {
        if (_closed) return null;
#pragma warning disable WPF0001 // Same opt-in dark WPF theme used by the existing flyouts.
        var prompt = new Window { Owner = this, Title = "Connect to Wi-Fi", Width = 340, SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false, Topmost = true, ThemeMode = ThemeMode.Dark, Background = new SolidColorBrush(Color.FromRgb(36, 37, 40)) };
#pragma warning restore WPF0001
        var panel = new StackPanel { Margin = new Thickness(18) };
        panel.Children.Add(new TextBlock { Text = ssid, FontSize = 16, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Foreground = Brushes.White });
        panel.Children.Add(new TextBlock { Text = "Network password", Margin = new Thickness(0, 13, 0, 6), Foreground = Brushes.LightGray });
        var password = new PasswordBox { Padding = new Thickness(8), MinHeight = 32 };
        System.Windows.Automation.AutomationProperties.SetName(password, "Network password");
        panel.Children.Add(password);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
        var cancel = new Button { Content = "Cancel", IsCancel = true, Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 0, 8, 0) };
        var connect = new Button { Content = "Connect", IsDefault = true, Padding = new Thickness(12, 5, 12, 5) };
        connect.Click += (_, _) => { using var secure = password.SecurePassword; if (secure.Length > 0) prompt.DialogResult = true; };
        actions.Children.Add(cancel); actions.Children.Add(connect); panel.Children.Add(actions);
        prompt.Content = panel;
        prompt.Loaded += (_, _) => password.Focus();
        _promptOpen = true;
        try { return prompt.ShowDialog() == true ? password.Password : null; }
        finally { password.Clear(); _promptOpen = false; }
    }
}

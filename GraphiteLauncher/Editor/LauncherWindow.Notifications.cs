// Publisher: Abhiraj Singh
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GraphiteLauncher.Models;
using GraphiteLauncher.Services;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace GraphiteLauncher.Editor;

internal sealed partial class LauncherWindow
{
    private Dictionary<string, SenderRule> _rules = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, (string Name, long Time)> _recent = new(StringComparer.OrdinalIgnoreCase);
    private long _nextMuteExpiry = long.MaxValue;
    private void RefreshExpiredMutes()
    {
        if (NotificationsPage.IsVisible && DateTimeOffset.UtcNow.UtcTicks >= _nextMuteExpiry)
            RenderSenders();
    }

    private int _limit = 30;
    private string? _expanded;

    private void PreviewTheme()
    {
        var style = CurrentConfiguration().Appearance!;
        ThemePreview.Background = new SolidColorBrush(FlyoutAppearance.SurfaceColor(style, false));
        ThemePreview.CornerRadius = new CornerRadius(style.CornerRadius);
        ThemePreview.Child.SetValue(TextBlock.ForegroundProperty, Brushes.White);
    }

    private async void RequestAccess(object sender, RoutedEventArgs e)
    {
        try
        {
            await UserNotificationListener.Current.RequestAccessAsync();
            RefreshSenders(sender, e);
        }
        catch (Exception ex) { SenderHint.Text = ex.Message; }
    }

    private async void RefreshSenders(object sender, RoutedEventArgs e)
    {
        RenderSenders();
        try
        {
            var listener = UserNotificationListener.Current;
            bool allowed = listener.GetAccessStatus() == UserNotificationListenerAccessStatus.Allowed;
            AccessButton.Visibility = allowed ? Visibility.Collapsed : Visibility.Visible;
            if (!allowed) { SenderHint.Text = "Allow access to include recent Windows senders."; return; }
            var items = await listener.GetNotificationsAsync(NotificationKinds.Toast);
            foreach (var item in items.OrderBy(n => n.CreationTime))
            {
                try
                {
                    var app = NotificationSenders.Identify(item);
                    _recent[app.AppID] = (app.Name, item.CreationTime.UtcTicks);
                }
                catch (Exception) { /* An uninstalled sender may no longer have app info. */ }
            }
            RenderSenders();
        }
        catch (Exception ex) { SenderHint.Text = "Recent senders unavailable. " + ex.Message; }
    }

    private void SenderSearchChanged(object sender, TextChangedEventArgs e) { _limit = 30; RenderSenders(); }
    private void SenderSortChanged(object sender, SelectionChangedEventArgs e) { _limit = 30; RenderSenders(); }
    private void ShowMoreSenders(object sender, RoutedEventArgs e) { _limit += 30; RenderSenders(); }

    private void RenderSenders()
    {
        if (SenderRows is null) return;
        var catalog = new Dictionary<string, (string Name, long Time)>(StringComparer.OrdinalIgnoreCase);
        foreach (var app in _apps)
            if (!string.IsNullOrWhiteSpace(app.AppID)) catalog[app.AppID] = (app.Name, 0);
        foreach (var entry in _rules) catalog[entry.Key] = (entry.Value.Name, 0);
        foreach (var entry in _recent) catalog[entry.Key] = entry.Value;
        var senders = catalog.Where(x => x.Value.Name.Contains(SenderSearch.Text.Trim(), StringComparison.CurrentCultureIgnoreCase))
            .OrderByDescending(x => SenderSort.SelectedIndex == 0 ? x.Value.Time : 0)
            .ThenBy(x => x.Value.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
        _nextMuteExpiry = long.MaxValue;
        SenderRows.Children.Clear();
        SenderHint.Text = senders.Length == 0 ? "No matching apps" : "Search by name. Select an app to change delivery or mute its banners.";
        foreach (var entry in senders.Take(_limit))
            SenderRows.Children.Add(SenderCard(entry.Key, entry.Value.Name));
        MoreSenders.Visibility = senders.Length > _limit ? Visibility.Visible : Visibility.Collapsed;
    }

    internal Border SenderCard(string id, string name)
    {
        var rule = _rules.TryGetValue(id, out var existing) ? existing : new SenderRule(name);
        var content = new StackPanel();
        var header = new DockPanel();
        var enabled = new CheckBox { Style = (Style)FindResource("FeatureSwitch"), IsChecked = rule.Enabled,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12,0,0,0) };
        System.Windows.Automation.AutomationProperties.SetName(enabled, "Notifications from " + name);
        DockPanel.SetDock(enabled, Dock.Right); header.Children.Add(enabled);
        var title = new StackPanel();
        title.Children.Add(new TextBlock { Text = name, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
        var summary = new TextBlock { FontSize = 12, Foreground = Brushes.LightGray, Margin = new Thickness(0,3,0,0) };
        title.Children.Add(summary);
        var open = new Button { Content = title, HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(4), ToolTip = id };
        header.Children.Add(open); content.Children.Add(header);
        var details = new StackPanel { Visibility = _expanded == id ? Visibility.Visible : Visibility.Collapsed, Margin = new Thickness(5,10,0,4) };
        var banner = new CheckBox { Content = "Show pop-up banners", IsChecked = rule.Banner };
        var center = new CheckBox { Content = "Show in Graphite notification center", IsChecked = rule.Center };
        details.Children.Add(banner); details.Children.Add(center);
        var actions = new WrapPanel { Margin = new Thickness(0,5,0,0) };
        details.Children.Add(new TextBlock { Text = "Mute banners", Margin = new Thickness(0,8,0,0), Foreground = Brushes.LightGray });
        details.Children.Add(actions);
        content.Children.Add(details);
        var toggle = new Button { Margin = new Thickness(0,0,6,5), Padding = new Thickness(10,4,10,4) };
        bool Muted() => rule.MutedUntil > DateTimeOffset.UtcNow.UtcTicks;
        void Update()
        {
            details.IsEnabled = rule.Enabled;
            toggle.Content = Muted() ? "Unmute" : "Until I unmute";
            if (Muted()) _nextMuteExpiry = Math.Min(_nextMuteExpiry, rule.MutedUntil);
            var mute = rule.MutedUntil == long.MaxValue ? "Muted until unmuted" :
                rule.MutedUntil > DateTimeOffset.UtcNow.UtcTicks ? "Muted until " + new DateTimeOffset(rule.MutedUntil, TimeSpan.Zero).LocalDateTime.ToString("g", System.Globalization.CultureInfo.CurrentCulture) : "";
            var destinations = rule.Banner ? (rule.Center ? "Banners and center" : "Banners only") : rule.Center ? "Center only" : "No delivery";
            summary.Text = (details.Visibility == Visibility.Visible ? "−  " : "+  ") +
                (!rule.Enabled ? "Off" : destinations + (mute.Length == 0 ? "" : "   ·   " + mute));
        }
        void SaveRule(SenderRule next)
        {
            _rules[id] = rule = next with { Name = name };
            Status.Text = "Unsaved changes";
            Update();
        }
        enabled.Click += (_, _) => SaveRule(rule with { Enabled = enabled.IsChecked == true });
        banner.Click += (_, _) => SaveRule(rule with { Banner = banner.IsChecked == true });
        center.Click += (_, _) => SaveRule(rule with { Center = center.IsChecked == true });
        foreach (var (label, minutes) in new[] { ("15 min",15), ("30 min",30), ("1 hour",60) })
        {
            var button = new Button { Content = label, Margin = new Thickness(0,0,6,5), Padding = new Thickness(10,4,10,4) };
            button.Click += (_, _) => SaveRule(rule with { MutedUntil = SenderRule.Deadline(minutes, DateTimeOffset.UtcNow) });
            actions.Children.Add(button);
        }
        toggle.Click += (_, _) => SaveRule(rule with { MutedUntil = SenderRule.Deadline(Muted() ? 0 : -1, DateTimeOffset.UtcNow) });
        actions.Children.Add(toggle);
        open.Click += (_, _) =>
        {
            bool expand = details.Visibility != Visibility.Visible;
            details.Visibility = expand ? Visibility.Visible : Visibility.Collapsed;
            _expanded = expand ? id : null;
            Update();
        };
        Update();
        return new Border { Background = new SolidColorBrush(Color.FromRgb(42,43,47)), Padding = new Thickness(14,10,16,10),
            CornerRadius = new CornerRadius(10), Margin = new Thickness(0,0,0,5), Child = content };
    }
}

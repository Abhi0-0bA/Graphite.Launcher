using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Threading;
using System.Windows.Media;
using GraphiteLauncher.Editor;
using GraphiteLauncher.Models;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace GraphiteLauncher.Services;

// An opt-in local mirror of newly delivered Windows toasts. It neither removes
// notifications nor changes Windows notification settings or focus assist.
internal static class NotificationBanners
{
    private static string Preference => Path.Combine(Path.GetDirectoryName(GraphiteLauncherCommandsProvider.GetConfigurationPath())!, "notification-banners.enabled");
    private static readonly List<NotificationBannerWindow> Visible = [];
    private static DispatcherTimer? _timer;
    private static bool _reading, _baseline;
    private static int _generation;
    private static HashSet<(uint Id, long Time)> _seen = [];

    internal static bool Enabled => File.Exists(Preference);

    internal static void Sync()
    {
        if (Enabled) Start(); else Stop();
        foreach (var banner in Visible.ToArray())
            if (banner.Tag is RegisteredApp sender && !NotificationSenders.Rule(sender).CanBanner(DateTimeOffset.UtcNow.UtcTicks)) banner.Close();
        try { if (NotificationQuietMode.Read().Enabled) CloseVisible(); }
        catch (Exception) { CloseVisible(); }
    }

    internal static void SetQuietMode(bool enabled, string? configPath = null)
    {
        NotificationQuietMode.Set(enabled, configPath);
        if (enabled && (configPath is null || string.Equals(Path.GetFullPath(configPath),
            Path.GetFullPath(GraphiteLauncherCommandsProvider.GetConfigurationPath()), StringComparison.OrdinalIgnoreCase))) CloseVisible();
    }

    internal static Task<string?> Toggle()
    {
        if (Enabled)
        {
            File.Delete(Preference);
            Stop();
        }
        else
        {
            if (UserNotificationListener.Current.GetAccessStatus() != UserNotificationListenerAccessStatus.Allowed)
                return Task.FromResult<string?>("Allow notification access first.");
            Directory.CreateDirectory(Path.GetDirectoryName(Preference)!);
            File.WriteAllText(Preference, "enabled");
            Start();
        }
        return Task.FromResult<string?>(null);
    }

    internal static void Start()
    {
        if (!Enabled || _timer is not null) return;
        _baseline = false;
        _seen.Clear();
        _generation++;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1200) };
        _timer.Tick += async (_, _) => await Poll();
        _timer.Start();
        _ = Poll();
    }

    internal static void Stop()
    {
        _generation++;
        _timer?.Stop();
        _timer = null;
        _baseline = false;
        CloseVisible();
    }

    private static void CloseVisible()
    {
        foreach (var banner in Visible.ToArray()) banner.Close();
        Visible.Clear();
    }

    private static async Task Poll()
    {
        if (_reading || _timer is null) return;
        _reading = true;
        int generation = _generation;
        try
        {
            if (NotificationQuietMode.Read().Enabled) CloseVisible();
            var listener = UserNotificationListener.Current;
            if (listener.GetAccessStatus() != UserNotificationListenerAccessStatus.Allowed)
            { _baseline = false; _seen.Clear(); return; }
            var current = await listener.GetNotificationsAsync(NotificationKinds.Toast);
            if (_timer is null || generation != _generation) return;
            var fresh = current.Where(n => !_seen.Contains((n.Id, n.CreationTime.UtcTicks)))
                .OrderBy(n => n.CreationTime).ToArray();
            _seen = current.Select(n => (n.Id, n.CreationTime.UtcTicks)).ToHashSet();
            if (!_baseline) { _baseline = true; return; }
            var quiet = NotificationQuietMode.Read();
            if (quiet.Enabled) { CloseVisible(); return; }
            var candidates = new List<(UserNotification Toast, RegisteredApp Sender)>();
            foreach (var notification in fresh.Where(n => quiet.AllowsBanner(n.CreationTime.UtcTicks)))
            {
                try
                {
                    var sender = NotificationSenders.Identify(notification);
                    if (!NotificationSenders.Rule(sender).CanBanner(notification.CreationTime.UtcTicks)) continue;
                    candidates.Add((notification, sender));
                }
                catch (Exception) { /* A toast may expire during enumeration. */ }
            }
            foreach (var (notification, sender) in candidates.TakeLast(3))
            {
                try
                {
                    var lines = notification.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric)?.GetTextElements()
                        .Select(t => t.Text).Where(t => !string.IsNullOrWhiteSpace(t)).ToArray() ?? [];
                    string title = lines.FirstOrDefault() ?? sender.Name;
                    var artwork = await NotificationArtwork.Resolve(notification, sender, title);
                    if (_timer is null || generation != _generation) return;
                    if (!NotificationSenders.Rule(sender).CanBanner(notification.CreationTime.UtcTicks)) continue;
                    Show(sender, title, string.Join(" ", lines.Skip(1)), notification.CreationTime.UtcTicks, artwork);
                }
                catch (Exception) { /* A toast may expire or deny access during enumeration. */ }
            }
        }
        catch (Exception) { _baseline = false; _seen.Clear(); }
        finally { _reading = false; }
    }

    private static void Show(RegisteredApp sender, string title, string body, long creationUtcTicks, ImageSource? artwork)
    {
        if (!NotificationQuietMode.Read().AllowsBanner(creationUtcTicks)) return;
        if (Visible.Count >= 3) Visible[^1].Close();
        var banner = new NotificationBannerWindow(sender.Name, title, body, artwork) { Tag = sender };
        banner.Closed += (_, _) => { Visible.Remove(banner); Arrange(); };
        Visible.Insert(0, banner);
        Arrange();
        banner.Show();
    }

    private static void Arrange()
    {
        var work = System.Windows.SystemParameters.WorkArea;
        double top = work.Top + 42;
        for (int i = 0; i < Visible.Count; i++)
        {
            Visible[i].Left = work.Right - Visible[i].Width - 14;
            Visible[i].Top = top;
            top += Visible[i].Height + 8;
        }
    }
}

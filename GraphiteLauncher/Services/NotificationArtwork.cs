using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GraphiteLauncher.Models;
using Windows.UI.Notifications;

namespace GraphiteLauncher.Services;

// Called on the desktop dispatcher. Cache only successful, frozen app logos;
// no notification text is persisted, and no external images are fetched.
internal static class NotificationArtwork
{
    private static readonly Dictionary<string, ImageSource> Cache = new(StringComparer.OrdinalIgnoreCase);

    internal static async Task<ImageSource?> Resolve(UserNotification toast, RegisteredApp sender, string title)
    {
        // Phone Link labels forwarded WhatsApp messages with the app name. Keep
        // the real sender visible and its delivery rules intact, but use the
        // installed WhatsApp mark when available.
        if (sender.AppID.StartsWith("Microsoft.YourPhone_", StringComparison.OrdinalIgnoreCase) &&
            title.Equals("WhatsApp", StringComparison.OrdinalIgnoreCase))
        {
            const string whatsapp = "5319275A.WhatsAppDesktop_cv1g1gvanyjgm!App";
            if (Cache.TryGetValue(whatsapp, out var forwarded)) return forwarded;
            try
            {
                var installed = ShellAppIdentity.RegisteredIcon(whatsapp);
                if (installed is not null) return Remember(whatsapp, installed);
            }
            catch (Exception) { }
        }

        if (Cache.TryGetValue(sender.AppID, out var cached)) return cached;
        try
        {
            var reference = toast.AppInfo.DisplayInfo.GetLogo(new Windows.Foundation.Size(48, 48));
            using var logo = await reference.OpenReadAsync();
            using var stream = logo.AsStreamForRead();
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.DecodePixelWidth = 48;
            bitmap.StreamSource = stream;
            bitmap.EndInit();
            bitmap.Freeze();
            return Remember(sender.AppID, bitmap);
        }
        catch (Exception)
        {
            try
            {
                var icon = ShellAppIdentity.RegisteredIcon(sender.AppID);
                if (icon is not null) return Remember(sender.AppID, icon);
            }
            catch (Exception) { }
            return null;
        }
    }

    private static ImageSource Remember(string key, ImageSource artwork)
    {
        if (Cache.Count >= 128) Cache.Clear();
        Cache[key] = artwork;
        return artwork;
    }
}

// Publisher: Abhiraj Singh
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GraphiteLauncher.Models;

namespace GraphiteLauncher.Services;

// Only match an explicit app label from a recognised relay. Message text is never
// passed to the shell or interpreted as an executable, argument or URI.
internal sealed record ForwardedApp(string Name, string Icon, string Color, params string[] Aliases)
{
    internal bool Matches(string label) => Name.Equals(label, StringComparison.OrdinalIgnoreCase)
        || Aliases.Contains(label, StringComparer.OrdinalIgnoreCase);
}

internal static class ForwardedApps
{
    internal static readonly ForwardedApp[] Known = [
        new("WhatsApp Business", "whatsapp", "25D366", "com.whatsapp.w4b"),
        new("WhatsApp", "whatsapp", "25D366", "WhatsApp Desktop", "com.whatsapp"),
        new("Facebook Messenger", "messenger", "0084FF", "Messenger", "com.facebook.orca"),
        new("Facebook", "facebook", "1877F2", "Facebook Lite", "com.facebook.katana"),
        new("Instagram", "instagram", "E4405F", "Instagram Lite", "com.instagram.android"),
        new("Gmail", "gmail", "EA4335", "Google Mail", "com.google.android.gm"),
        new("Outlook", "microsoftoutlook", "0078D4", "Microsoft Outlook", "Outlook (new)", "com.microsoft.office.outlook"),
        new("Teams", "microsoftteams", "6869C9", "Microsoft Teams", "com.microsoft.teams"),
        new("LinkedIn", "linkedin", "0A66C2", "com.linkedin.android"),
        new("Google Messages", "googlemessages", "4285F4", "Messages", "com.google.android.apps.messaging"),
        new("Google Chat", "googlechat", "34A853", "com.google.android.apps.dynamite"),
        new("Google Meet", "googlemeet", "00897B", "com.google.android.apps.tachyon"),
        new("Telegram", "telegram", "26A5E4", "Telegram Desktop", "org.telegram.messenger"),
        new("Signal", "signal", "3A76F0", "Signal Private Messenger", "org.thoughtcrime.securesms"),
        new("Discord", "discord", "5865F2", "com.discord"),
        new("Snapchat", "snapchat", "FFFC00", "com.snapchat.android"),
        new("TikTok", "tiktok", "EEEEEE", "com.zhiliaoapp.musically"),
        new("Threads", "threads", "EEEEEE", "com.instagram.barcelona"),
        new("X", "x", "EEEEEE", "Twitter", "com.twitter.android"),
        new("Reddit", "reddit", "FF4500", "com.reddit.frontpage"),
        new("Pinterest", "pinterest", "E60023", "com.pinterest"),
        new("YouTube Music", "youtubemusic", "FF0000", "com.google.android.apps.youtube.music"),
        new("YouTube", "youtube", "FF0000", "com.google.android.youtube"),
        new("Spotify", "spotify", "1DB954", "com.spotify.music"),
        new("Netflix", "netflix", "E50914", "com.netflix.mediaclient"),
        new("Prime Video", "primevideo", "00A8E1", "Amazon Prime Video"),
        new("Twitch", "twitch", "9146FF"),
        new("Apple Music", "applemusic", "FA243C"),
        new("Slack", "slack", "E01E5A", "com.Slack"),
        new("Zoom", "zoom", "2D8CFF", "Zoom Workplace"),
        new("WeChat", "wechat", "07C160"),
        new("LINE", "line", "06C755"),
        new("Viber", "viber", "7360F2"),
        new("Truecaller", "", "0C8BEF"),
        new("Google Calendar", "googlecalendar", "4285F4", "Calendar"),
        new("Google Drive", "googledrive", "4285F4", "Drive"),
        new("Google Maps", "googlemaps", "34A853", "Maps"),
        new("Google Photos", "googlephotos", "4285F4", "Photos"),
        new("Google News", "googlenews", "4285F4"),
        new("Google Play Store", "googleplay", "34A853", "Play Store"),
        new("Google Pay", "googlepay", "4285F4", "GPay"),
        new("Google Chrome", "googlechrome", "4285F4", "Chrome"),
        new("Google", "google", "4285F4"),
        new("Firefox", "firefoxbrowser", "FF7139", "Mozilla Firefox"),
        new("Microsoft Edge", "microsoftedge", "0078D4", "Edge"),
        new("OneDrive", "microsoftonedrive", "0078D4", "Microsoft OneDrive"),
        new("Microsoft Authenticator", "", "0078D4", "Authenticator"),
        new("Microsoft To Do", "", "2876EA", "To Do"),
        new("GitHub", "github", "F2F2F2"),
        new("ChatGPT", "openai", "10A37F", "com.openai.chatgpt"),
        new("Claude", "claude", "D97757"),
        new("Gemini", "googlegemini", "789BF9", "Google Gemini"),
        new("Notion", "notion", "F2F2F2"),
        new("Duolingo", "duolingo", "58CC02"),
        new("Steam", "steam", "58A7DA"),
        new("Xbox", "xbox", "6BBA50"),
        new("PlayStation App", "playstation", "5287EB", "PS App"),
        new("Amazon", "amazon", "FF9900", "Amazon Shopping"),
        new("Flipkart", "flipkart", "3793FF"),
        new("Myntra", "", "EF5681"),
        new("Meesho", "", "F43397"),
        new("Swiggy", "swiggy", "FC8019", "in.swiggy.android"),
        new("Zomato", "zomato", "E23744", "com.application.zomato"),
        new("Blinkit", "", "F8CB46", "Grofers"),
        new("Zepto", "", "BC80FF"),
        new("KFC", "kfc", "F13545", "KFC India", "KFC Australia"),
        new("McDonald's", "mcdonalds", "FFC72C", "McDonalds"),
        new("Domino's", "", "32A0CF", "Domino's Pizza"),
        new("Uber Eats", "ubereats", "06C167", "UberEats"),
        new("Uber", "uber", "F2F2F2"),
        new("Ola", "", "D0DB41", "Ola Cabs"),
        new("Rapido", "", "FFCA24"),
        new("DoorDash", "doordash", "FF3008"),
        new("PhonePe", "phonepe", "A887EF"),
        new("Paytm", "paytm", "00BAF2"),
        new("BHIM", "", "FF8C00"),
        new("CRED", "", "F2F2F2"),
        new("MyJio", "jio", "2973F2"),
        new("Airtel", "airtel", "EE3939", "Airtel Thanks"),
        new("HDFC Bank", "hdfcbank", "5598D5", "HDFC Bank MobileBanking"),
        new("ICICI Bank", "", "F38442", "iMobile Pay", "iMobile"),
        new("YONO SBI", "", "CB6DBC"),
        new("CommBank", "", "FFCC00", "Commonwealth Bank"),
        new("ANZ", "", "359FD5", "ANZ Plus"),
        new("Westpac", "", "E03939"),
        new("NAB", "", "EF4343"),
        new("Wise", "wise", "9FE870"),
        new("PayPal", "paypal", "499AE8"),
        new("Samsung Messages", "samsung", "3399FF"),
        new("Samsung Health", "samsung", "44BB88"),
        new("Samsung Wallet", "samsungpay", "5599FF"),
        new("Gboard", "", "4285F4"),
        new("Android System", "android", "3DDC84"),
        new("Find My Device", "android", "3DDC84", "Find Hub"),
        new("Google Wallet", "", "4285F4"),
        new("Gmail Go", "gmail", "EA4335"),
        new("WhatsApp Beta", "whatsapp", "25D366", "WhatsApp"),
        new("Proton Mail", "protonmail", "9A82FF"),
        new("Bluesky", "bluesky", "329BFF"),
        new("Canva", "canva", "00C4CC"),
        new("Strava", "strava", "FC4C02"),
        new("Weather", "", "47B5F0"),
        new("Phone", "", "37BF72", "Calls"),
        new("Clock", "", "6FA2FF"),
    ];

    internal static bool Relay(RegisteredApp app) =>
        app.AppID.StartsWith("Microsoft.YourPhone_", StringComparison.OrdinalIgnoreCase) ||
        app.AppID.Contains("kdeconnect", StringComparison.OrdinalIgnoreCase) ||
        app.Name.Equals("KDE Connect", StringComparison.OrdinalIgnoreCase) ||
        app.Name.Equals("Phone Link", StringComparison.OrdinalIgnoreCase);

    private static ForwardedApp? Find(string label) =>
        Known.FirstOrDefault(x => x.Name.Equals(label, StringComparison.OrdinalIgnoreCase))
        ?? Known.FirstOrDefault(x => x.Matches(label));

    internal static ForwardedApp? Match(RegisteredApp sender, string title)
    {
        if (!Relay(sender)) return null;
        string label = title.Replace("\u200e", "").Replace("\u200f", "").Trim();
        var exact = Find(label);
        if (exact is not null) return exact;
        foreach (var separator in new[] { " · ", " • ", " — ", " - ", ": ", " (", " | ", " – " })
        {
            int split = label.IndexOf(separator, StringComparison.Ordinal);
            if (split <= 0) continue;
            var prefix = label[..split].Trim();
            var match = Find(prefix);
            if (match is not null) return match;
        }
        return null;
    }

    private static readonly Lazy<Task<IReadOnlyList<RegisteredApp>>> Apps =
        new(() => Task.Run(() => AppDiscovery.Discover()));

    internal static async Task<RegisteredApp?> Installed(ForwardedApp app)
    {
        var apps = await Apps.Value;
        return apps.FirstOrDefault(x => x.Name.Equals(app.Name, StringComparison.OrdinalIgnoreCase))
            ?? apps.FirstOrDefault(x => app.Matches(x.Name));
    }

    internal static async Task Open(RegisteredApp sender, string title)
    {
        try
        {
            if (Match(sender, title) is { } label && await Installed(label) is { } app && Activate(app)) return;
            if (Activate(sender)) return;
        }
        catch (Exception) { /* The registered sender may have been uninstalled. */ }
        System.Windows.MessageBox.Show("Windows could not open " + sender.Name + ".", "Graphite Launcher");
    }

    private static bool Activate(RegisteredApp app)
    {
        if (!ShellAppIdentity.IsSafeId(app.AppID)) return false;
        var entry = new LauncherEntry("notification", app.Name, "appId", app.AppID, "");
        try
        {
            ApplicationLauncher.FocusOrLaunch(entry, WindowFocus.TryFocus, ApplicationLauncher.Launch);
            return true;
        }
        catch (Exception) { return false; }
    }
}

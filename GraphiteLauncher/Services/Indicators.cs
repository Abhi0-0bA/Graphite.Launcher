// Publisher: Abhiraj Singh
using System;

namespace GraphiteLauncher.Services;

internal static class Indicators
{
    internal static string Media(string source, string? title, string? album)
    {
        static bool Has(string? s, string value) => s?.Contains(value, StringComparison.OrdinalIgnoreCase) == true;
        var exe = MediaSource.Executable(source);
        if (exe == "spotify.exe" || Has(source, "open.spotify.com") ||
            title?.EndsWith(" | Spotify", StringComparison.OrdinalIgnoreCase) == true ||
            title?.EndsWith(" - Spotify", StringComparison.OrdinalIgnoreCase) == true) return "spotify";
        if (Has(source, "youtube") || Has(album, "youtube") ||
            title?.EndsWith(" - YouTube", StringComparison.OrdinalIgnoreCase) == true ||
            title?.EndsWith(" - YouTube Music", StringComparison.OrdinalIgnoreCase) == true) return "youtube";
        if (exe == "chrome.exe") return "googlechrome";
        if (exe == "firefox.exe") return "firefox";
        return string.Empty;
    }

    internal static string Device(string description)
    {
        var value = description.ToLowerInvariant();
        if (value.Contains("mouse") || value.Contains("trackball") || value.Contains("mx master")) return "mouse";
        if (value.Contains("keyboard") || value.Contains("mx keys")) return "keyboard";
        if (value.Contains("phone") && !value.Contains("headphone") || value.Contains("android") ||
            value.Contains("pixel ") && !value.Contains("buds") || value.Contains("galaxy s")) return "phone";
        if (value.Contains("head") || value.Contains("audio") || value.Contains("pods") ||
            value.Contains("buds") || value.Contains("ear")) return "headphones";
        return "bluetooth";
    }
}

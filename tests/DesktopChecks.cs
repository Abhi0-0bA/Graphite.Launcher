using System;
using System.IO;
using System.Linq;
using System.Windows.Media.Imaging;
using GraphiteLauncher.Artwork;
using GraphiteLauncher.Bands;
using GraphiteLauncher.Services;

namespace GraphiteLauncher;

// Non-interactive checks. No media keys, app launches, volume changes or live profile writes.
internal static class DesktopChecks
{
    internal static void Run()
    {
        string[] glyphs = ["command", "openai", "spotify", "claude", "youtube", "googlechrome", "firefox",
            "previous", "play", "pause", "next", "volume", "quiet", "muted", "music", "wifi", "bluetooth",
            "phone", "mouse", "keyboard", "headphones", "clock", "bell", "battery", "browser", "app"];
        foreach (var glyph in glyphs)
        {
            var icon = GraphiteIcons.Image(glyph);
            var pixels = new byte[96 * 96 * 4];
            icon.CopyPixels(pixels, 96 * 4, 0);
            if (pixels.All(v => v == 0)) throw new InvalidDataException("Empty " + glyph);
            _ = GraphiteIcons.For("graphite:" + glyph);
        }
        Console.WriteLine($"PASS: {glyphs.Length} icons render and create SDK streams.");
        using var media = new MediaBand();
        using var system = new SystemBand();
        if (media.Band.Items.Length != 5 || system.Band.Items.Length < 5) throw new InvalidDataException("Dock items");
        Console.WriteLine("PASS: Five media items and system band created.");
        if (new AudioEndpoint(true, 80).Glyph != "muted" || new AudioEndpoint(false, 80).Glyph != "volume")
            throw new InvalidDataException("Mute state");
        try { _ = AudioEndpoint.Read(); Console.WriteLine("PASS: Read system audio endpoint."); }
        catch (Exception ex) { Console.WriteLine($"Audio endpoint unavailable: {ex.Message}"); }
        try { Console.WriteLine($"Default browser resolved: {File.Exists(LauncherPresets.BrowserPath())}"); }
        catch (Exception ex) { Console.WriteLine($"Browser unavailable: {ex.Message}"); }
    }
}

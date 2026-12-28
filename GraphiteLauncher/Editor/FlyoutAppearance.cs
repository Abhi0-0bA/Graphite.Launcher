// Publisher: Abhiraj Singh
using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GraphiteLauncher.Models;

namespace GraphiteLauncher.Editor;

internal static class FlyoutAppearance
{
    private static AppearanceSettings _current = new();
    internal static AppearanceSettings Current => Volatile.Read(ref _current);
    internal static void Apply(AppearanceSettings settings) => Volatile.Write(ref _current, settings);
    internal static Color SurfaceColor(AppearanceSettings appearance, bool banner)
    {
        var (r, g, b) = appearance.Surface switch
        {
            "Coloured" => (28, 38, 53), "Charcoal" => (16, 16, 17), "Slate" => (32, 37, 46), _ => (29, 29, 31),
        };
        if (appearance.Surface == "Custom" && appearance.CustomColor is { Length: 7 } hex &&
            int.TryParse(hex.AsSpan(1), System.Globalization.NumberStyles.HexNumber, null, out var rgb))
            (r, g, b) = (rgb >> 16, (rgb >> 8) & 255, rgb & 255);
        // Keep white labels legible even with light custom colors.
        var luminance = 0.2126 * r + 0.7152 * g + 0.0722 * b;
        if (luminance > 100)
            (r, g, b) = ((int)(r * 100 / luminance), (int)(g * 100 / luminance), (int)(b * 100 / luminance));
        return Color.FromArgb((byte)Math.Round((banner ? appearance.BannerOpacity : appearance.MenuOpacity) * 255d / 100),
            (byte)r, (byte)g, (byte)b);
    }
    internal static Brush Background(AppearanceSettings appearance, bool banner = false)
    {
        var color = SurfaceColor(appearance, banner);
        Brush background = appearance.Surface == "Coloured"
            ? new LinearGradientBrush(Color.FromArgb(color.A, 32, 47, 67),
                Color.FromArgb(color.A, 24, 29, 39), new Point(0, 0), new Point(1, 1))
            : new SolidColorBrush(color);
        background.Freeze();
        return background;
    }

    internal static void Style(Border surface, bool banner = false)
    {
        var appearance = Current;
        surface.Background = Background(appearance, banner);
        surface.CornerRadius = new CornerRadius(appearance.CornerRadius);
    }
}

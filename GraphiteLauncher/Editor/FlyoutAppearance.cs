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
            "Charcoal" => (24, 24, 25), "Slate" => (32, 37, 46), _ => (36, 37, 40),
        };
        return Color.FromArgb((byte)Math.Round((banner ? appearance.BannerOpacity : appearance.MenuOpacity) * 255d / 100),
            (byte)r, (byte)g, (byte)b);
    }
    internal static void Style(Border surface, bool banner = false)
    {
        var appearance = Current;
        surface.Background = new SolidColorBrush(SurfaceColor(appearance, banner));
        surface.CornerRadius = new CornerRadius(appearance.CornerRadius);
    }
}

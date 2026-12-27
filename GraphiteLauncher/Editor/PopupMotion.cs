// Publisher: Abhiraj Singh
using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace GraphiteLauncher.Editor;

internal static class PopupMotion
{
    internal static void Enter(Window window, bool banner = false)
    {
        if (!SystemParameters.ClientAreaAnimation) return;
        var root = (FrameworkElement)window.Content;
        var shift = new TranslateTransform();
        root.RenderTransform = shift;
        root.Opacity = 0;
        window.Loaded += AnimateOnce;
        void AnimateOnce(object sender, RoutedEventArgs args)
        {
            window.Loaded -= AnimateOnce;
            root.Opacity = 1;
            root.BeginAnimation(UIElement.OpacityProperty, Ease(0, 1, banner ? 160 : 120));
            shift.BeginAnimation(banner ? TranslateTransform.XProperty : TranslateTransform.YProperty,
                Ease(banner ? 24 : -9, 0, banner ? 220 : 155));
        }
    }

    internal static void Exit(Window window, Action finish)
    {
        if (!SystemParameters.ClientAreaAnimation || !window.IsVisible) { finish(); return; }
        var root = (FrameworkElement)window.Content;
        root.IsHitTestVisible = false;
        var fade = Ease(root.Opacity, 0, 105);
        fade.Completed += (_, _) => finish();
        root.BeginAnimation(UIElement.OpacityProperty, fade);
        if (root.RenderTransform is TranslateTransform shift)
            shift.BeginAnimation(TranslateTransform.YProperty, Ease(shift.Y, -5, 105));
    }

    private static DoubleAnimation Ease(double from, double to, int milliseconds) =>
        new(from, to, TimeSpan.FromMilliseconds(milliseconds))
        { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
}

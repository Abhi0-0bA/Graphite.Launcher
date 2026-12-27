// Publisher: Abhiraj Singh
using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Interop;
using System.Runtime.InteropServices;

namespace GraphiteLauncher.Editor;

internal static partial class PopupMotion
{
    // Time-based WPF clocks request the actual display mode, never a fixed
    // 60 Hz cadence. DWM/WPF may still present fewer frames under load.
    private const int PanelEnter = 160, PanelExit = 110, BannerEnter = 200;
    [StructLayout(LayoutKind.Explicit, Size = 220)]
    private struct DisplayMode
    {
        [FieldOffset(68)] internal ushort Size;
        [FieldOffset(184)] internal uint Frequency;
    }
    [LibraryImport("user32", EntryPoint = "EnumDisplaySettingsW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int EnumDisplaySettings(string device, int mode, ref DisplayMode display);

    private static int? RefreshRate(Window window)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == 0) return null;
        var device = System.Windows.Forms.Screen.FromHandle(hwnd).DeviceName;
        var mode = new DisplayMode { Size = 220 };
        return EnumDisplaySettings(device, -1, ref mode) != 0 && mode.Frequency is >= 24 and <= 1000
            ? (int)mode.Frequency : null;
    }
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
            var hz = RefreshRate(window);
            root.Opacity = 1;
            root.BeginAnimation(UIElement.OpacityProperty, Ease(0, 1, banner ? BannerEnter : PanelEnter, hz, stop: true));
            shift.BeginAnimation(banner ? TranslateTransform.XProperty : TranslateTransform.YProperty,
                Ease(banner ? 20 : -9, 0, banner ? BannerEnter : PanelEnter, hz, stop: true));
        }
    }

    internal static void Exit(Window window, Action finish, bool banner = false)
    {
        if (!SystemParameters.ClientAreaAnimation || !window.IsVisible) { finish(); return; }
        var root = (FrameworkElement)window.Content;
        root.IsHitTestVisible = false;
        var hz = RefreshRate(window);
        var fade = Ease(root.Opacity, 0, PanelExit, hz, exiting: true);
        fade.Completed += (_, _) => finish();
        root.BeginAnimation(UIElement.OpacityProperty, fade);
        if (root.RenderTransform is TranslateTransform shift)
            shift.BeginAnimation(banner ? TranslateTransform.XProperty : TranslateTransform.YProperty,
                Ease(banner ? shift.X : shift.Y, banner ? 14 : -5, PanelExit, hz, exiting: true));
    }

    private static DoubleAnimation Ease(double from, double to, int milliseconds, int? hz, bool exiting = false, bool stop = false)
    {
        var animation = new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(milliseconds))
        { EasingFunction = new CubicEase { EasingMode = exiting ? EasingMode.EaseIn : EasingMode.EaseOut },
          FillBehavior = stop ? FillBehavior.Stop : FillBehavior.HoldEnd };
        Timeline.SetDesiredFrameRate(animation, hz);
        return animation;
    }
}

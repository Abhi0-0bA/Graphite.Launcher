// Publisher: Abhiraj Singh
using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using GraphiteLauncher.Artwork;
using GraphiteLauncher.Bands;
using GraphiteLauncher.Services;

namespace GraphiteLauncher.Editor;

// A small native hover target receives ordinary WPF wheel events. It never
// takes keyboard focus and goes away as soon as the pointer leaves.
internal sealed partial class VolumeSurface : Window
{
    private readonly Image _icon = new() { Width = 18, Height = 18 };
    private readonly MediaBand _media;
    private readonly DispatcherTimer _expiry = new() { Interval = TimeSpan.FromMilliseconds(350) };
    private int _remainder;
    private long _lastChange;

    [LibraryImport("user32")]
    private static partial int SetWindowPos(nint hwnd, nint after, int x, int y, int width, int height, uint flags);

    internal VolumeSurface(MediaBand media)
    {
        _media = media;
        ShowActivated = ShowInTaskbar = Focusable = false;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = Topmost = true;
        Background = Brushes.Transparent;
        Width = Height = 24;
        Content = new Border { CornerRadius = new CornerRadius(5), Child = _icon,
            Background = new SolidColorBrush(Color.FromRgb(48, 49, 52)) };
        MouseWheel += Scroll;
        MouseLeftButtonUp += (_, _) => { Hide(); QuickPanelWindow.Open(PanelKind.Audio, _media); };
        MouseLeave += (_, _) => Hide();
        MouseRightButtonDown += async (_, _) => { await ChangeAsync(true, 0); Hide(); };
        _expiry.Tick += async (_, _) =>
        {
            if (!IsMouseOver || Environment.TickCount64 - _lastChange > 15000) Hide();
            else await ChangeAsync(false, 0);
        };
        IsVisibleChanged += (_, _) => _expiry.IsEnabled = IsVisible;
    }

    internal void Place(Rect area, AudioEndpoint audio)
    {
        if (IsVisible) return;
        _remainder = 0;
        _lastChange = Environment.TickCount64;
        UpdateIcon(audio);
        var handle = new WindowInteropHelper(this).EnsureHandle();
        _ = SetWindowPos(handle, -1, (int)area.Left, (int)area.Top, (int)area.Width, (int)area.Height, 0x10);
        Show();
    }

    private async void Scroll(object sender, MouseWheelEventArgs e)
    {
        e.Handled = true;
        _remainder += e.Delta;
        var steps = _remainder / Mouse.MouseWheelDeltaForOneLine;
        _remainder %= Mouse.MouseWheelDeltaForOneLine;
        if (steps != 0) await ChangeAsync(false, 2 * steps);
    }

    private async Task ChangeAsync(bool toggle, int delta)
    {
        try
        {
            if (toggle || delta != 0) _lastChange = Environment.TickCount64;
            var state = await Task.Run(() => _media.Adjust(toggle, delta));
            UpdateIcon(state);
        }
        catch (Exception) { Hide(); }
    }

    private void UpdateIcon(AudioEndpoint state)
    {
        _icon.Source = GraphiteIcons.Image(state.Glyph);
        _icon.ToolTip = state.Muted ? "Muted" : $"{state.Percent}%";
    }
}


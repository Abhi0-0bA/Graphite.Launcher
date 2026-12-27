// Publisher: Abhiraj Singh
using System;
using System.Collections.Generic;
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
    private readonly Queue<(bool Toggle, int Delta)> _requests = new();
    private bool _draining;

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
        MouseRightButtonDown += (_, _) => { Enqueue(true, 0); Hide(); };
        _expiry.Tick += (_, _) =>
        {
            if (!IsMouseOver || Environment.TickCount64 - _lastChange > 15000) Hide();
            else if (!_draining && _requests.Count == 0) Enqueue(false, 0);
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

    private void Scroll(object sender, MouseWheelEventArgs e)
    {
        e.Handled = true;
        _remainder += e.Delta;
        var steps = _remainder / Mouse.MouseWheelDeltaForOneLine;
        _remainder %= Mouse.MouseWheelDeltaForOneLine;
        if (steps != 0) Enqueue(false, 2 * steps);
    }

    private void Enqueue(bool toggle, int delta)
    {
        if (toggle || delta != 0) _lastChange = Environment.TickCount64;
        _requests.Enqueue((toggle, delta));
        if (!_draining) _ = DrainAsync();
    }

    // One audio request at a time; combine adjacent same-direction wheel
    // events without changing ordering of reversals or mute toggles.
    private async Task DrainAsync()
    {
        _draining = true;
        try
        {
            while (_requests.TryDequeue(out var request))
            {
                var (toggle, delta) = request;
                while (!toggle && delta != 0 && _requests.TryPeek(out var next) && !next.Toggle && Math.Sign(next.Delta) == Math.Sign(delta))
                {
                    _requests.Dequeue();
                    delta = Math.Clamp(delta + next.Delta, -100, 100);
                }
                var amount = delta;
                var state = await Task.Run(() => _media.Adjust(toggle, amount));
                if (IsVisible) UpdateIcon(state);
            }
        }
        catch (Exception) { _requests.Clear(); Hide(); }
        finally { _draining = false; }
    }

    private void UpdateIcon(AudioEndpoint state)
    {
        _icon.Source = GraphiteIcons.Image(state.Glyph);
        _icon.ToolTip = state.Muted ? "Muted" : $"{state.Percent}%";
    }
}


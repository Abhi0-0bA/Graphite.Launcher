// Publisher: Abhiraj Singh
using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using GraphiteLauncher.Artwork;
using GraphiteLauncher.Services;

namespace GraphiteLauncher.Editor;

// Debounce slider writes instead of opening a Core Audio COM endpoint on each
// pixel of a drag. A live refresh never overwrites an in-progress edit.
internal sealed class VolumeBar : DockPanel
{
    private readonly Slider _slider = new() { Minimum = 0, Maximum = 100, TickFrequency = 1,
        IsSnapToTickEnabled = true, IsMoveToPointEnabled = true, VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(7, 0, 8, 0) };
    private readonly TextBlock _percent = new() { Width = 42, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
    private readonly Image _speaker = new() { Width = 17, Height = 17 };
    private readonly DispatcherTimer _debounce = new() { Interval = TimeSpan.FromMilliseconds(40) };
    private readonly Action<string> _error;
    private PanelVolume _volume;
    private bool _updating, _writing;
    private int? _pending;
    private long _lastEdit;
    internal bool IsEditing => _slider.IsMouseCaptureWithin || _writing || _pending.HasValue;

    internal VolumeBar(PanelVolume volume, string label, Action<string> error)
    {
        _volume = volume;
        _error = error;
        Margin = new Thickness(0, 5, 0, 1);
        var mute = new Button { Content = _speaker, ToolTip = "Mute / unmute " + label, Padding = new Thickness(5, 4, 5, 4) };
        System.Windows.Automation.AutomationProperties.SetName(_slider, label + " volume");
        System.Windows.Automation.AutomationProperties.SetName(mute, "Mute or unmute " + label);
        SetDock(mute, Dock.Left); Children.Add(mute);
        SetDock(_percent, Dock.Right); Children.Add(_percent);
        Children.Add(_slider);
        Update(volume);
        _slider.ValueChanged += (_, _) =>
        {
            if (_updating) return;
            _pending = (int)Math.Round(_slider.Value);
            _percent.Text = _pending.Value + "%";
            _lastEdit = Environment.TickCount64;
            // Rate-limit instead of restarting the timer on every movement:
            // audio follows a continuous drag while the last value wins.
            if (!_debounce.IsEnabled && !_writing) _debounce.Start();
        };
        _debounce.Tick += async (_, _) => { _debounce.Stop(); await Flush(); };
        Unloaded += async (_, _) => { _debounce.Stop(); await Flush(); };
        mute.Click += async (_, _) =>
        {
            if (_writing) return;
            await Flush();
            try
            {
                _writing = true;
                await Task.Run(_volume.Toggle);
                _volume = _volume with { Muted = !_volume.Muted };
                UpdateIcon();
                _lastEdit = Environment.TickCount64;
            }
            catch (Exception ex) { _error(ex.Message); }
            finally
            {
                _writing = false;
                if (_pending.HasValue && !_debounce.IsEnabled) _debounce.Start();
            }
        };
    }

    internal void Update(PanelVolume volume)
    {
        if (IsEditing || Environment.TickCount64 - _lastEdit < 650) return;
        _volume = volume;
        _updating = true;
        _slider.Value = volume.Percent;
        _percent.Text = volume.Percent + "%";
        UpdateIcon();
        _updating = false;
    }

    private void UpdateIcon() => _speaker.Source = GraphiteIcons.Image(_volume.Muted ? "muted" : "volume");

    private async Task Flush()
    {
        if (_writing || !_pending.HasValue) return;
        _writing = true;
        try
        {
            while (_pending.HasValue)
            {
                var value = _pending.Value;
                _pending = null;
                await Task.Run(() => _volume.Set(value));
                _volume = _volume with { Percent = value, Muted = value > 0 ? false : _volume.Muted };
                UpdateIcon();
            }
        }
        catch (Exception ex) { _error(ex.Message); }
        finally
        {
            _writing = false; _lastEdit = Environment.TickCount64;
            if (_pending.HasValue && !_debounce.IsEnabled) _debounce.Start();
        }
    }
}

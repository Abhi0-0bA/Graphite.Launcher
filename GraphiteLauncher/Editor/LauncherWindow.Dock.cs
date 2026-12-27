// Publisher: Abhiraj Singh
using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using GraphiteLauncher.Bands;
using GraphiteLauncher.Models;
using GraphiteLauncher.Services;

namespace GraphiteLauncher.Editor;

internal sealed partial class LauncherWindow
{
    private int _previewGeneration;
    private System.Collections.Generic.List<RunningWindow> _windows = [];
    private readonly System.Collections.Generic.Dictionary<string, System.Windows.Media.Imaging.BitmapSource> _appIcons = new();

    private void ClearRunningPreview()
    {
        _previewGeneration++;
        _windows.Clear();
        RunningStrip.Children.Clear();
    }

    private void RunningChanged(object sender, RoutedEventArgs e)
    {
        FeatureChanged(sender, e);
        if (sender == RunningSwitch) RefreshRunning(sender, e);
        else DrawRunningPreview();
    }

    private async void RefreshRunning(object sender, RoutedEventArgs e)
    {
        ClearRunningPreview();
        DrawRunningPreview();
        if (RunningSwitch.IsChecked != true || !IsVisible || RunningTab.IsChecked != true) return;
        int version = _previewGeneration;
        try
        {
            var windows = await Task.Run(WindowFocus.Windows);
            if (version != _previewGeneration) return;
            _windows = windows;
            DrawRunningPreview();
        }
        catch (Exception ex) { if (version == _previewGeneration) Status.Text = ex.Message; }
    }

    private void DrawRunningPreview()
    {
        RunningStrip.Children.Clear();
        if (_tab != 0 || RunningTab.IsChecked != true) return;
        var slots = RunningBand.Merge(_lists[0], _windows);
        foreach (var slot in slots)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 8, 0),
                ToolTip = slot.Window?.Caption ?? slot.Name };
            var icon = slot.Pin?.IconPath ?? "graphite:app";
            var path = slot.Window?.Path ?? slot.Pin?.Target;
            var image = PreviewFor(icon);
            if (icon == "graphite:app" && path != null && path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    if (!_appIcons.TryGetValue(path, out var cached))
                    {
                        var native = ShellAppIdentity.ExecutableIcon(Environment.ExpandEnvironmentVariables(path));
                        if (_appIcons.Count >= 64) _appIcons.Clear();
                        if (native != null) _appIcons[path] = cached = ManagedTraySession.Grayscale(native);
                    }
                    image = cached ?? image;
                }
                catch (Exception) { }
            }
            row.Children.Add(new Image { Source = image, Width = 21, Height = 21 });
            if (RunningLabels.IsChecked == true)
                row.Children.Add(new TextBlock { Text = slot.Name, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(7,0,0,0) });
            RunningStrip.Children.Add(row);
        }
        if (slots.Length == 0) RunningStrip.Children.Add(new TextBlock { Text = "No apps to show" });
    }

    private void ResetBand(object sender, RoutedEventArgs e)
    {
        bool apps = (string)((Button)sender).Tag == "apps";
        if (!Confirm(apps ? "Replace the pinned apps with five shortcuts?" : "Replace the System Band draft with six controls?")) return;
        if (apps)
        {
            _lists[0] = LauncherPresets.Defaults(_apps);
            RunningTab.IsChecked = true;
        }
        else { _lists[2] = [.. ControlPresets.SystemInfo]; SystemTab.IsChecked = true; }
        Status.Text = "Default order restored. Save changes to apply.";
    }

    private void ChooseColor(object sender, RoutedEventArgs e)
    {
        using var picker = new System.Windows.Forms.ColorDialog { FullOpen = true };
        if (picker.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
        CustomColor.Text = $"#{picker.Color.R:X2}{picker.Color.G:X2}{picker.Color.B:X2}";
        AppearanceTone.SelectedValue = "Custom";
        PreviewTheme();
    }

    private void DockTheme(object sender, RoutedEventArgs e)
    {
        try
        {
            var color = FlyoutAppearance.SurfaceColor(CurrentConfiguration().Appearance!, false);
            Clipboard.SetText($"#{color.R:X2}{color.G:X2}{color.B:X2}");
            BandCommand.Open("x-cmdpal://settings/dock-theme");
            Status.Text = "Color copied. Choose Custom color in Dock settings and paste it.";
        }
        catch (Exception ex) { Status.Text = ex.Message; }
    }
}

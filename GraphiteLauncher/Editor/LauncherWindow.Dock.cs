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

    private void ClearRunningPreview()
    {
        WindowChanges.Unsubscribe(UpdateRunningPreview);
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

    private void RefreshRunning(object sender, RoutedEventArgs e)
    {
        ClearRunningPreview();
        DrawRunningPreview();
        if (!IsVisible || RunningTab.IsChecked != true) return;
        WindowChanges.Subscribe(UpdateRunningPreview);
        UpdateRunningPreview();
    }

    private async void UpdateRunningPreview()
    {
        int version = ++_previewGeneration;
        try
        {
            var windows = await Task.Run(WindowFocus.Windows);
            if (version != _previewGeneration) return;
            _windows = windows;
            DrawRunningPreview();
        }
        catch (Exception ex) { if (version == _previewGeneration) Status.Text = ex.Message; }
    }

    private void DrawControlPreview()
    {
        RunningStrip.Children.Clear();
        var layout = PreviewLayout;
        for (var index = 0; index < Entries.Count; index++)
        {
            var entry = Entries[index];
            var image = (Image)PreviewStrip.Children[index];
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center,
                Margin = image.Margin, ToolTip = entry.Name };
            var clock = entry.Target == "system.clock" && entry.IconPath.Length == 0;
            if (!clock || layout.DefaultSize || !layout.Labels)
            {
                var source = clock && !layout.Labels ? Artwork.GraphiteIcons.Render("digital-clock", DateTime.Now) : image.Source;
                row.Children.Add(new Image { Width = image.Width, Height = image.Height, Source = source });
            }
            if (layout.Labels && ControlPresets.ShowsLabel(entry))
            {
                var label = entry.Target switch
                {
                    "system.clock" => DateTime.Now.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture),
                    "system.battery" or "system.devices" => "85%",
                    _ => entry.Name
                };
                row.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(row.Children.Count == 0 ? 0 : 7, 0, 0, 0) });
            }
            RunningStrip.Children.Add(row);
        }
    }

    private void DrawRunningPreview()
    {
        RunningStrip.Children.Clear();
        if (_tab != 0 || RunningTab.IsChecked != true) return;
        var slots = RunningBand.Merge(_lists[0], _windows, RunningSwitch.IsChecked == true);
        var layout = PreviewLayout;
        var gap = layout.DefaultSize ? 10 : 8;
        foreach (var slot in slots)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(gap, 0, gap, 0),
                ToolTip = slot.Window?.Caption ?? slot.Name };
            var image = RunningBand.ArtworkFor(slot, layout.DefaultSize);
            row.Children.Add(new Image { Source = image, Width = layout.PreviewPixels, Height = layout.PreviewPixels });
            if (RunningLabels.IsChecked == true && layout.Labels)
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
            var color = FlyoutAppearance.SurfaceColor(CurrentAppearance(), false);
            Clipboard.SetText($"#{color.R:X2}{color.G:X2}{color.B:X2}");
            BandCommand.Open("x-cmdpal://settings/dock-theme");
            Status.Text = "Color copied. Choose Custom color in Dock settings and paste it.";
        }
        catch (Exception ex) { Status.Text = ex.Message; }
    }
}

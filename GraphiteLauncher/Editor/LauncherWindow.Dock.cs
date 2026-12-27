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

    private void ClearRunningPreview()
    {
        _previewGeneration++;
        RunningRows.ItemsSource = null;
        RunningPreview.Visibility = Visibility.Collapsed;
    }

    private async void RefreshRunning(object sender, RoutedEventArgs e)
    {
        ClearRunningPreview();
        if (!_store.RunningApps || !IsVisible || RunningTab.IsChecked != true) return;
        var version = _previewGeneration;
        RunningPreview.Visibility = Visibility.Visible;
        RunningCount.Text = "Checking open windows…";
        try
        {
            var windows = await Task.Run(WindowFocus.Windows);
            if (version != _previewGeneration) return;
            RunningCount.Text = windows.Count == 1 ? "1 open window" : $"{windows.Count} open windows";
            RunningRows.ItemsSource = windows;
        }
        catch (Exception ex) { if (version == _previewGeneration) RunningCount.Text = ex.Message; }
    }

    private void OpenDockSettings(object sender, RoutedEventArgs e)
    {
        try { BandCommand.Open("x-cmdpal://settings/dock"); }
        catch (Exception ex) { Status.Text = ex.Message; }
    }

    private void ResetBand(object sender, RoutedEventArgs e)
    {
        bool apps = (string)((Button)sender).Tag == "apps";
        if (!Confirm(apps ? "Replace the Main Applications draft with five shortcuts?" : "Replace the System Band draft with six controls?")) return;
        if (apps)
        {
            _lists[0] = LauncherPresets.Defaults(_apps);
            MainTab.IsChecked = true;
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

// Publisher: Abhiraj Singh
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GraphiteLauncher.Models;
using GraphiteLauncher.Services;
using GraphiteLauncher.Bands;

namespace GraphiteLauncher.Editor;

internal sealed partial class LauncherWindow
{
    private readonly CheckBox _musicTile = new(), _levelBars = new(), _gameTile = new(), _clusterTile = new();
    private readonly Slider _musicSize = new(), _gameSize = new(), _clusterSize = new();
    private readonly WrapPanel _shortcuts = new();
    private HashSet<string>? _selected;

    private void LoadExtras(bool running, bool hardware, WidgetSettings settings)
    {
        RunningSwitch.IsChecked = running;
        HardwareSwitch.IsChecked = hardware;
        if (WidgetsPage.Children.Count == 0)
        {
            CustomColor.TextChanged += (_, _) => { if (AppearanceTone.SelectedValue as string == "Custom") PreviewTheme(); };
            WidgetsPage.Children.Add(new TextBlock { Text = "Drag a tile by its heading on the desktop. Save changes to apply.",
                Style = (Style)FindResource("Caption"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 16) });
            AddWidget("Now playing", _musicTile, _musicSize, _levelBars);
            _levelBars.Content = "Show live output level";
            _levelBars.Click += FeatureChanged;
            _levelBars.Foreground = Brushes.White;
            AddWidget("Find the pairs", _gameTile, _gameSize);
            AddWidget("App cluster", _clusterTile, _clusterSize, _shortcuts);
        }
        _musicTile.IsChecked = settings.Media;
        _levelBars.IsChecked = settings.Visualizer;
        _clusterTile.IsChecked = settings.Cluster;
        _gameTile.IsChecked = settings.Game;
        _musicSize.Value = settings.MediaSize;
        _gameSize.Value = settings.GameSize;
        _clusterSize.Value = settings.ClusterSize;
        _selected = settings.Shortcuts?.ToHashSet();
        PopulateShortcuts();
    }

    private void AddWidget(string name, CheckBox enabled, Slider size, UIElement? extra = null)
    {
        var body = new StackPanel();
        var header = new DockPanel();
        enabled.Style = (Style)FindResource("FeatureSwitch");
        System.Windows.Automation.AutomationProperties.SetName(enabled, name);
        enabled.Click += FeatureChanged;
        DockPanel.SetDock(enabled, Dock.Right);
        header.Children.Add(enabled);
        header.Children.Add(new TextBlock { Text = name, FontSize = 16, FontWeight = FontWeights.SemiBold });
        body.Children.Add(header);
        var row = new WrapPanel { Margin = new Thickness(0, 12, 0, 10) };
        size.Minimum = 75;
        size.Maximum = 150;
        size.Width = 140;
        size.TickFrequency = 5;
        size.IsSnapToTickEnabled = true;
        size.VerticalAlignment = VerticalAlignment.Center;
        System.Windows.Automation.AutomationProperties.SetName(size, name + " scale");
        foreach (var (label, scale) in new[] { ("Small", 75), ("Medium", 100), ("Large", 125) })
        {
            var select = new Button { Content = label, Padding = new Thickness(10, 5, 10, 5), Margin = new Thickness(0, 0, 6, 0) };
            select.Click += (_, _) => size.Value = scale;
            row.Children.Add(select);
        }
        var value = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0), Text = "75%" };
        size.ValueChanged += (_, _) => { value.Text = $"{size.Value:0}%"; Status.Text = "Unsaved changes"; };
        row.Children.Add(size);
        row.Children.Add(value);
        body.Children.Add(row);
        if (extra != null) body.Children.Add(extra);
        WidgetsPage.Children.Add(new Border { Style = (Style)FindResource("Surface"), Child = body });
    }

    private void PopulateShortcuts()
    {
        _shortcuts.Children.Clear();
        foreach (var entry in _lists[0])
        {
            var check = new CheckBox { Content = entry.Name, IsChecked = _selected?.Contains(entry.Id) ?? true,
                Foreground = Brushes.White, Margin = new Thickness(0, 8, 16, 4), Tag = entry.Id };
            check.Click += (_, _) =>
            {
                _selected = _shortcuts.Children.OfType<CheckBox>().Where(x => x.IsChecked == true)
                    .Select(x => (string)x.Tag).ToHashSet();
                Status.Text = "Unsaved changes";
            };
            _shortcuts.Children.Add(check);
        }
    }

    private WidgetSettings ReadWidgets() => new(_musicTile.IsChecked == true, _levelBars.IsChecked == true,
        _gameTile.IsChecked == true, _clusterTile.IsChecked == true, (int)_musicSize.Value, (int)_gameSize.Value,
        (int)_clusterSize.Value, _selected?.ToArray());

    private void ResetBand(object sender, RoutedEventArgs e)
    {
        bool apps = (string)((Button)sender).Tag == "apps";
        if (!Confirm(apps ? "Replace the Main Applications draft with five shortcuts?" : "Replace the System Band draft with six controls?")) return;
        if (apps)
        {
            _lists[0] = LauncherPresets.Defaults(_apps);
            _selected = null;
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

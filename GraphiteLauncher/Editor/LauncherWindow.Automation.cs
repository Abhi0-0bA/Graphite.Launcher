// Publisher: Abhiraj Singh
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using GraphiteLauncher.Bands;
using GraphiteLauncher.Models;
using GraphiteLauncher.Services;
using Microsoft.Win32;

namespace GraphiteLauncher.Editor;

internal sealed partial class LauncherWindow
{
    private bool _taskbarEnabled;
    private void LoadAutomation(HotkeySettings settings)
    {
        HotkeySwitch.IsChecked = settings.Enabled;
        UpdateShortcutControls();
        WinKeyPicker.SelectedValue = settings.WinKey;
        WinEPicker.SelectedValue = settings.WinE;
        ManagerPath.Text = settings.CustomPath;
    }

    private HotkeySettings ReadHotkeys() => new(HotkeySwitch.IsChecked == true,
        WinKeyPicker.SelectedValue as string ?? "Palette", WinEPicker.SelectedValue as string ?? "Explorer", ManagerPath.Text);

    private void KeysChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ManagerPicker is null) return;
        ManagerPicker.Visibility = WinEPicker.SelectedValue as string == "Custom" ? Visibility.Visible : Visibility.Collapsed;
        if (IsLoaded) { _shortcutChanged = true; Status.Text = "Unsaved changes"; }
    }

    private bool _shortcutChanged;

    private void UpdateShortcutControls()
    {
        WinKeyPicker.IsEnabled = WinEPicker.IsEnabled = ManagerPicker.IsEnabled = HotkeySwitch.IsChecked == true;
    }

    private void ShortcutSwitchChanged(object sender, RoutedEventArgs e)
    {
        _shortcutChanged = true;
        UpdateShortcutControls();
        RefreshAutomation();
        Status.Text = HotkeySwitch.IsChecked == true ? "Save to enable shortcuts." : "Save to stop shortcuts.";
    }

    private void RefreshAutomation()
    {
        var installed = HotkeyService.Interpreter is not null;
        InstallAhkButton.Visibility = installed ? Visibility.Collapsed : Visibility.Visible;
        MigrateScript.Visibility = File.Exists(DesktopMigration.StartupShortcut) ? Visibility.Visible : Visibility.Collapsed;
        HotkeyStatus.Text = HotkeyService.Error ?? (HotkeyService.Running ? "Graphite shortcut script is running."
            : !_store.Hotkeys.Enabled ? "Graphite shortcut script is off."
            : !installed ? "Install AutoHotkey v2 to use shortcuts."
            : "Graphite shortcut script is stopped.");
        if (DesktopMigration.OriginalWindow() != 0)
            HotkeyStatus.Text += " Original Command Palette.ahk is running separately. Save here to stop it.";
        if (MigrateScript.Visibility == Visibility.Visible) HotkeyStatus.Text += " Retire your old Startup copy to avoid shortcut conflicts.";
    }

    private void CheckAhk(object sender, RoutedEventArgs e)
    {
        if (LauncherSession.Current is not null && HotkeySwitch.IsChecked == true && _store.Hotkeys.Enabled && !HotkeyService.Running)
            HotkeyService.Apply(_store.Hotkeys);
        RefreshAutomation();
    }
    private void InstallAhk(object sender, RoutedEventArgs e)
    {
        try { HotkeyService.Install(); Status.Text = "After setup, select Refresh."; }
        catch (Exception ex) { Status.Text = ex.Message; }
    }

    private void PickManager(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "Applications|*.exe", CheckFileExists = true, Title = "Win + E application" };
        if (dialog.ShowDialog(this) != true) return;
        ManagerPath.Text = dialog.FileName;
        FeatureChanged(sender, e);
    }

    private void NewScript(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(HotkeyService.Scripts);
            var dialog = new SaveFileDialog { Filter = "AutoHotkey v2|*.ahk", DefaultExt = ".ahk", AddExtension = true,
                InitialDirectory = HotkeyService.Scripts, FileName = "My shortcut.ahk", Title = "Create shortcut script" };
            if (dialog.ShowDialog(this) != true) return;
            if (!dialog.FileName.EndsWith(".ahk", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Choose a .ahk file name.");
            var script = ScriptPreset.SelectedIndex == 1 ? File.ReadAllText(HotkeyService.Template) :
                "#Requires AutoHotkey v2.0\n#SingleInstance Force\n; Publisher: Abhiraj Singh\n\n" + (ScriptPreset.SelectedIndex switch
                {
                    2 => "^!t::WinSetAlwaysOnTop -1, \"A\"\n",
                    3 => "^!d::SendText FormatTime(, \"yyyy-MM-dd\")\n",
                    _ => "; Add your hotkeys below.\n",
                });
            File.WriteAllText(dialog.FileName, script, new UTF8Encoding(true));
            var edit = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "notepad.exe")) { UseShellExecute = false };
            edit.ArgumentList.Add(dialog.FileName);
            Process.Start(edit)?.Dispose();
        }
        catch (Exception ex) { Status.Text = ex.Message; }
    }

    private void OpenScripts(object sender, RoutedEventArgs e)
    {
        try { Directory.CreateDirectory(HotkeyService.Scripts); BandCommand.Open(HotkeyService.Scripts); }
        catch (Exception ex) { Status.Text = ex.Message; }
    }
    private void OpenGitHub(object sender, RoutedEventArgs e)
    {
        try { BandCommand.Open("https://github.com/Abhi0-0bA/Graphite.Launcher"); }
        catch (Exception ex) { Status.Text = ex.Message; }
    }

    private bool Confirm(string message) => MessageBox.Show(this, message, "Graphite Launcher",
        MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;

    private void RetireShortcut(object sender, RoutedEventArgs e)
    {
        if (!Confirm("Stop the original Command Palette.ahk and move its Startup shortcut to your Graphite scripts folder? The script itself will be kept.")) return;
        try
        {
            Status.Text = DesktopMigration.RetireShortcut();
            HotkeySwitch.IsChecked = true;
            UpdateShortcutControls();
            RefreshAutomation();
        }
        catch (Exception ex) { Status.Text = ex.Message; }
    }

    private void AdoptHider(object sender, RoutedEventArgs e)
    {
        if (!Confirm("Disable the old TaskbarHider logon task and stop its helper now? You can re-enable the task in Task Scheduler.")) return;
        try
        {
            Status.Text = DesktopMigration.TransferTaskbar();
            HideTaskbarSwitch.IsChecked = true;
            TransferHider.Visibility = HiderStatus.Visibility = Visibility.Collapsed;
        }
        catch (Exception ex) { Status.Text = ex.Message; }
    }

    internal static void ConfirmDockRepair()
    {
        const string title = "Graphite Launcher";
        if (MessageBox.Show("Exit PowerToys first. Back up its settings and remove only identical Graphite pins in the same Dock section?",
            title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        try { MessageBox.Show(DockPinRepair.Repair(DockPinRepair.Settings), title); }
        catch (Exception ex) { MessageBox.Show(ex.Message, title, MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private void RepairPins(object sender, RoutedEventArgs e) => ConfirmDockRepair();

    internal static void ResizePreview() => _active?.RefreshPreview();

    private DockPresentation PreviewLayout => PreviewSize.SelectedIndex switch
    {
        1 => DockPresentation.Current with { DefaultSize = true },
        2 => DockPresentation.Current with { DefaultSize = false },
        _ => DockPresentation.Current
    };

    private void RefreshPreview()
    {
        AutoSizeOption.Content = DockPresentation.Current.DefaultSize ? "Auto (Default)" : "Auto (Compact)";
        var layout = PreviewLayout;
        var images = PreviewStrip.Children;
        if (images.Count > Entries.Count) images.RemoveRange(Entries.Count, images.Count - Entries.Count);
        for (int i = 0; i < Entries.Count; i++)
        {
            if (images.Count == i)
                images.Add(new Image { Width = 21, Height = 21, Margin = new Thickness(8, 1, 8, 1) });
            var image = (Image)images[i];
            image.Width = image.Height = layout.PreviewPixels;
            var gap = layout.DefaultSize ? 10 : 8;
            image.Margin = new Thickness(gap, 1, gap, 1);
            var entry = Entries[i];
            image.Source = entry.Kind == "control" && entry.IconPath.Length == 0
                ? Artwork.GraphiteIcons.ControlImage(ControlPresets.Preview(entry)[Artwork.GraphiteIcons.Prefix.Length..], layout.DefaultSize)
                : EntryImage(entry);
            image.ToolTip = Entries[i].Name;
        }
        PreviewStrip.Visibility = Visibility.Collapsed;
        if (_tab == 0) DrawRunningPreview();
        else DrawControlPreview();
    }
}

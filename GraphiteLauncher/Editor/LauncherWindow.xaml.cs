// Publisher: Abhiraj Singh
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using GraphiteLauncher.Artwork;
using GraphiteLauncher.Bands;
using GraphiteLauncher.Models;
using GraphiteLauncher.Services;
using Microsoft.Win32;

namespace GraphiteLauncher.Editor;

internal sealed partial class LauncherWindow : Window
{
    private static readonly Dictionary<string, string> Icons = new()
    {
        ["Graphite Launcher"] = "Assets/Graphite/Graphite.ico",
        ["Previous track"] = "graphite:previous", ["Play"] = "graphite:play", ["Pause"] = "graphite:pause",
        ["Next track"] = "graphite:next", ["Volume"] = "graphite:volume", ["Muted"] = "graphite:muted",
        ["Wi-Fi"] = "graphite:wifi", ["Bluetooth"] = "graphite:bluetooth", ["Clock"] = "graphite:clock",
        ["Battery"] = "graphite:battery", ["Notifications"] = "graphite:bell", ["System tray"] = "graphite:tray",
        ["Headphones"] = "graphite:headphones", ["Phone"] = "graphite:phone",
        ["Mouse"] = "graphite:mouse", ["Keyboard"] = "graphite:keyboard",
        ["Custom icon"] = "",
        ["Command"] = "graphite:command", ["Terminal"] = "Assets/Graphite/Terminal.ico",
        ["Spotify"] = "graphite:spotify", ["ChatGPT"] = "graphite:openai",
        ["Claude"] = "graphite:claude", ["Folder"] = "Assets/Graphite/Files.ico",
        ["Browser"] = "graphite:browser", ["Chrome"] = "graphite:googlechrome",
        ["Firefox"] = "graphite:firefox", ["YouTube"] = "graphite:youtube",
        ["Music"] = "Assets/Graphite/Music.ico", ["Chat"] = "Assets/Graphite/Chat.ico",
        ["Shortcut"] = "graphite:app",
    };
    private readonly ConfigurationStore _store;
    private string _snapshot;
    private ProfilePreset? _pendingPreset;
    private bool _bannerChanged;
    private readonly DispatcherTimer _quietRefresh = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private readonly List<LauncherEntry>[] _lists;
    private int _tab;
    private List<LauncherEntry> Entries => _lists[_tab];
    private LauncherEntry[] Controls => _tab switch
    {
        1 => ControlPresets.Media, 2 => ControlPresets.SystemOptions, _ => [],
    };
    private RegisteredApp[] _apps = [];
    private bool _updating;
    private static LauncherWindow? _active;
    private static nint _editorHandle;
    internal static nint EditorHandle => System.Threading.Volatile.Read(ref _editorHandle);
    private static bool _playedIntro;
    private bool _closeToTray;
    internal static void CatalogUpdated(string before, string after, LauncherConfiguration updated)
    {
        if (_active is not { } editor || editor._snapshot != before || editor._pendingPreset != null) return;
        var previous = System.Text.Json.JsonSerializer.Deserialize(before, LauncherJsonContext.Default.LauncherConfiguration)!;
        if (editor._lists[0].SequenceEqual(previous.Launchers)) editor._lists[0] = [.. updated.Launchers];
        else if (previous.Launchers.SequenceEqual(LauncherPresets.Defaults([])))
        {
            for (int i = 0; i < editor._lists[0].Count; i++)
            {
                var item = editor._lists[0][i];
                int index = previous.Launchers.FindIndex(x => x.Id == item.Id);
                if (index >= 0 && item == previous.Launchers[index])
                    editor._lists[0][i] = updated.Launchers[index];
            }
        }
        editor._snapshot = after;
        editor.Rebuild(editor.Rows.SelectedIndex);
    }

    internal static void PinsChanged(string before, LauncherConfiguration config, LauncherEntry entry, bool add)
    {
        if (_active is not { } editor || editor._snapshot != before || editor._pendingPreset != null) return;
        if (add) editor._lists[0].Add(entry);
        else editor._lists[0].RemoveAll(x => RunningBand.Key(x).Equals(RunningBand.Key(entry), StringComparison.OrdinalIgnoreCase));
        editor._snapshot = System.Text.Json.JsonSerializer.Serialize(config, LauncherJsonContext.Default.LauncherConfiguration);
        if (editor._tab == 0) editor.Rebuild(editor.Rows.SelectedIndex);
    }

    internal static void CloseActive() => _active?.Close();

    internal static void Open(string path, bool modal)
    {
        if (_active != null)
        {
            if (!_active.IsVisible) _active.Show();
            if (_active.WindowState == WindowState.Minimized) _active.WindowState = WindowState.Normal;
            _active.Activate();
            return;
        }
        try
        {
            _active = new LauncherWindow(new ConfigurationStore(path));
            _active.Closed += (_, _) => _active = null;
            _active.Closing += (_, e) =>
            {
                if (LauncherSession.Current is not { Quitting: false } session || _active is null) return;
                if (!_active._closeToTray) { e.Cancel = true; _active.Hide(); session.RequestQuit(); return; }
                e.Cancel = true;
                _active.Hide();
            };
            if (!_playedIntro)
            {
                PopupMotion.Enter(_active);
                _playedIntro = true;
            }
            if (modal) _active.ShowDialog();
            else _active.Show();
        }
        catch (Exception ex)
        {
            _active = null;
            MessageBox.Show(ex.GetBaseException().Message, "Graphite Launcher", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    internal LauncherWindow(ConfigurationStore store)
    {
        InitializeComponent();
        _store = store;
        _lists = [store.MainWithEditor(store.Load(deferDiscovery: true)), [.. store.Media], [.. store.SystemInfo]];
        if (store.Error != null) throw new InvalidDataException(store.Error);
        _rules = new(store.Senders, StringComparer.OrdinalIgnoreCase);
        SenderSort.SelectedIndex = 0;
        AppearanceTone.SelectionChanged += (_, _) => PreviewTheme();
        _snapshot = File.ReadAllText(store.FilePath);
        LiveTraySwitch.IsChecked = store.LiveTrayEnabled;
        HideTaskbarSwitch.IsChecked = _taskbarEnabled = store.HideTaskbar;
        CloseToTraySwitch.IsChecked = _closeToTray = store.CloseToTray;
        LoadAutomation(store.Hotkeys);
        RunningSwitch.IsChecked = store.RunningApps;
            RunningLabels.IsChecked = store.RunningLabels;
        CustomColor.TextChanged += (_, _) => { if (AppearanceTone.SelectedValue as string == "Custom") PreviewTheme(); };
        LoadAppearance(store.Appearance);
        BannerSwitch.IsChecked = BannerPreference.Read(store.FilePath);
        RefreshQuietMode();
        _quietRefresh.Tick += (_, _) =>
        {
            RefreshQuietMode();
            RefreshExpiredMutes();
            UpdateTimer();
        };
        Loaded += (_, _) => _quietRefresh.Start();
        nint handle = 0;
        SourceInitialized += (_, _) =>
        {
            handle = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            System.Threading.Volatile.Write(ref _editorHandle, handle);
        };
        Closed += (_, _) =>
        {
            System.Threading.Interlocked.CompareExchange(ref _editorHandle, 0, handle);
            _quietRefresh.Stop();
            ClearRunningPreview();
        };
        IsVisibleChanged += (_, _) =>
        {
            if (!IsVisible) ClearRunningPreview();
            else if (RunningTab.IsChecked == true) RefreshRunning(this, new RoutedEventArgs());
        };
        Catalog.ItemsSource = new[] { new RegisteredApp("Finding installed apps…", "") };
        RunningTab.IsChecked = true;
        Status.Text = "Finding installed apps…";
        PreviewSize.SelectionChanged += (_, _) => RefreshPreview();
        Loaded += LoadCatalog;
        LoadNote();
    }

    private async void LoadCatalog(object sender, RoutedEventArgs e)
    {
        Loaded -= LoadCatalog;
        _apps = await Task.Run(() => AppDiscovery.Discover(20000).OrderBy(x => x.Name).ToArray());
        _updating = true;
        Catalog.ItemsSource = new[] { new RegisteredApp(_apps.Length == 0 ? "No installed apps found" : "Choose installed app…", "") }.Concat(_apps);
        _updating = false;
        if (_lists[0].SequenceEqual(LauncherPresets.Defaults([])) && _apps.Length > 0)
            _lists[0] = LauncherPresets.Defaults(_apps);
        foreach (var list in _lists) TargetResolver.ResolveMissing(list, _apps);
        if (NotificationsTab.IsChecked == true) RenderSenders();
        Display();
        Status.Text = "Changes stay local and apply when you save.";
    }

    private readonly Dictionary<string, (long Stamp, long Length, BitmapSource Image)> _previews = new(StringComparer.OrdinalIgnoreCase);

    private BitmapSource? PreviewFor(string value)
    {
        if (value.StartsWith(GraphiteIcons.Prefix, StringComparison.Ordinal))
            return GraphiteIcons.Image(value[GraphiteIcons.Prefix.Length..]);
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, Environment.ExpandEnvironmentVariables(value));
            var info = new FileInfo(path);
            if (!info.Exists) return null;
            var stamp = info.LastWriteTimeUtc.Ticks;
            if (_previews.TryGetValue(path, out var hit) && hit.Stamp == stamp && hit.Length == info.Length)
                return hit.Image;
            using var file = File.OpenRead(path);
            // Pick a single frame close to the largest preview at high DPI.
            var frames = BitmapDecoder.Create(file, BitmapCreateOptions.IgnoreImageCache, BitmapCacheOption.OnLoad).Frames;
            BitmapSource image = frames.Where(f => f.PixelWidth >= 96).MinBy(f => f.PixelWidth)
                ?? frames.MaxBy(f => f.PixelWidth)!;
            var side = Math.Max(image.PixelWidth, image.PixelHeight);
            if (side > 96) image = new TransformedBitmap(image, new ScaleTransform(96d / side, 96d / side));
            image.Freeze();
            if (_previews.Count >= 64) _previews.Clear();
            _previews[path] = (stamp, info.Length, image);
            return image;
        }
        catch (Exception) { return null; }
    }

    private BitmapSource? EntryImage(LauncherEntry entry) =>
        entry.Kind != "control" && (entry.IconPath == "graphite:app" || entry.Kind == "editor" ||
            GraphiteIcons.Coloured && (entry.IconPath.StartsWith("graphite:", StringComparison.Ordinal) ||
                entry.IconPath.StartsWith("Assets/Graphite/", StringComparison.OrdinalIgnoreCase)))
            ? RunningBand.ArtworkFor(new(entry, null))
            : PreviewFor(ControlPresets.Preview(entry));

    private DockPanel Row(LauncherEntry entry)
    {
        var panel = new DockPanel { Margin = new Thickness(3, 3, 3, 3) };
        panel.Children.Add(new Image { Width = 20, Height = 20, Source = EntryImage(entry),
            Margin = new Thickness(0, 0, 12, 0) });
        panel.Children.Add(new TextBlock { Text = string.IsNullOrWhiteSpace(entry.Name) ? "New shortcut" : entry.Name,
            TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
        return panel;
    }

    private void SwitchTab(object sender, RoutedEventArgs e)
    {
        bool settings = sender != RunningTab && sender != SystemTab && sender != MediaTab;
        PageTitle.Text = ((RadioButton)sender).Content.ToString();
        HotkeyPage.Visibility = sender == HotkeyTab ? Visibility.Visible : Visibility.Collapsed;
        if (sender == HotkeyTab) RefreshAutomation();
        GeneralPage.Visibility = sender == SettingsTab ? Visibility.Visible : Visibility.Collapsed;
        AppearancePage.Visibility = sender == AppearanceTab ? Visibility.Visible : Visibility.Collapsed;
        ThemesPage.Visibility = sender == ThemesTab ? Visibility.Visible : Visibility.Collapsed;
        NotificationsPage.Visibility = sender == NotificationsTab ? Visibility.Visible : Visibility.Collapsed;
        ExperimentalPage.Visibility = sender == ExperimentalTab ? Visibility.Visible : Visibility.Collapsed;
        RunningPage.Visibility = sender == RunningTab ? Visibility.Visible : Visibility.Collapsed;
        if (sender == RunningTab) RefreshRunning(sender, e);
        else ClearRunningPreview();
        SettingsPanel.ScrollToTop();
        if (sender == NotificationsTab) RefreshSenders(sender, e);
        if (sender == ThemesTab) PreviewTheme();
        SettingsPanel.Visibility = settings ? Visibility.Visible : Visibility.Collapsed;
        LauncherPanel.Visibility = Preset.Visibility = AddButton.Visibility = settings ? Visibility.Collapsed : Visibility.Visible;
        if (settings)
        {
            TransferHider.Visibility = HiderStatus.Visibility = TaskbarHiderService.LegacyRunning() ? Visibility.Visible : Visibility.Collapsed;
            return;
        }
        _tab = sender == MediaTab ? 1 : sender == SystemTab ? 2 : 0;
        OrderLabel.Text = _tab == 0 ? "Pinned apps" : "Dock order";
        RemoveButton.Content = _tab == 0 ? "Unpin" : "Remove";
        ShowText.Visibility = _tab == 0 ? Visibility.Collapsed : Visibility.Visible;
        Rebuild(0);
    }

    private void FeatureChanged(object sender, RoutedEventArgs e) => Status.Text = "Unsaved changes";

    private void Rebuild(int index)
    {
        _updating = true;
        var available = Controls.Where(c => !Entries.Any(x => x.Kind == "control" && x.Target == c.Target));
        Preset.ItemsSource = available.Select(c => c.Name).Concat(LauncherPresets.Names).ToArray();
        Preset.SelectedItem = _tab == 0 ? "Custom shortcut" : available.FirstOrDefault()?.Name ?? "Custom shortcut";
        RefreshPreview();
        Rows.Items.Clear();
        foreach (var item in Entries) Rows.Items.Add(new ListBoxItem { Content = Row(item), Padding = new Thickness(9, 4, 9, 4), MinHeight = 41 });
        Rows.SelectedIndex = Math.Min(index, Entries.Count - 1);
        if (Rows.SelectedItem != null) Rows.ScrollIntoView(Rows.SelectedItem);
        _updating = false;
        Display();
    }

    private void SelectRow(object sender, SelectionChangedEventArgs e)
    {
        if (!_updating) Display();
    }

    private void Display()
    {
        var index = Rows.SelectedIndex;
        Up.IsEnabled = index > 0;
        Down.IsEnabled = index >= 0 && index + 1 < Entries.Count;
        RemoveButton.IsEnabled = index >= 0;
        Empty.Visibility = index < 0 ? Visibility.Visible : Visibility.Collapsed;
        Details.Visibility = index < 0 ? Visibility.Collapsed : Visibility.Visible;
        if (index < 0) return;
        _updating = true;
        var entry = Entries[index];
        Heading.Text = string.IsNullOrEmpty(entry.Name) ? "New shortcut" : entry.Name;
        Label.Text = entry.Name;
        bool control = entry.Kind == "control";
        ControlTarget.Visibility = control ? Visibility.Visible : Visibility.Collapsed;
        ActionPicker.ItemsSource = Controls;
        ActionPicker.SelectedItem = Controls.FirstOrDefault(c => c.Target == entry.Target);
        AppTarget.Visibility = control ? Visibility.Collapsed : Visibility.Visible;
        ShowText.Content = control && ControlPresets.HasValue(entry.Target) ? "Show live value on the Dock" : "Show name on the Dock";
        ShowText.IsChecked = ControlPresets.ShowsLabel(entry);
        ShowText.IsEnabled = !(control && entry.Target == "system.clock" && entry.IconPath.Length == 0);
        Hint.Text = control ? "Automatic follows live icon changes. A custom icon stays fixed. Choosing an action already on this band swaps the two controls."
            : "Choose an installed app or browse for an .exe or .lnk. Changes apply to this Dock only.";
        Art.ItemsSource = control ? Icons.Keys.Prepend("Automatic") : Icons.Keys;
        Target.Text = entry.Target;
        Target.IsReadOnly = entry.Kind is "browser" or "palette" or "editor";
        Kind.Text = entry.Kind switch
        {
            "control" => Controls.First(x => x.Target == entry.Target).Name + "  ·  Built-in action",
            "editor" => "Graphite Launcher settings",
            "browser" => "Windows default browser",
            "palette" => "Command Palette search",
            "appId" => "Registered application",
            _ => "Executable or Windows shortcut",
        };
        Catalog.SelectedIndex = 0;
        if (entry.Kind == "appId" && entry.Target.Length > 0 &&
            _apps.FirstOrDefault(x => x.AppID == entry.Target) is { } app) Catalog.SelectedItem = app;
        IconPath.Text = entry.IconPath;
        Art.SelectedItem = IconName(entry);
        Preview.Source = EntryImage(entry);
        _updating = false;
    }

    private static string IconName(LauncherEntry entry) =>
        entry.Kind == "control" && entry.IconPath.Length == 0 ? "Automatic" :
        Icons.FirstOrDefault(x => x.Value == entry.IconPath).Key ?? "Custom icon";

    private void ChangeLabel(object sender, RoutedEventArgs e)
    {
        Update(Entries[Rows.SelectedIndex] with { ShowLabel = ShowText.IsChecked }, false);
        Status.Text = "Unsaved changes";
    }

    private void Update(LauncherEntry entry, bool display = true)
    {
        var index = Rows.SelectedIndex;
        var previous = Entries[index];
        Entries[index] = entry;
        var strip = (Image)PreviewStrip.Children[index];
        var row = (DockPanel)((ListBoxItem)Rows.SelectedItem).Content;
        if (previous.Name != entry.Name)
        {
            strip.ToolTip = entry.Name;
            ((TextBlock)row.Children[1]).Text = string.IsNullOrWhiteSpace(entry.Name) ? "New shortcut" : entry.Name;
        }
        if (previous.Target != entry.Target || previous.Kind != entry.Kind || ControlPresets.Preview(previous) != ControlPresets.Preview(entry))
            ((Image)row.Children[0]).Source = strip.Source = EntryImage(entry);
        if (_tab == 0) DrawRunningPreview();
        else RefreshPreview();
        if (display) Display();
    }

    private void FieldsChanged(object sender, TextChangedEventArgs e)
    {
        if (_updating || Rows.SelectedIndex < 0) return;
        var item = Entries[Rows.SelectedIndex];
        var target = Target.Text.Trim();
        var kind = item.Kind;
        if (sender == Target && kind is ("appId" or "path"))
            kind = Path.IsPathFullyQualified(Environment.ExpandEnvironmentVariables(target)) ? "path" : "appId";
        Update(item with { Name = Label.Text.Trim(), Target = target, IconPath = IconPath.Text.Trim(), Kind = kind }, false);
        Heading.Text = Label.Text;
        if (sender == IconPath || sender == Target)
        {
            Preview.Source = EntryImage(Entries[Rows.SelectedIndex]);
            _updating = true;
            Art.SelectedItem = IconName(Entries[Rows.SelectedIndex]);
            _updating = false;
        }
        if (sender == Target)
        {
            _updating = true;
            Catalog.SelectedIndex = 0;
            Kind.Text = kind == "path" ? "Executable or Windows shortcut" : "Registered application";
            _updating = false;
        }
        Status.Text = "Unsaved changes";
    }

    private void Add(object sender, RoutedEventArgs e)
    {
        var entry = Controls.FirstOrDefault(x => x.Name == (string)Preset.SelectedItem)
            ?? LauncherPresets.Create((string)Preset.SelectedItem, _apps);
        Entries.Add(LauncherPresets.Unique(entry, Entries));
        Rebuild(Entries.Count - 1);
        Status.Text = entry.Target.Length == 0 ? "Choose an installed app or browse for a shortcut." : "Unsaved changes";
    }

    private void Move(int offset)
    {
        var index = Rows.SelectedIndex;
        var other = index + offset;
        if (index < 0 || other < 0 || other >= Entries.Count) return;
        (Entries[index], Entries[other]) = (Entries[other], Entries[index]);
        Rebuild(other);
        Status.Text = "Unsaved changes";
    }

    private void MoveUp(object sender, RoutedEventArgs e) => Move(-1);
    private void MoveDown(object sender, RoutedEventArgs e) => Move(1);
    private void Remove(object sender, RoutedEventArgs e)
    {
        var index = Rows.SelectedIndex;
        Entries.RemoveAt(index);
        Rebuild(index);
        Status.Text = "Removed from the list. Save to apply or cancel to undo.";
    }

    // Selecting an action already on the band swaps rows, preserving the
    // other control and the stable Windows command ID of each action.
    private void ChooseAction(object sender, SelectionChangedEventArgs e)
    {
        int index = Rows.SelectedIndex;
        if (_updating || index < 0 || ActionPicker.SelectedItem is not LauncherEntry action) return;
        int other = Entries.FindIndex(x => x.Kind == "control" && x.Target == action.Target);
        if (other == index) return;
        if (other >= 0) (Entries[index], Entries[other]) = (Entries[other], Entries[index]);
        else Entries[index] = LauncherPresets.Unique(action, Entries);
        Rebuild(index);
        Status.Text = other >= 0 ? "Swapped the two controls. Save to apply." : "Unsaved changes";
    }

    private void ChooseApp(object sender, SelectionChangedEventArgs e)
    {
        if (_updating || Rows.SelectedIndex < 0 || Catalog.SelectedItem is not RegisteredApp app || app.AppID.Length == 0) return;
        Update(Entries[Rows.SelectedIndex] with { Kind = "appId", Target = app.AppID, Name = app.Name });
        Status.Text = "Unsaved changes";
    }

    private void ChooseIcon(object sender, SelectionChangedEventArgs e)
    {
        if (_updating || Rows.SelectedIndex < 0 || Art.SelectedItem is not string name) return;
        if (name == "Custom icon") { BrowseIcon(sender, e); return; }
        Update(Entries[Rows.SelectedIndex] with { IconPath = name == "Automatic" ? "" : Icons[name] });
        Status.Text = "Unsaved changes";
    }

    private void BrowseTarget(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog { Title = "Choose a launcher", DereferenceLinks = false,
            Filter = "Apps and shortcuts|*.exe;*.lnk" };
        if (picker.ShowDialog(this) != true) return;
        var item = Entries[Rows.SelectedIndex];
        Update(item with { Kind = "path", Target = picker.FileName,
            Name = string.IsNullOrWhiteSpace(item.Name) ? Path.GetFileNameWithoutExtension(picker.FileName) : item.Name });
        Status.Text = "Unsaved changes";
    }

    private void BrowseIcon(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog { Title = "Choose a Dock icon", Filter = "Icons and images|*.ico;*.png;*.jpg;*.jpeg" };
        if (picker.ShowDialog(this) != true) { Display(); return; }
        Update(Entries[Rows.SelectedIndex] with { IconPath = picker.FileName });
        Status.Text = "Unsaved changes";
    }

    private void Cancel(object sender, RoutedEventArgs e) => Close();

    private void LoadAppearance(AppearanceSettings appearance)
    {
        CustomColor.Text = appearance.CustomColor;
        AppearanceTone.SelectedValue = appearance.Surface;
        MenuOpacitySlider.Value = appearance.MenuOpacity;
        BannerOpacitySlider.Value = appearance.BannerOpacity;
        CornerSlider.Value = appearance.CornerRadius;
        BannerTimeSlider.Value = appearance.BannerSeconds;
        CompactBatterySwitch.IsChecked = appearance.CompactBatteries;
    }

    private void ResetAppearance(object sender, RoutedEventArgs e) => LoadAppearance(new());

    private AppearanceSettings CurrentAppearance() => new AppearanceSettings((int)MenuOpacitySlider.Value, (int)BannerOpacitySlider.Value, (int)CornerSlider.Value,
            Surface: AppearanceTone.SelectedValue as string ?? "Graphite", CompactBatteries: CompactBatterySwitch.IsChecked == true,
            BannerSeconds: (int)BannerTimeSlider.Value, CustomColor: CustomColor.Text.Trim());

    private LauncherConfiguration CurrentConfiguration() => new(3, [.. _lists[0]], [.. _lists[1]], [.. _lists[2]],
        LiveTraySwitch.IsChecked == true, HideTaskbarSwitch.IsChecked == true,
        CurrentAppearance(), new(_rules, StringComparer.OrdinalIgnoreCase), true,
        CloseToTraySwitch.IsChecked == true, ReadHotkeys(), RunningSwitch.IsChecked == true,
        RunningLabels.IsChecked == true);

    private void BannerChanged(object sender, RoutedEventArgs e) { _bannerChanged = true; Status.Text = "Unsaved changes"; }
    private void RefreshQuietMode()
    {
        try { QuietSwitch.IsChecked = _pendingPreset?.DoNotDisturb ?? NotificationQuietMode.ReadForDisplay(_store.FilePath).Enabled; }
        catch (Exception) { /* Keep the last valid switch state. */ }
    }
    private void QuietChanged(object sender, RoutedEventArgs e)
    {
        try
        {
            bool enabled = QuietSwitch.IsChecked == true;
            NotificationBanners.SetQuietMode(enabled, _store.FilePath);
            if (_pendingPreset is not null) _pendingPreset = _pendingPreset with { DoNotDisturb = enabled };
            Status.Text = enabled ? "Do not disturb enabled. Graphite banners paused." : "Do not disturb disabled.";
        }
        catch (Exception ex) { Status.Text = ex.Message; RefreshQuietMode(); }
    }
    private void WindowsNotifications(object sender, RoutedEventArgs e) => BandCommand.Open("ms-settings:notifications");
    private void WindowsLockScreen(object sender, RoutedEventArgs e) => BandCommand.Open("ms-settings:lockscreen");

    private void SaveProfile(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(ProfilePresets.Folder);
            var picker = new SaveFileDialog { Title = "Save Graphite profile preset", InitialDirectory = ProfilePresets.Folder,
                FileName = "My Graphite profile.json", Filter = "Graphite profile|*.json", DefaultExt = ".json", AddExtension = true };
            if (picker.ShowDialog(this) != true) return;
            var config = CurrentConfiguration();
            var profile = ProfilePresets.Capture(config, _store.FilePath);
            if (_pendingPreset is not null) profile = profile with { Clocks = _pendingPreset.Clocks, NotificationBanners = _pendingPreset.NotificationBanners, DoNotDisturb = _pendingPreset.DoNotDisturb ?? profile.DoNotDisturb };
            if (_bannerChanged) profile = profile with { NotificationBanners = BannerSwitch.IsChecked == true };
            ProfilePresets.Write(picker.FileName, profile);
            Status.Text = "Preset saved: " + Path.GetFileNameWithoutExtension(picker.FileName);
        }
        catch (Exception ex) { Status.Text = "Preset not saved: " + ex.Message; }
    }

    private void LoadProfile(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(ProfilePresets.Folder);
            var picker = new OpenFileDialog { Title = "Load Graphite profile preset", InitialDirectory = ProfilePresets.Folder, Filter = "Graphite profile|*.json" };
            if (picker.ShowDialog(this) != true) return;
            var profile = ProfilePresets.Read(picker.FileName);
            if (MessageBox.Show(this, "Replace the current editor draft with this preset? Your active settings will not change until you save.", "Load preset", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
            var config = profile.Configuration;
            _lists[0] = [.. config.Launchers]; _lists[1] = [.. config.Media ?? ControlPresets.Media.ToList()]; _lists[2] = [.. config.SystemInfo ?? ControlPresets.SystemInfo.ToList()];
            foreach (var list in _lists) LauncherPresets.UpgradeCommandBrowser(list);
            _rules = new(config.Senders ?? [], StringComparer.OrdinalIgnoreCase);
            if (!config.EditorShortcutConfigured && !_lists[0].Any(x => x.Kind == "editor"))
                _lists[0].Add(LauncherPresets.Unique(LauncherPresets.Create("Graphite Launcher", []), _lists[0]));
            Rebuild(0);
            LiveTraySwitch.IsChecked = config.LiveTrayEnabled; HideTaskbarSwitch.IsChecked = config.HideTaskbar;
            CloseToTraySwitch.IsChecked = config.CloseToTray;
            LoadAutomation(config.Hotkeys ?? new());
            RunningSwitch.IsChecked = config.RunningApps;
            RunningLabels.IsChecked = config.RunningLabels;
            LoadAppearance(config.Appearance ?? new());
            BannerSwitch.IsChecked = profile.NotificationBanners;
            _pendingPreset = profile; _bannerChanged = false;
            RefreshQuietMode();
            Status.Text = "Preset loaded. Select Save changes to apply it.";
        }
        catch (Exception ex) { Status.Text = "Preset not loaded: " + ex.Message; }
    }

    private void OpenProfiles(object sender, RoutedEventArgs e)
    {
        try { Directory.CreateDirectory(ProfilePresets.Folder); BandCommand.Open(ProfilePresets.Folder); }
        catch (Exception ex) { Status.Text = ex.Message; }
    }

    private async void Save(object sender, RoutedEventArgs e)
    {
        try
        {
            for (int tab = 0; tab < _lists.Length; tab++)
            for (int i = 0; i < _lists[tab].Count; i++)
            {
                var entry = _lists[tab][i];
                var file = Environment.ExpandEnvironmentVariables(entry.Target);
                var problem = string.IsNullOrWhiteSpace(entry.Name) ? "Enter a display name."
                    : string.IsNullOrWhiteSpace(file) && !(entry.Kind == "appId" && entry.Id is "spotify" or "chatgpt") ? "Choose an installed app or shortcut."
                    : entry.Kind == "path" && (!Path.IsPathFullyQualified(file) || !File.Exists(file) ||
                        !(file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)))
                        ? "Choose an existing .exe or .lnk file."
                    : PreviewFor(ControlPresets.Preview(entry)) == null ? "Choose a readable icon." : null;
                if (problem != null)
                {
                    (tab == 0 ? RunningTab : tab == 1 ? MediaTab : SystemTab).IsChecked = true;
                    Rows.SelectedIndex = i;
                    Status.Text = problem;
                    return;
                }
            }
            var config = CurrentConfiguration();
            if (config.Hotkeys is { Enabled: true } keys)
            {
                if (keys.WinE == "Custom" && (!File.Exists(keys.CustomPath) || keys.CustomPath.StartsWith(@"\\", StringComparison.Ordinal)))
                    throw new InvalidDataException("Choose an existing local app for Win + E.");
                if (HotkeyService.Interpreter is null && keys != _store.Hotkeys) throw new InvalidOperationException("Install AutoHotkey v2 before enabling shortcuts.");
                if (File.Exists(DesktopMigration.StartupShortcut) && !_store.Hotkeys.Enabled)
                    throw new InvalidOperationException("Retire your old Command Palette startup script first in AutoHotkey.");
                if (keys.WinE == "Custom" && (keys.CustomPath != _store.Hotkeys.CustomPath || !_store.Hotkeys.Enabled) &&
                    !Confirm("Enable Win + E for this executable?\n\n" + keys.CustomPath)) return;
            }

            _store.Save(config, _snapshot);
            if (RunningTab.IsChecked == true) RefreshRunning(sender, e);
            _closeToTray = config.CloseToTray;
            LauncherSession.Current?.SetTaskbar?.Invoke(config.HideTaskbar);
            _taskbarEnabled = config.HideTaskbar;
            _snapshot = File.ReadAllText(_store.FilePath);
            if (_pendingPreset is not null)
            {
                ProfilePresets.ApplyExtras(_pendingPreset with { Configuration = config, NotificationBanners = BannerSwitch.IsChecked == true }, _store.FilePath);
                _pendingPreset = null;
                RefreshQuietMode();
            }
            else if (_bannerChanged)
            {
                BannerPreference.Write(_store.FilePath, BannerSwitch.IsChecked == true);
            }
            _bannerChanged = false;
            Status.Text = "Changes applied.";
            if (LauncherSession.Current is not null && config.Hotkeys is { } shortcuts)
            {
                var reconcile = HotkeyTab.IsChecked == true || _shortcutChanged;
                _shortcutChanged = false;
                if (!shortcuts.Enabled) HotkeyService.Apply(shortcuts);
                if (reconcile)
                {
                    SaveButton.IsEnabled = false;
                    try { await DesktopMigration.StopOriginalAsync(); }
                    catch (Exception ex)
                    {
                        RefreshAutomation();
                        HotkeyStatus.Text = ex.Message;
                        Status.Text = "Settings saved. Original script still running.";
                        return;
                    }
                    finally { SaveButton.IsEnabled = true; }
                }
                if (shortcuts.Enabled && LauncherSession.Current is { Quitting: false })
                    HotkeyService.Apply(shortcuts);
                RefreshAutomation();
                if (HotkeyService.Error is string error) Status.Text = error;
                else if (reconcile) Status.Text = HotkeyService.Running ? "Shortcut script running." : "Shortcut script off.";
            }

        }
        catch (Exception ex) { Status.Text = ex.Message; }
    }
}

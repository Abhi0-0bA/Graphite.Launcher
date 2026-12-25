using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GraphiteLauncher.Artwork;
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
    private readonly string _snapshot;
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

    internal static void Open(string path, bool modal)
    {
        if (_active != null)
        {
            _active.WindowState = WindowState.Normal;
            _active.Activate();
            return;
        }
        try
        {
            _active = new LauncherWindow(new ConfigurationStore(path));
            _active.Closed += (_, _) => _active = null;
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
        _lists = [[.. store.Load()], [.. store.Media], [.. store.SystemInfo]];
        if (store.Error != null) throw new InvalidDataException(store.Error);
        _snapshot = File.ReadAllText(store.FilePath);
        Catalog.ItemsSource = new[] { new RegisteredApp("Finding installed apps…", "") };
        MainTab.IsChecked = true;
        Status.Text = "Finding installed apps…";
        Loaded += LoadCatalog;
    }

    private async void LoadCatalog(object sender, RoutedEventArgs e)
    {
        Loaded -= LoadCatalog;
        _apps = await Task.Run(() => AppDiscovery.Discover(20000).OrderBy(x => x.Name).ToArray());
        _updating = true;
        Catalog.ItemsSource = new[] { new RegisteredApp(_apps.Length == 0 ? "No installed apps found" : "Choose installed app…", "") }.Concat(_apps);
        _updating = false;
        foreach (var list in _lists) TargetResolver.ResolveMissing(list, _apps);
        Display();
        Status.Text = "Changes stay local and apply when you save.";
    }

    private static ImageSource? PreviewFor(string value)
    {
        if (value.StartsWith(GraphiteIcons.Prefix, StringComparison.Ordinal))
            return GraphiteIcons.Image(value[GraphiteIcons.Prefix.Length..]);
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, Environment.ExpandEnvironmentVariables(value));
            if (!File.Exists(path)) return null;
            using var file = File.OpenRead(path);
            return BitmapDecoder.Create(file, BitmapCreateOptions.IgnoreImageCache,
                BitmapCacheOption.OnLoad).Frames.OrderByDescending(f => f.Width).First();
        }
        catch (Exception) { return null; }
    }

    private static DockPanel Row(LauncherEntry entry)
    {
        var panel = new DockPanel { Margin = new Thickness(3, 3, 3, 3) };
        panel.Children.Add(new Image { Width = 20, Height = 20, Source = PreviewFor(ControlPresets.Preview(entry)),
            Margin = new Thickness(0, 0, 12, 0) });
        panel.Children.Add(new TextBlock { Text = string.IsNullOrWhiteSpace(entry.Name) ? "New shortcut" : entry.Name,
            TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
        return panel;
    }

    private void SwitchTab(object sender, RoutedEventArgs e)
    {
        _tab = sender == MediaTab ? 1 : sender == SystemTab ? 2 : 0;
        Rebuild(0);
    }

    private void Rebuild(int index)
    {
        _updating = true;
        var available = Controls.Where(c => !Entries.Any(x => x.Kind == "control" && x.Target == c.Target));
        Preset.ItemsSource = available.Select(c => c.Name).Concat(LauncherPresets.Names).ToArray();
        Preset.SelectedItem = _tab == 0 ? "Custom shortcut" : available.FirstOrDefault()?.Name ?? "Custom shortcut";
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
        ShowText.Visibility = entry.Kind == "palette" || entry.Target == "media.mute" ? Visibility.Collapsed : Visibility.Visible;
        ShowText.Content = control && ControlPresets.HasValue(entry.Target) ? "Show live value on the Dock" : "Show name on the Dock";
        ShowText.IsChecked = entry.ShowLabel ?? (!control || ControlPresets.HasValue(entry.Target));
        Hint.Text = control ? "Automatic follows live icon changes. A custom icon stays fixed. Choosing an action already on this band swaps the two controls."
            : "Choose an installed app or browse for an .exe or .lnk. Changes apply to this Dock only.";
        Art.ItemsSource = control ? Icons.Keys.Prepend("Automatic") : Icons.Keys;
        Target.Text = entry.Target;
        Target.IsReadOnly = entry.Kind is "browser" or "palette";
        Kind.Text = entry.Kind switch
        {
            "control" => Controls.First(x => x.Target == entry.Target).Name + "  ·  Built-in action",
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
        Preview.Source = PreviewFor(ControlPresets.Preview(entry));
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
        Entries[Rows.SelectedIndex] = entry;
        ((ListBoxItem)Rows.SelectedItem).Content = Row(entry);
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
        if (sender == IconPath)
        {
            Preview.Source = PreviewFor(ControlPresets.Preview(Entries[Rows.SelectedIndex]));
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

    private void Save(object sender, RoutedEventArgs e)
    {
        try
        {
            for (int tab = 0; tab < _lists.Length; tab++)
            for (int i = 0; i < _lists[tab].Count; i++)
            {
                var entry = _lists[tab][i];
                var file = Environment.ExpandEnvironmentVariables(entry.Target);
                var problem = string.IsNullOrWhiteSpace(entry.Name) ? "Enter a display name."
                    : string.IsNullOrWhiteSpace(file) ? "Choose an installed app or shortcut."
                    : entry.Kind == "path" && (!Path.IsPathFullyQualified(file) || !File.Exists(file) ||
                        !(file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)))
                        ? "Choose an existing .exe or .lnk file."
                    : PreviewFor(ControlPresets.Preview(entry)) == null ? "Choose a readable icon." : null;
                if (problem != null)
                {
                    (tab == 0 ? MainTab : tab == 1 ? MediaTab : SystemTab).IsChecked = true;
                    Rows.SelectedIndex = i;
                    Status.Text = problem;
                    return;
                }
            }
            _store.Save(new LauncherConfiguration(3, _lists[0], _lists[1], _lists[2]), _snapshot);
            Close();
        }
        catch (Exception ex) { Status.Text = ex.Message; }
    }
}

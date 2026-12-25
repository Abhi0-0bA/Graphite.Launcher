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
    private readonly List<LauncherEntry> _entries;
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
        _entries = [.. store.Load()];
        if (store.Error != null) throw new InvalidDataException(store.Error);
        _snapshot = File.ReadAllText(store.FilePath);
        Preset.ItemsSource = LauncherPresets.Names;
        Preset.SelectedIndex = LauncherPresets.Names.Length - 1;
        Art.ItemsSource = Icons.Keys;
        Catalog.ItemsSource = new[] { new RegisteredApp("Finding installed apps…", "") };
        Rebuild(0);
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
        TargetResolver.ResolveMissing(_entries, _apps);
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
        panel.Children.Add(new Image { Width = 20, Height = 20, Source = PreviewFor(entry.IconPath),
            Margin = new Thickness(0, 0, 12, 0) });
        panel.Children.Add(new TextBlock { Text = string.IsNullOrWhiteSpace(entry.Name) ? "New shortcut" : entry.Name,
            TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
        return panel;
    }

    private void Rebuild(int index)
    {
        _updating = true;
        Rows.Items.Clear();
        foreach (var item in _entries) Rows.Items.Add(new ListBoxItem { Content = Row(item), Padding = new Thickness(9, 4, 9, 4), MinHeight = 41 });
        Rows.SelectedIndex = Math.Min(index, _entries.Count - 1);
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
        Down.IsEnabled = index >= 0 && index + 1 < _entries.Count;
        RemoveButton.IsEnabled = index >= 0;
        Empty.Visibility = index < 0 ? Visibility.Visible : Visibility.Collapsed;
        Details.Visibility = index < 0 ? Visibility.Collapsed : Visibility.Visible;
        if (index < 0) return;
        _updating = true;
        var entry = _entries[index];
        Heading.Text = string.IsNullOrEmpty(entry.Name) ? "New shortcut" : entry.Name;
        Label.Text = entry.Name;
        Target.Text = entry.Target;
        Target.IsReadOnly = entry.Kind is "browser" or "palette";
        Kind.Text = entry.Kind switch
        {
            "browser" => "Windows default browser",
            "palette" => "Command Palette search",
            "appId" => "Registered application",
            _ => "Executable or Windows shortcut",
        };
        Catalog.SelectedIndex = 0;
        if (entry.Kind == "appId" && entry.Target.Length > 0 &&
            _apps.FirstOrDefault(x => x.AppID == entry.Target) is { } app) Catalog.SelectedItem = app;
        IconPath.Text = entry.IconPath;
        Art.SelectedItem = Icons.FirstOrDefault(x => x.Value == entry.IconPath).Key ?? "Custom icon";
        Preview.Source = PreviewFor(entry.IconPath);
        _updating = false;
    }

    private void Update(LauncherEntry entry, bool display = true)
    {
        _entries[Rows.SelectedIndex] = entry;
        ((ListBoxItem)Rows.SelectedItem).Content = Row(entry);
        if (display) Display();
    }

    private void FieldsChanged(object sender, TextChangedEventArgs e)
    {
        if (_updating || Rows.SelectedIndex < 0) return;
        var item = _entries[Rows.SelectedIndex];
        var target = Target.Text.Trim();
        var kind = item.Kind;
        if (sender == Target && kind is ("appId" or "path"))
            kind = Path.IsPathFullyQualified(Environment.ExpandEnvironmentVariables(target)) ? "path" : "appId";
        Update(item with { Name = Label.Text.Trim(), Target = target, IconPath = IconPath.Text.Trim(), Kind = kind }, false);
        Heading.Text = Label.Text;
        if (sender == IconPath)
        {
            Preview.Source = PreviewFor(IconPath.Text.Trim());
            _updating = true;
            Art.SelectedItem = Icons.FirstOrDefault(x => x.Value == IconPath.Text.Trim()).Key ?? "Custom icon";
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
        var entry = LauncherPresets.Create((string)Preset.SelectedItem, _apps);
        _entries.Add(LauncherPresets.Unique(entry, _entries));
        Rebuild(_entries.Count - 1);
        Status.Text = entry.Target.Length == 0 ? "Choose an installed app or browse for a shortcut." : "Unsaved changes";
    }

    private void Move(int offset)
    {
        var index = Rows.SelectedIndex;
        var other = index + offset;
        if (index < 0 || other < 0 || other >= _entries.Count) return;
        (_entries[index], _entries[other]) = (_entries[other], _entries[index]);
        Rebuild(other);
        Status.Text = "Unsaved changes";
    }

    private void MoveUp(object sender, RoutedEventArgs e) => Move(-1);
    private void MoveDown(object sender, RoutedEventArgs e) => Move(1);
    private void Remove(object sender, RoutedEventArgs e)
    {
        var index = Rows.SelectedIndex;
        _entries.RemoveAt(index);
        Rebuild(index);
        Status.Text = "Removed from the list. Save to apply or cancel to undo.";
    }

    private void ChooseApp(object sender, SelectionChangedEventArgs e)
    {
        if (_updating || Rows.SelectedIndex < 0 || Catalog.SelectedItem is not RegisteredApp app || app.AppID.Length == 0) return;
        Update(_entries[Rows.SelectedIndex] with { Kind = "appId", Target = app.AppID, Name = app.Name });
        Status.Text = "Unsaved changes";
    }

    private void ChooseIcon(object sender, SelectionChangedEventArgs e)
    {
        if (_updating || Rows.SelectedIndex < 0 || Art.SelectedItem is not string name) return;
        if (name == "Custom icon") { BrowseIcon(sender, e); return; }
        Update(_entries[Rows.SelectedIndex] with { IconPath = Icons[name] });
        Status.Text = "Unsaved changes";
    }

    private void BrowseTarget(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog { Title = "Choose a launcher", DereferenceLinks = false,
            Filter = "Apps and shortcuts|*.exe;*.lnk" };
        if (picker.ShowDialog(this) != true) return;
        var item = _entries[Rows.SelectedIndex];
        Update(item with { Kind = "path", Target = picker.FileName,
            Name = string.IsNullOrWhiteSpace(item.Name) ? Path.GetFileNameWithoutExtension(picker.FileName) : item.Name });
        Status.Text = "Unsaved changes";
    }

    private void BrowseIcon(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog { Title = "Choose a Dock icon", Filter = "Icons and images|*.ico;*.png;*.jpg;*.jpeg" };
        if (picker.ShowDialog(this) != true) { Display(); return; }
        Update(_entries[Rows.SelectedIndex] with { IconPath = picker.FileName });
        Status.Text = "Unsaved changes";
    }

    private void Cancel(object sender, RoutedEventArgs e) => Close();

    private void Save(object sender, RoutedEventArgs e)
    {
        try
        {
            for (int i = 0; i < _entries.Count; i++)
            {
                var entry = _entries[i];
                var file = Environment.ExpandEnvironmentVariables(entry.Target);
                var problem = string.IsNullOrWhiteSpace(entry.Name) ? "Enter a display name."
                    : string.IsNullOrWhiteSpace(file) ? "Choose an installed app or shortcut."
                    : entry.Kind == "path" && (!Path.IsPathFullyQualified(file) || !File.Exists(file) ||
                        !(file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)))
                        ? "Choose an existing .exe or .lnk file."
                    : PreviewFor(entry.IconPath) == null ? "Choose a readable icon." : null;
                if (problem != null)
                {
                    Rows.SelectedIndex = i;
                    Status.Text = problem;
                    return;
                }
            }
            _store.Save(new LauncherConfiguration(2, _entries), _snapshot);
            Close();
        }
        catch (Exception ex) { Status.Text = ex.Message; }
    }
}

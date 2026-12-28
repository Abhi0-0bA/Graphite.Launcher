// Publisher: Abhiraj Singh
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using GraphiteLauncher.Bands;
using GraphiteLauncher.Services;

namespace GraphiteLauncher.Editor;

[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1001", Justification = "The Closed event and explicit stop release the optional live tray session.")]
internal sealed partial class TrayWindow : Window
{
    private static TrayWindow? _active;
    private static ManagedTraySession? _persistentLive;
    private TrayEntry[] _entries = [];
    private readonly ObservableCollection<TrayEntry> _visible = [];
    private bool _busy;
    private long _nativeMenuUntil;
    private int _generation;
    private ManagedTraySession? _live;
    private readonly bool _autoStart;
    private readonly TaskbarHiderService? _hider;
    private readonly DispatcherTimer _pauseRefresh = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly DispatcherTimer _liveRefresh = new() { Interval = TimeSpan.FromSeconds(1) };

    internal TrayWindow(bool autoStart = false, TaskbarHiderService? hider = null)
    {
        _autoStart = autoStart;
        _hider = hider;
        InitializeComponent();
        OriginalColors.IsEnabled = Artwork.GraphiteIcons.Coloured;
        FlyoutAppearance.Style((Border)Content);
        _pauseRefresh.Tick += (_, _) => SyncPause();
        SyncPause();
        _pauseRefresh.Start();
        Rows.ItemsSource = _visible;
        PreviewKeyDown += OnKey;
        ContentRendered += FirstRender;
        _ = new FlyoutLifetime(this, () => _busy || Environment.TickCount64 < _nativeMenuUntil);
        _liveRefresh.Tick += (_, _) => RefreshLive();
        Closed += (_, _) => { _pauseRefresh.Stop(); _generation++; StopLive(); if (_active == this) _active = null; };
    }

    private void FirstRender(object? sender, EventArgs e)
    {
        ContentRendered -= FirstRender;
        Activate();
        Search.Focus();
        if (_autoStart) StartLive();
        else Refresh(this, new RoutedEventArgs());
    }

    internal static void Open(bool autoStart, TaskbarHiderService hider)
    {
        if (_active != null) { if (!_active._busy) _active.Close(); return; }
        var window = new TrayWindow(autoStart, hider);
        _active = window;
        QuickPanelWindow.CloseActive();
        FlyoutLifetime.Position(window);
        window.Show();
    }

    internal static bool TryActivate(Models.LauncherEntry entry)
    {
        if (entry.Kind is not ("path" or "appId")) return false;
        return Desktop.Dispatcher.Invoke(() =>
        {
            var live = _persistentLive ?? _active?._live;
            if (live == null) return false;
            try { return live.Activate(entry); }
            catch (Exception) { return false; }
        });
    }

    internal static void CloseActive()
    {
        if (System.Threading.Volatile.Read(ref _active) is not null)
            Desktop.Dispatcher.Invoke(() => _active?.Close());
    }

    // Called on the shared UI dispatcher on preference disable or provider exit.
    internal static void StopPersistent()
    {
        if (_persistentLive is null) return;
        if (_active is { } window && ReferenceEquals(window._live, _persistentLive))
        {
            window.StopLive(disposePersistent: true);
            window.Refresh(window, new RoutedEventArgs());
            return;
        }
        var session = _persistentLive;
        _persistentLive = null;
        try { session.Dispose(); } catch (Exception) { }
    }

    private async void Refresh(object sender, RoutedEventArgs e)
    {
        if (_live is not null) { RefreshLive(); return; }
        int current = ++_generation;
        Status.Text = "Refreshing…";
        try
        {
            bool white = Artwork.GraphiteIcons.Coloured && OriginalColors.IsChecked != true;
            var result = await Task.Run(() =>
            {
                var snapshot = TrayCatalog.Read();
                if (white)
                {
                    for (int i = 0; i < snapshot.Entries.Length; i++)
                        if (snapshot.Entries[i].Icon is System.Windows.Media.Imaging.BitmapSource image)
                            snapshot.Entries[i] = snapshot.Entries[i] with { Icon = ManagedTraySession.WhiteIcon(image) };
                }
                return snapshot;
            });
            if (_generation != current) return;
            Display(result.Entries);
            Status.Text = result.Origin switch
            {
                TrayCatalog.Source.Running => "Running apps with saved tray icons",
                TrayCatalog.Source.Saved => "Saved icons only. Some apps may be offline.",
                _ => "Snapshot only. Start live tray for native icon actions.",
            };
        }
        catch (Exception)
        {
            if (_generation != current) return;
            Display([]);
            Status.Text = "Windows could not read the tray. Press F5 to retry.";
        }
    }

    private void ToggleLive(object sender, RoutedEventArgs e)
    {
        if (_live is not null)
        {
            StopLive(disposePersistent: true);
            Refresh(sender, e);
            return;
        }
        StartLive();
    }

    private void StartLive()
    {
        _generation++;
        try
        {
            _live = _autoStart ? (_persistentLive ??= new ManagedTraySession()) : new ManagedTraySession();
            LiveAction.Content = "Stop live tray";
            OriginalColors.IsEnabled = true;
            _liveRefresh.Start();
            RefreshLive();
        }
        catch (Exception ex)
        {
            StopLive(disposePersistent: true);
            Display([]);
            Status.Text = "ManagedShell unavailable: " + ex.Message;
        }
    }

    private void StopLive(bool disposePersistent = false)
    {
        _liveRefresh.Stop();
        var session = _live;
        _live = null;
        try
        {
            if (session is not null && ReferenceEquals(session, _persistentLive))
            {
                if (disposePersistent) { _persistentLive = null; session.Dispose(); }
            }
            else session?.Dispose();
        }
        catch (Exception) { /* Closing should not leave the Graphite window open. */ }
        LiveAction.Content = "Start experimental live tray";
        OriginalColors.IsEnabled = Artwork.GraphiteIcons.Coloured;
    }

    private void ChangeColors(object sender, RoutedEventArgs e) => Refresh(sender, e);

    private void RefreshLive()
    {
        if (_live is null) return;
        try
        {
            var entries = _live.Read(OriginalColors.IsChecked == true);
            if (!_entries.SequenceEqual(entries)) Display(entries);
            Status.Text = entries.Length == 0 ? "Waiting for apps to register their tray icons…" :
                "Experimental live tray · Right-click for app menu · Esc to close";
        }
        catch (Exception ex)
        {
            StopLive(disposePersistent: true);
            Display([]);
            Status.Text = "Live tray stopped: " + ex.Message;
        }
    }

    internal void Display(TrayEntry[] entries)
    {
        _entries = entries;
        UpdateRows(preserveViewport: true);
    }

    private void Filter(object sender, RoutedEventArgs e) => UpdateRows(preserveViewport: false);

    internal ScrollViewer? Viewport => FindViewport(Rows);

    private static ScrollViewer? FindViewport(DependencyObject parent)
    {
        if (parent is ScrollViewer viewer) return viewer;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            if (FindViewport(VisualTreeHelper.GetChild(parent, i)) is { } child) return child;
        return null;
    }

    private void UpdateRows(bool preserveViewport)
    {
        var selected = Rows.SelectedItem as TrayEntry;
        var query = Search.Text.Trim();
        Hint.Visibility = Search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        var items = _entries.Where(x => x.Matches(query)).ToArray();
        if (!_visible.SequenceEqual(items))
        {
            var viewer = preserveViewport ? Viewport : null;
            double offset = viewer?.VerticalOffset ?? 0;
            // Keep the collection and existing row containers alive across tray updates.
            for (int i = 0; i < items.Length; i++)
            {
                var item = items[i];
                int existing = i;
                while (existing < _visible.Count && !_visible[existing].SameIcon(item)) existing++;
                if (existing == _visible.Count) _visible.Insert(i, item);
                else
                {
                    if (existing != i) _visible.Move(existing, i);
                    if (_visible[i] != item) _visible[i] = item;
                }
            }
            while (_visible.Count > items.Length) _visible.RemoveAt(_visible.Count - 1);
            var previous = selected is null ? -1 : Array.FindIndex(items, selected.SameIcon);
            int index = items.Length == 0 ? -1 : Math.Max(previous, 0);
            if (Rows.SelectedIndex != index) Rows.SelectedIndex = index;
            if (viewer is not null)
            {
                Rows.UpdateLayout();
                viewer.ScrollToVerticalOffset(offset);
                Rows.UpdateLayout();
            }
            else if (!preserveViewport && items.Length > 0) Rows.ScrollIntoView(Rows.SelectedItem);
        }
        Empty.Visibility = items.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        Empty.Text = query.Length == 0 ? "No tray icons found. Check that Explorer is running and press F5." : "No matching icons";
        MenuAction.IsEnabled = items.Length != 0 && _live is not null;
        OpenAction.IsEnabled = items.Length != 0;
    }

    internal void MoveSelection(int delta)
    {
        if (Rows.Items.Count == 0) return;
        Rows.SelectedIndex = Math.Clamp(Rows.SelectedIndex + delta, 0, Rows.Items.Count - 1);
        Rows.ScrollIntoView(Rows.SelectedItem);
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.Escape) Close();
        else if (e.Key == Key.F5) Refresh(sender, e);
        else if (e.Key == Key.Enter && Keyboard.FocusedElement is not Button) Run(false);
        else if (e.Key == Key.Apps || (key == Key.F10 && Keyboard.Modifiers == ModifierKeys.Shift)) Run(true);
        else if (key is Key.Down or Key.Up) MoveSelection(key == Key.Down ? 1 : -1);
        else return;
        e.Handled = true;
    }

    private void OnRow(MouseButtonEventArgs e, bool menu)
    {
        if (e.OriginalSource is not DependencyObject origin ||
            ItemsControl.ContainerFromElement(Rows, origin) is not ListBoxItem row) return;
        Rows.SelectedItem = row.Content;
        e.Handled = true;
        Run(menu);
    }

    private void OpenSelected(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left) OnRow(e, false);
    }
    private void MenuSelected(object sender, MouseButtonEventArgs e) => OnRow(e, true);
    private void Launch(object sender, RoutedEventArgs e) => Run(false);
    private void Context(object sender, RoutedEventArgs e) => Run(true);
    private void QuitGraphite(object sender, RoutedEventArgs e)
    {
        Close();
        LauncherSession.Current?.RequestQuit();
    }

    private void QuitAll(object sender, RoutedEventArgs e)
    {
        Close();
        LauncherSession.Current?.RequestQuit(true);
    }

    private void SyncPause()
    {
        var paused = _hider?.PauseState;
        PauseTaskbar.IsChecked = paused == true;
        PauseTaskbar.IsEnabled = paused.HasValue && !TaskbarHiderService.LegacyRunning();
        PauseTaskbar.ToolTip = PauseTaskbar.IsEnabled ? "Show the Windows taskbar for five minutes or resume hiding now"
            : "Enable the built-in Taskbar hider in General first";
    }

    private void Toggle(object sender, RoutedEventArgs e)
    {
        _hider?.TogglePause();
        SyncPause();
        Status.Text = PauseTaskbar.IsChecked == true ? "Taskbar visible for five minutes." : "Taskbar hiding resumed.";
    }

    private async void Run(bool menu)
    {
        if (_busy || Rows.SelectedItem is not TrayEntry entry) return;
        if (_live is not null)
        {
            try
            {
                if (menu) _nativeMenuUntil = Environment.TickCount64 + 200;
                if (!_live.Invoke(entry, menu)) Status.Text = "Icon no longer available. Refresh with F5.";
            }
            catch (Exception ex) { Status.Text = "Icon action failed: " + ex.Message; }
            return;
        }
        if (menu) { Status.Text = "Start experimental live tray for original app menus."; return; }
        _generation++;
        _busy = true;
        Hide();
        bool opened;
        try { opened = await Task.Run(() => TrayMenu.Run(entry, menu)); }
        catch (Exception) { opened = false; }
        _busy = false;
        if (opened) { Close(); return; }
        Status.Text = "No existing app window found. Start experimental live tray for direct icon actions.";
        Show();
        Activate();
        Search.Focus();
    }
}


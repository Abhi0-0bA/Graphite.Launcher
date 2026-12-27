// Publisher: Abhiraj Singh
using System;
using GraphiteLauncher.Bands;
using GraphiteLauncher.Editor;
using System.Threading;
using System.IO;
using System.Linq;
using GraphiteLauncher.Services;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace GraphiteLauncher;

public partial class GraphiteLauncherCommandsProvider : CommandProvider
{
    private volatile bool _disposed;
    private readonly FileSystemWatcher? _watcher;
    private readonly Timer _reloadTimer;
    private readonly Lock _reloadLock = new();
    private readonly ListItem _configure;
    private readonly DockInteraction _interaction;
    private readonly MediaBand _media = new();
    private readonly RunningBand _running;
    private readonly SystemBand _system = new();
    private readonly ConfigurationStore _store = new(GetConfigurationPath());
    private readonly GraphiteLauncherPage _page;
    private readonly WrappedDockItem _band;
    private readonly ICommandItem[] _commands;
    private ListItem[] _launchers = [];

    public GraphiteLauncherCommandsProvider()
    {
        _running = new RunningBand(_store.FilePath);
        DisplayName = "Graphite Launcher";
        Id = "org.graphite.launcher";
        Icon = IconHelpers.FromRelativePath("Assets/Graphite/Graphite.ico");
        _page = new GraphiteLauncherPage();
        _band = new WrappedDockItem([], Id + ".dock", "Graphite Launcher: Main Applications") { Icon = Icon };
        var configure = new AnonymousCommand(() =>
        {
            _ = Desktop.Dispatcher.InvokeAsync(() => LauncherWindow.Open(_store.FilePath, modal: false));
        }) { Name = "Configure Graphite Launcher", Id = Id + ".configure", Icon = new IconInfo("\uE713") };
        _configure = new ListItem(configure) { Title = configure.Name, Subtitle = "Edit Graphite bands, widgets and preferences" };
        _commands = [new CommandItem(_page) { Title = DisplayName }, _configure];
        bool firstRun = !File.Exists(_store.FilePath);
        Reload();
        if (_store.Error == null && (firstRun || _launchers.Any(x => x.Command is LaunchApplicationCommand { Missing: true }) ||
            _store.Media.Concat(_store.SystemInfo).Any(x => x.Kind == "appId" && string.IsNullOrWhiteSpace(x.Target))))
            _ = System.Threading.Tasks.Task.Run(() => DiscoverApps(firstRun));
        _interaction = new DockInteraction(_media);
        _reloadTimer = new Timer(_ => Reload());
        var folder = Path.GetDirectoryName(_store.FilePath)!;
        if (Directory.Exists(folder))
        {
            _watcher = new FileSystemWatcher(folder, Path.GetFileName(_store.FilePath));
            _watcher.Renamed += ScheduleReload;
            _watcher.Created += ScheduleReload;
            _watcher.Changed += ScheduleReload;
            _watcher.EnableRaisingEvents = true;
        }
    }

    private void DiscoverApps(bool firstRun)
    {
        try
        {
            var catalog = AppDiscovery.Discover();
            if (_disposed || catalog.Count == 0) return;
            var original = File.ReadAllText(_store.FilePath);
            var config = System.Text.Json.JsonSerializer.Deserialize(original, Models.LauncherJsonContext.Default.LauncherConfiguration)!;
            if (firstRun && config.Launchers.SequenceEqual(LauncherPresets.Defaults([])))
                config = config with { Launchers = LauncherPresets.Defaults(catalog) };
            else
            {
                bool changed = TargetResolver.ResolveMissing(config.Launchers, catalog);
                if (config.Media != null) changed |= TargetResolver.ResolveMissing(config.Media, catalog);
                if (config.SystemInfo != null) changed |= TargetResolver.ResolveMissing(config.SystemInfo, catalog);
                if (!changed) return;
            }
            new ConfigurationStore(_store.FilePath).Save(config, original);
            var updated = System.Text.Json.JsonSerializer.Serialize(config, Models.LauncherJsonContext.Default.LauncherConfiguration);
            _ = Desktop.Dispatcher.InvokeAsync(() => LauncherWindow.CatalogUpdated(original, updated, config));
            Reload();
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
    }

    private void ScheduleReload(object sender, FileSystemEventArgs e)
    {
        try { _reloadTimer.Change(350, Timeout.Infinite); }
        catch (ObjectDisposedException) { }
    }

    internal static string GetConfigurationPath()
    {
        string root;
        try { root = Windows.Storage.ApplicationData.Current.LocalFolder.Path; }
        catch (Exception) { root = Path.Combine(Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData), "GraphiteLauncher"); }
        return Path.Combine(root, "launchers.json");
    }

    private void Reload(bool resolveMissingTargets = false)
    {
        lock (_reloadLock) { if (!_disposed) ReloadCore(resolveMissingTargets); }
    }

    private void ReloadCore(bool resolveMissingTargets)
    {
        var entries = _store.Load(resolveMissingTargets, deferDiscovery: !resolveMissingTargets);
        if (_store.Error is null)
        {
            NotificationSenders.Apply(_store.Senders);
            _launchers = _store.MainWithEditor(entries).Select(entry => BandLayout.App(entry, _store, "app")).ToArray();
            _media.Configure(_store);
            _system.Configure(_store);
            _band.Items = _launchers;
            _running.Enable(_store.RunningApps);
            _ = Desktop.Dispatcher.InvokeAsync(() =>
            {
                if (_disposed) return;
                System.Windows.Media.RenderOptions.ProcessRenderMode = _store.HardwareAcceleration
                    ? System.Windows.Interop.RenderMode.Default : System.Windows.Interop.RenderMode.SoftwareOnly;
                DesktopWidgets.Apply(_store, entries, _media);
                NotificationBanners.Sync();
                HotkeyService.Apply(_store.Hotkeys);
            });
        }

        var edit = new EditConfigurationCommand(_store.FilePath);

        var reload = new AnonymousCommand(() => Reload(resolveMissingTargets: true))
        { Name = "Reload launchers", Icon = new IconInfo("\uE72C"), Result = CommandResult.KeepOpen(), Id = Id + ".reload" };
        // Search results keep their readable names even when Dock labels are off.
        var results = _launchers.Select(item => new ListItem(item.Command!) { Icon = item.Icon });
        _page.SetItems([_configure, .. results,
            new ListItem(edit) { Subtitle = "Add, remove, reorder, or change icons in launchers.json" },
            new ListItem(reload) { Subtitle = _store.Error ?? "Apply saved changes and retry detection of missing app targets" }]);
    }

    internal void SetTaskbar(bool hidden) => _system.SetTaskbar(hidden);

    public override ICommandItem[] TopLevelCommands() => _commands;
    public override ICommandItem[] GetDockBands() => _disposed ? [] : _running.Enabled
        ? [_band, _media.Band, _system.Band, _running.Band] : [_band, _media.Band, _system.Band];
    public override void Dispose()
    {
        lock (_reloadLock)
        {
            if (_disposed) return;
            _disposed = true;
        }
        Desktop.Dispatcher.Invoke(() =>
        {
            DesktopWidgets.Stop();
            NotificationBanners.Stop();
            HotkeyService.Stop();
            TrayWindow.CloseActive();
        });
        _watcher?.Dispose();
        _reloadTimer.Dispose();
        _interaction.Dispose();
        _running.Dispose();
        _media.Dispose();
        _system.Dispose();
        // Notify existing Dock views before releasing the COM server.
        _band.Items = [];
        _media.Band.Items = [];
        _system.Band.Items = [];
        base.Dispose();
        GC.SuppressFinalize(this);
    }
    public override ICommandItem? GetCommandItem(string id) =>
        GetDockBands().Concat(_running.Band.Items).Concat(_media.Band.Items).Concat(_system.Band.Items).Concat(_launchers).Append(_system.DeviceDetails)
            .FirstOrDefault(x => x.Command?.Id == id) ??
        _commands.FirstOrDefault(x => x.Command?.Id == id);
}

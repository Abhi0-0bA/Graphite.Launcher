using System;
using GraphiteLauncher.Bands;
using System.IO;
using System.Linq;
using GraphiteLauncher.Services;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace GraphiteLauncher;

public partial class GraphiteLauncherCommandsProvider : CommandProvider
{
    private readonly DockInteraction _interaction;
    private readonly MediaBand _media = new();
    private readonly SystemBand _system = new();
    private readonly ConfigurationStore _store = new(GetConfigurationPath());
    private readonly GraphiteLauncherPage _page;
    private readonly WrappedDockItem _band;
    private readonly ICommandItem[] _commands;
    private ListItem[] _launchers = [];

    public GraphiteLauncherCommandsProvider()
    {
        DisplayName = "Graphite Launcher";
        Id = "org.graphite.launcher";
        Icon = IconHelpers.FromRelativePath("Assets/Graphite/Terminal.ico");
        _page = new GraphiteLauncherPage();
        _band = new WrappedDockItem([], Id + ".dock", "Graphite Launcher: Main Applications") { Icon = Icon };
        _commands = [new CommandItem(_page) { Title = DisplayName }];
        Reload();
        _interaction = new DockInteraction(_media);
    }

    private static string GetConfigurationPath()
    {
        string root;
        try { root = Windows.Storage.ApplicationData.Current.LocalFolder.Path; }
        catch (Exception) { root = Path.Combine(Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData), "GraphiteLauncher"); }
        return Path.Combine(root, "launchers.json");
    }

    private void Reload(bool resolveMissingTargets = false)
    {
        var entries = _store.Load(resolveMissingTargets);
        if (_store.Error is null)
        {
            _launchers = entries.Select(entry =>
            {
                var command = new LaunchApplicationCommand(entry, _store);
                return new ListItem(command) { Title = entry.Kind == "palette" ? DockInteraction.PaletteTitle : entry.Name, Subtitle = entry.Kind == "palette" ? entry.Name : "", Icon = command.Icon };
            }).ToArray();
            _band.Items = _launchers;
        }

        var edit = new EditConfigurationCommand(_store.FilePath);

        var reload = new AnonymousCommand(() => Reload(resolveMissingTargets: true))
        { Name = "Reload launchers", Icon = new IconInfo("\uE72C"), Result = CommandResult.KeepOpen(), Id = Id + ".reload" };
        _page.SetItems([.. _launchers,
            new ListItem(edit) { Subtitle = "Add, remove, reorder, or change icons in launchers.json" },
            new ListItem(reload) { Subtitle = _store.Error ?? "Apply saved changes and retry detection of missing app targets" }]);
    }

    public override ICommandItem[] TopLevelCommands() => _commands;
    public override ICommandItem[] GetDockBands() => [_band, _media.Band, _system.Band];
    public override void Dispose()
    {
        _interaction.Dispose();
        _media.Dispose();
        _system.Dispose();
        base.Dispose();
        GC.SuppressFinalize(this);
    }
    public override ICommandItem? GetCommandItem(string id) =>
        GetDockBands().Concat(_media.Band.Items).Concat(_system.Band.Items).Concat(_launchers).Append(_system.DeviceDetails)
            .FirstOrDefault(x => x.Command?.Id == id) ??
        _commands.FirstOrDefault(x => x.Command?.Id == id);
}

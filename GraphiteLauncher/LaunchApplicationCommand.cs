// Publisher: Abhiraj Singh
using System;
using GraphiteLauncher.Artwork;
using System.Linq;
using GraphiteLauncher.Models;
using GraphiteLauncher.Services;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace GraphiteLauncher;

internal sealed partial class LaunchApplicationCommand : InvokableCommand
{
    private readonly string _prefix;
    private LauncherEntry _entry;
    private readonly ConfigurationStore _store;

    public LaunchApplicationCommand(LauncherEntry entry, ConfigurationStore store, string prefix = "app")
    {
        _prefix = prefix;
        _entry = entry;
        _store = store;
        Id = "org.graphite.launcher." + prefix + "." + entry.Id;
        Name = entry.Name;
        Icon = entry.Kind == "editor" || entry.IconPath == "graphite:app"
            ? DockIconFile.Create(Bands.RunningBand.ArtworkFor(new(entry, null)))
            : GraphiteIcons.For(entry.IconPath);
    }

    internal bool Missing => _entry.Kind == "appId" && string.IsNullOrWhiteSpace(_entry.Target);

    public override ICommandResult Invoke()
    {
        try
        {
            if (_entry.Kind == "editor")
            {
                _ = Editor.Desktop.Dispatcher.InvokeAsync(() => Editor.LauncherWindow.Open(_store.FilePath, false));
                return CommandResult.Dismiss();
            }
            if (_entry.Kind == "palette")
            {
                Bands.BandCommand.Open("x-cmdpal://");
                return CommandResult.KeepOpen();
            }
            if (_entry.Kind == "appId" && string.IsNullOrWhiteSpace(_entry.Target))
            {
                // A pinned command may outlive the list that originally created it.
                var apps = _store.Load(explicitRetry: true);
                var current = (_prefix switch { "media.app" => _store.Media, "system.app" => _store.SystemInfo, _ => apps }).FirstOrDefault(x => x.Id == _entry.Id);
                if (current is null)
                    return CommandResult.ShowToast(_store.Error ?? "Launcher removed. Reload Graphite Launcher.");
                _entry = current;
            }
            var launch = _entry.Kind == "browser" ? _entry with { Kind = "path", Target = LauncherPresets.BrowserPath() } : _entry;
            if (!WindowFocus.TryFocus(launch) && !Editor.TrayWindow.TryActivate(launch))
                ApplicationLauncher.Launch(launch);
            return CommandResult.Dismiss();
        }
        catch (Exception ex) { return CommandResult.ShowToast($"{_entry.Name}: {ex.Message}"); }
    }
}

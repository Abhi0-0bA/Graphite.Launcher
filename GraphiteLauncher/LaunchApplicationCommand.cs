using System;
using System.IO;
using System.Linq;
using GraphiteLauncher.Models;
using GraphiteLauncher.Services;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace GraphiteLauncher;

internal sealed partial class LaunchApplicationCommand : InvokableCommand
{
    private LauncherEntry _entry;
    private readonly ConfigurationStore _store;

    public LaunchApplicationCommand(LauncherEntry entry, ConfigurationStore store)
    {
        _entry = entry;
        _store = store;
        Id = "org.graphite.launcher.app." + entry.Id;
        Name = entry.Name;
        var path = Environment.ExpandEnvironmentVariables(entry.IconPath);
        if (!Path.IsPathRooted(path)) path = Path.Combine(AppContext.BaseDirectory, path);
        Icon = File.Exists(path) ? new IconInfo(path) : new IconInfo("\uE756");
    }

    public override ICommandResult Invoke()
    {
        try
        {
            if (_entry.Kind == "appId" && string.IsNullOrWhiteSpace(_entry.Target))
            {
                // A pinned command may outlive the list that originally created it.
                var current = _store.Load(explicitRetry: true).FirstOrDefault(x => x.Id == _entry.Id);
                if (current is null)
                    return CommandResult.ShowToast(_store.Error ?? "Launcher removed. Reload Graphite Launcher.");
                _entry = current;
            }
            ApplicationLauncher.FocusOrLaunch(_entry, WindowFocus.TryFocus, ApplicationLauncher.Launch);
            return CommandResult.Dismiss();
        }
        catch (Exception ex) { return CommandResult.ShowToast($"{_entry.Name}: {ex.Message}"); }
    }
}

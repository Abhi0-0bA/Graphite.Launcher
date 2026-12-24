using System;
using System.IO;
using GraphiteLauncher.Models;
using GraphiteLauncher.Services;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace GraphiteLauncher;

internal sealed partial class LaunchApplicationCommand : InvokableCommand
{
    private readonly LauncherEntry _entry;

    public LaunchApplicationCommand(LauncherEntry entry)
    {
        _entry = entry;
        Id = "org.graphite.launcher.app." + entry.Id;
        Name = entry.Name;
        var path = Environment.ExpandEnvironmentVariables(entry.IconPath);
        if (!Path.IsPathRooted(path)) path = Path.Combine(AppContext.BaseDirectory, path);
        Icon = File.Exists(path) ? new IconInfo(path) : new IconInfo("\uE756");
    }

    public override ICommandResult Invoke()
    {
        try { ApplicationLauncher.Launch(_entry); return CommandResult.Dismiss(); }
        catch (Exception ex) { return CommandResult.ShowToast($"{_entry.Name}: {ex.Message}"); }
    }
}

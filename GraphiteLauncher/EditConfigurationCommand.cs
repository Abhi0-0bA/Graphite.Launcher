// Publisher: Abhiraj Singh
using System;
using System.Diagnostics;
using System.IO;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace GraphiteLauncher;

internal sealed partial class EditConfigurationCommand : InvokableCommand
{
    private readonly string _filePath;

    public EditConfigurationCommand(string filePath)
    {
        _filePath = filePath;
        Id = "org.graphite.launcher.edit";
        Name = "Edit launchers";
        Icon = new IconInfo("\uE70F");
    }

    public override ICommandResult Invoke()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
            var notepad = Path.Combine(Environment.SystemDirectory, "notepad.exe");
            var info = new ProcessStartInfo(notepad) { UseShellExecute = false };
            info.ArgumentList.Add(_filePath);
            Process.Start(info)?.Dispose();
            return CommandResult.Dismiss();
        }
        catch (Exception ex) { return CommandResult.ShowToast($"Unable to open configuration: {ex.Message}"); }
    }
}

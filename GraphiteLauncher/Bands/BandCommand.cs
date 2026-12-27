// Publisher: Abhiraj Singh
using System;
using GraphiteLauncher.Artwork;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace GraphiteLauncher.Bands;

// Toolkit ListItem otherwise substitutes Command.Name for an empty title.
// The compact Dock only collapses its text column for an actual empty string.
internal sealed partial class DockListItem(ICommand command) : ListItem(command)
{
    public override string Title
    {
        get;
        set => SetProperty(ref field, string.IsNullOrWhiteSpace(value) ? string.Empty : value);
    } = string.Empty;
}

internal sealed partial class BandCommand : InvokableCommand
{
    private readonly Action _invoke;
    internal string Glyph { get; }
    internal Func<string>? Message { get; set; }
    internal BandCommand(string id, string name, string glyph, Action invoke)
    {
        Id = "org.graphite.launcher." + id;
        Name = name;
        Glyph = glyph;
        Icon = GraphiteIcons.For("graphite:" + glyph);
        _invoke = invoke;
    }

    public override ICommandResult Invoke()
    {
        try { _invoke(); return Message is null ? CommandResult.Dismiss() : CommandResult.ShowToast(Message()); }
        catch (Exception ex) { return CommandResult.ShowToast($"{Name}: {ex.Message}"); }
    }

    internal static ListItem Button(string id, string name, string glyph, Action invoke, string title = "")
    {
        var command = new BandCommand(id, name, glyph, invoke);
        return new DockListItem(command) { Title = title, Icon = command.Icon, Subtitle = name };
    }

    internal static void Open(string uri) =>
        Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true })?.Dispose();

    // Both supported builds (x64, ARM64) use the 40-byte Windows INPUT layout.
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    private struct Input
    {
        [FieldOffset(0)] internal uint Type;
        [FieldOffset(8)] internal ushort Key;
        [FieldOffset(12)] internal uint Flags;
    }

    [LibraryImport("user32")]
    private static unsafe partial uint SendInput(uint count, Input* inputs, int size);

    internal static unsafe void Press(ushort key, bool windows = false)
    {
        Input* keys = stackalloc Input[4];
        int count = 0;
        if (windows) keys[count++] = new Input { Type = 1, Key = 0x5B };
        keys[count++] = new Input { Type = 1, Key = key };
        keys[count++] = new Input { Type = 1, Key = key, Flags = 2 };
        if (windows) keys[count++] = new Input { Type = 1, Key = 0x5B, Flags = 2 };
        if (SendInput((uint)count, keys, sizeof(Input)) != count)
            throw new InvalidOperationException("Windows could not send this shortcut.");
    }
}

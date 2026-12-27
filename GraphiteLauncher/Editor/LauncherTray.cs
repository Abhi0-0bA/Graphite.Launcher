// Publisher: Abhiraj Singh
using System;
using System.Drawing;
using System.IO;
using GraphiteLauncher.Services;
using Forms = System.Windows.Forms;

namespace GraphiteLauncher.Editor;

internal sealed class LauncherTray : IDisposable
{
    private readonly Icon _icon = new(Path.Combine(AppContext.BaseDirectory, "Assets", "Graphite", "Graphite.ico"), 32, 32);
    private readonly Forms.ContextMenuStrip _menu = new();
    private readonly Forms.NotifyIcon _tray;

    internal LauncherTray(LauncherSession session)
    {
        _menu.Items.Add("Open Graphite Launcher", null, (_, _) => session.Show());
        _menu.Items.Add("Quit Graphite Launcher", null, (_, _) => session.RequestQuit());
        _menu.Items.Add(new Forms.ToolStripSeparator());
        _menu.Items.Add("Force quit Graphite, Command Palette and PowerToys…", null, (_, _) => session.RequestQuit(true));
        _tray = new Forms.NotifyIcon { Text = "Graphite Launcher", Icon = _icon, ContextMenuStrip = _menu, Visible = true };
        _tray.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) session.Show(); };
    }

    public void Dispose()
    {
        _tray.Visible = false;
        _tray.Dispose();
        _menu.Dispose();
        _icon.Dispose();
    }
}

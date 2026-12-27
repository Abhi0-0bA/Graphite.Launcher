// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.
// Graphite Launcher publisher: Abhiraj Singh

using Microsoft.CommandPalette.Extensions;
using Shmuelie.WinRTServer;
using Shmuelie.WinRTServer.CsWinRT;
using System;
using System.Threading;
using GraphiteLauncher.Editor;
using GraphiteLauncher.Services;

namespace GraphiteLauncher;

public class Program
{
    [MTAThread]
    public static void Main(string[] args)
    {
        // Establish the CPU path before the UI dispatcher or any WPF surfaces start.
        Rendering.Apply(false);
#if DEBUG
        if (args is ["--check-features"])
        {
            Desktop.Dispatcher.Invoke(DesktopChecks.CheckFeatures);
            return;
        }
        if (args is ["--check-desktop"])
        {
            DesktopChecks.Run();
            return;
        }
#endif
        if (args is ["--repair-dock"])
        {
            Desktop.Dispatcher.Invoke(LauncherWindow.ConfirmDockRepair);
            return;
        }

        bool fromHost = args.Length > 0 && args[0] == "-RegisterProcessAsComServer";
        using var session = new LauncherSession();
        if (!session.Primary)
        {
            if (!fromHost) session.Show();
            return;
        }
        if (LauncherSession.Suppressed(fromHost)) return;

        // Register even when the Start menu activated us first. COM activation
        // can then use the same factory without launching another provider.
        var server = new ComServer();
        using var extension = new GraphiteLauncher();
        session.Attach(extension.SetTaskbar);
        server.RegisterClass<GraphiteLauncher, IExtension>(() => extension);
        LauncherTray? tray = null;
        try
        {
            server.Start();
            tray = Desktop.Dispatcher.Invoke(() => new LauncherTray(session));
            if (!fromHost) session.Show();
            session.Wait();
        }
        finally
        {
            extension.Shutdown();
            Desktop.Dispatcher.Invoke(() =>
            {
                QuickPanelWindow.CloseActive();
                LauncherWindow.CloseActive();
                tray?.Dispose();
            });
            server.Stop();
            server.UnsafeDispose();
        }
    }
}

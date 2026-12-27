// Publisher: Abhiraj Singh
using System;
using System.IO;
using System.Linq;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using GraphiteLauncher.Editor;

namespace GraphiteLauncher.Services;

// The command provider, tray icon and editor all live in one session process.
// Create the wake event first, so a second launch cannot race initialisation.
internal sealed class LauncherSession : IDisposable
{
    private const string Prefix = @"Local\Graphite.Launcher.25b4b8d6.";
    private readonly EventWaitHandle _show;
    private readonly Mutex _instance;
    private readonly ManualResetEvent _stop = new(false);
    internal bool Primary { get; }
    internal static LauncherSession? Current { get; private set; }
    internal bool Quitting { get; private set; }

    internal LauncherSession(string prefix = Prefix)
    {
        _show = new EventWaitHandle(false, EventResetMode.AutoReset, prefix + "Show");
        _instance = new Mutex(false, prefix + "Owner");
        try { Primary = _instance.WaitOne(0); }
        catch (AbandonedMutexException) { Primary = true; }
    }

    internal void Show() => _show.Set();
    internal Action<bool>? SetTaskbar { get; private set; }
    internal void Attach(Action<bool> setTaskbar)
    {
        SetTaskbar = setTaskbar;
        Current = this;
    }

    internal void Wait()
    {
        while (WaitHandle.WaitAny([_stop, _show]) == 1)
            _ = Desktop.Dispatcher.InvokeAsync(() =>
            {
                if (!Quitting) LauncherWindow.Open(GraphiteLauncherCommandsProvider.GetConfigurationPath(), false);
            });
    }

    // A host restart after Quit must not silently resume desktop integrations.
    // A logon SID is unique to this sign-in, including across reboots.
    private static string? Logon()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return identity.Groups?.OfType<SecurityIdentifier>().FirstOrDefault(s => s.Value.StartsWith("S-1-5-5-", StringComparison.Ordinal))?.Value;
    }
    private static string StopFile => Path.Combine(Path.GetDirectoryName(GraphiteLauncherCommandsProvider.GetConfigurationPath())!, "quit-session");
    internal static bool Suppressed(bool fromHost)
    {
        try
        {
            if (!File.Exists(StopFile)) return false;
            if (fromHost && Logon() is string id && File.ReadAllText(StopFile) == id) return true;
            File.Delete(StopFile);
        }
        catch (Exception) { /* A failed marker cannot prevent a manual launch. */ }
        return false;
    }

    private bool _exiting;
    internal async void RequestQuit(bool stopHosts = false)
    {
        if (_exiting || Quitting) return;
        if (stopHosts && System.Windows.MessageBox.Show(
            "Force close PowerToys and Command Palette, then quit Graphite? Unsaved changes may be lost.",
            "Quit all three apps", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Warning,
            System.Windows.MessageBoxResult.No) != System.Windows.MessageBoxResult.Yes) return;
        _exiting = true;
        try
        {
            SetTaskbar?.Invoke(false);
            if (stopHosts)
            {
                var failed = await Task.Run(HostControls.StopHosts);
                if (failed.Length > 0) System.Windows.MessageBox.Show("Could not stop " + string.Join(", ", failed), "Graphite Launcher");
            }
            else if (!await Task.Run(HostControls.DisableDock).WaitAsync(TimeSpan.FromSeconds(6)))
                System.Windows.MessageBox.Show("Turn off Enable Dock in Command Palette settings to hide the remaining Dock.", "Graphite Launcher");
        }
        catch (Exception ex) { System.Windows.MessageBox.Show("Graphite will quit. Check PowerToys and Dock settings. " + ex.Message, "Graphite Launcher"); }
        finally { Quit(); }
    }

    internal void Quit()
    {
        if (Quitting) return;
        Quitting = true;
        try { if (Logon() is string id) File.WriteAllText(StopFile, id); }
        catch (Exception) { /* Still restore the desktop if storage is unavailable. */ }
        _stop.Set();
    }

    public void Dispose()
    {
        if (Current == this) Current = null;
        _show.Dispose();
        _stop.Dispose();
        if (Primary) _instance.ReleaseMutex();
        _instance.Dispose();
    }
}

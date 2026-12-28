// Publisher: Abhiraj Singh
using System;
using System.IO;
using System.Text.Json;
using System.Threading;

namespace GraphiteLauncher.Services;

// PowerToys owns the size and spacing. Never persist presentation changes in launchers.json.
internal sealed record DockPresentation(bool DefaultSize, bool Labels)
{
    internal static readonly DockPresentation Compact = new(false, true);
    internal static volatile DockPresentation Current = Compact;
    internal int PreviewPixels => DefaultSize ? 28 : 21;
    internal int TrackLimit => DefaultSize ? 32 : 24;

    internal static DockPresentation Read(string path, DockPresentation fallback)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var settings = JsonDocument.Parse(stream);
            if (settings.RootElement.ValueKind != JsonValueKind.Object ||
                !settings.RootElement.TryGetProperty("DockSettings", out var dock) || dock.ValueKind != JsonValueKind.Object ||
                !dock.TryGetProperty("DockSize", out var size) || size.ValueKind != JsonValueKind.String) return fallback;
            var labels = !dock.TryGetProperty("ShowLabels", out var show) || show.ValueKind != JsonValueKind.False;
            return size.GetString() switch
            {
                "Default" => new(true, labels),
                "Compact" or "Small" => new(false, labels),
                _ => fallback
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return fallback; }
    }
}

internal sealed class DockSizeWatcher : IDisposable
{
    private readonly Timer _timer;
    private readonly FileSystemWatcher? _watcher;

    internal DockSizeWatcher(Action refresh)
    {
        var path = DockPinRepair.Settings;
        _timer = new Timer(_ => refresh());
        try
        {
            _watcher = new FileSystemWatcher(Path.GetDirectoryName(path)!, Path.GetFileName(path));
            _watcher.Changed += Schedule;
            _watcher.Created += Schedule;
            _watcher.Renamed += Schedule;
            _watcher.EnableRaisingEvents = true;
            _timer.Change(150, Timeout.Infinite);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            _timer.Change(1000, 5000);
        }
    }

    private void Schedule(object sender, FileSystemEventArgs args)
    {
        try { _timer.Change(150, Timeout.Infinite); }
        catch (ObjectDisposedException) { }
    }

    public void Dispose()
    {
        _watcher?.Dispose();
        _timer.Dispose();
    }
}

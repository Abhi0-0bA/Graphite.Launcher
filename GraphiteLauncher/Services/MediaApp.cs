// Publisher: Abhiraj Singh
using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using GraphiteLauncher.Artwork;
using GraphiteLauncher.Editor;
using GraphiteLauncher.Models;
using Microsoft.CommandPalette.Extensions.Toolkit;
using Microsoft.Win32;
using Windows.ApplicationModel;

namespace GraphiteLauncher.Services;

internal static class MediaApp
{
    internal static void Open(MediaSource? source)
    {
        if (source is null || string.IsNullOrWhiteSpace(source.Id))
            throw new InvalidOperationException("No active media source.");

        // Restoring a window is cheaper than launching. A tray-only player
        // usually has no visible top-level window; activate its registered app
        // or existing executable instead, letting its single-instance logic run.
        if (WindowFocus.TryFocusMedia(source)) return;
        if (source.Id.Contains('!') && ShellAppIdentity.IsSafeId(source.Id) &&
            PackagedAppActivation.TryActivate(source.Id)) return;
        if (!source.IsSpecificIdentity && source.ExecutableName == "spotify.exe" &&
            ExecutablePath(source) is { } spotify)
        {
            ApplicationLauncher.Launch(new("media-source", source.Id, "path", spotify, ""));
            return;
        }
        if (Desktop.Dispatcher.Invoke(() => ShellAppIdentity.IsRegistered(source.Id)))
        {
            ApplicationLauncher.Launch(new("media-source", source.Id, "appId", source.Id, ""));
            return;
        }
        if (!source.IsSpecificIdentity && ExecutablePath(source) is { } path)
        {
            ApplicationLauncher.Launch(new("media-source", source.Id, "path", path, ""));
            return;
        }
        throw new InvalidOperationException("Windows did not expose an activatable media app.");
    }

    // Some desktop sessions supply an opaque ID. Require a matching player
    // caption as well as the executable before replacing the generic music note.
    internal static bool SpotifyMatches(RunningWindow window, string title, string? artist) =>
        title.Length > 0 && MediaSource.Same(Path.GetFileName(window.Path), "Spotify.exe") &&
        window.Caption.Contains(title, StringComparison.OrdinalIgnoreCase) &&
        (string.IsNullOrWhiteSpace(artist) || window.Caption.Contains(artist, StringComparison.OrdinalIgnoreCase));

    internal static MediaSource Resolve(string id, string title, string? artist)
    {
        var source = new MediaSource(id, title);
        if (title.Length == 0 || source.ExecutableName.Length > 0 || source.IsSpecificIdentity) return source;
        foreach (var window in WindowFocus.Windows())
            if (SpotifyMatches(window, title, artist))
                return new(window.AppId.Contains('!') ? window.AppId : "Spotify.exe", title);
        return source;
    }

    internal static async Task<IconInfo> IconAsync(MediaSource source, string mark)
    {
        // The packaged Spotify tile has a solid green background. Use the transparent mark.
        if (source.ExecutableName == "spotify.exe" || mark == "spotify")
            return GraphiteIcons.For("graphite:spotify");
        if (!GraphiteIcons.Coloured && mark.Length > 0) return GraphiteIcons.For("graphite:" + mark);
        if (source.Id.Length > 0)
        {
            try
            {
                var app = AppInfo.GetFromAppUserModelId(source.Id);
                var logo = app.DisplayInfo.GetLogo(new Windows.Foundation.Size(96, 96));
                using var raw = await logo.OpenReadAsync();
                using var data = raw.AsStreamForRead();
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = data;
                image.DecodePixelWidth = 96;
                image.DecodePixelHeight = 96;
                image.EndInit();
                image.Freeze();
                return DockIconFile.Create(image);
            }
            catch (Exception) { /* Win32 media sources need desktop shell artwork. */ }

            // Edge and other Win32 apps may supply only a desktop ID such as
            // MSEdge. Use their installed executable icon, not the media note.
            try
            {
                string? path = WindowFocus.FindMediaWindow(source)?.Path ?? ExecutablePath(source);
                var image = Desktop.Dispatcher.Invoke(() =>
                    (source.IsSpecificIdentity ? ShellAppIdentity.RegisteredIcon(source.Id) : null) ??
                    (path is null ? null : ShellAppIdentity.ExecutableIcon(path)) ??
                    ShellAppIdentity.RegisteredIcon(source.Id));
                if (image is not null) return DockIconFile.Create(image);
            }
            catch (Exception) { /* A disappearing app or unavailable shell is harmless. */ }
        }
        return GraphiteIcons.For(source.IsBrowserApp ? "graphite:browser" : "graphite:music");
    }

    // Resolve only recognized executable names from running processes or the
    // Windows App Paths registration, never from an untrusted title or URL.
    private static string? ExecutablePath(MediaSource source)
    {
        if (source.ExecutableName.Length == 0) return null;
        using var current = Process.GetCurrentProcess();
        foreach (var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(source.ExecutableName)))
        {
            using (process)
            {
                try
                {
                    if (process.SessionId == current.SessionId &&
                        Valid(source, process.MainModule?.FileName) is { } path) return path;
                }
                catch (Exception) { /* Processes can exit or deny access. */ }
            }
        }
        foreach (var hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
        foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
        {
            try
            {
                using var root = RegistryKey.OpenBaseKey(hive, view);
                using var key = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\App Paths\" + source.ExecutableName);
                if (Valid(source, key?.GetValue(null) as string) is { } path) return path;
            }
            catch (Exception) { }
        }
        return null;
    }

    private static string? Valid(MediaSource source, string? path) =>
        path is not null && source.MatchesExecutable(path) && Path.IsPathFullyQualified(path) &&
        File.Exists(path) ? path : null;
}

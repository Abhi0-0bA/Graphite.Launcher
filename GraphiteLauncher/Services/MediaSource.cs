// Publisher: Abhiraj Singh
using System;
using System.IO;

namespace GraphiteLauncher.Services;

// Keep the playback identity separate from the artwork: a YouTube glyph can
// represent playback owned by Edge, Chrome or a separately registered PWA.
internal sealed record MediaSource(string Id, string Title)
{
    internal static bool Same(string? a, string? b) =>
        !string.IsNullOrWhiteSpace(a) && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    internal static string Executable(string source)
    {
        var id = source.Trim().Trim('"').ToLowerInvariant();
        var file = id[(Math.Max(id.LastIndexOf('\\'), id.LastIndexOf('/')) + 1)..];
        if (file == "msedge.exe" || id is "msedge" or "microsoft edge" ||
            id.StartsWith("msedge.", StringComparison.Ordinal) ||
            id.StartsWith("microsoft.microsoftedge_", StringComparison.Ordinal) ||
            id.StartsWith("microsoft.microsoftedge.", StringComparison.Ordinal)) return "msedge.exe";
        if (file == "spotify.exe" || id is "spotify" or "spotify.music" or "spotify.spotify" or
            "spotifyab.spotifymusic" or "spotifyab.spotifymusic!spotify" or "com.spotify.client" ||
            file.StartsWith("spotifyab.spotifymusic_", StringComparison.Ordinal)) return "spotify.exe";
        if (file == "chrome.exe" || id is "chrome" or "google chrome" ||
            id.StartsWith("chrome.", StringComparison.Ordinal)) return "chrome.exe";
        if (file == "firefox.exe" || id == "firefox" ||
            id.StartsWith("firefox.", StringComparison.Ordinal) ||
            id.StartsWith("mozilla.firefox_", StringComparison.Ordinal)) return "firefox.exe";
        if (file == "brave.exe" || id == "brave" || id.StartsWith("brave.", StringComparison.Ordinal)) return "brave.exe";
        if (file == "vivaldi.exe" || id == "vivaldi" || id.StartsWith("vivaldi.", StringComparison.Ordinal)) return "vivaldi.exe";
        if (file == "opera.exe" || id == "opera" || id.StartsWith("opera.", StringComparison.Ordinal)) return "opera.exe";
        return "";
    }

    internal string ExecutableName => Executable(Id);

    internal static bool IsBrowser(string exe) =>
        exe is "msedge.exe" or "chrome.exe" or "firefox.exe" or "brave.exe" or "vivaldi.exe" or "opera.exe";

    internal bool IsBrowserApp => IsBrowser(ExecutableName);

    internal bool IsSpecificIdentity => Id.Contains('!') || Id.Contains("_crx_", StringComparison.OrdinalIgnoreCase);

    internal bool MatchesExecutable(string? path) => ExecutableName.Length > 0 &&
        Same(Path.GetFileName(path), ExecutableName);

    internal int WindowScore(string? windowId, string? processId, string? path, string windowTitle)
    {
        bool titleMatch = Title.Length > 0 && windowTitle.Contains(Title, StringComparison.OrdinalIgnoreCase);
        if (Same(Id, windowId)) return 100 + (titleMatch ? 20 : 0);
        if (Same(Id, processId)) return 100 + (titleMatch ? 20 : 0);

        // A packaged app or a PWA has its own identity. Never open an unrelated
        // browser profile just because an executable name happens to match.
        if (IsSpecificIdentity && !(IsBrowserApp && titleMatch) &&
            !(ExecutableName == "spotify.exe" && MatchesExecutable(path) &&
              path!.Contains("SpotifyAB.SpotifyMusic_", StringComparison.OrdinalIgnoreCase))) return 0;
        if (!MatchesExecutable(path)) return 0;
        return 10 + (titleMatch ? 20 : 0);
    }
}

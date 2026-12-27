// Publisher: Abhiraj Singh
using System.IO;

namespace GraphiteLauncher.Services;

internal static class BannerPreference
{
    private static string FileFor(string configPath, bool enabled) =>
        Path.Combine(Path.GetDirectoryName(configPath)!, enabled ? "notification-banners.enabled" : "notification-banners.disabled");

    internal static bool Read(string configPath) => !File.Exists(FileFor(configPath, false));

    internal static void Write(string configPath, bool enabled)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(configPath)!);
        File.WriteAllText(FileFor(configPath, enabled), enabled ? "enabled" : "disabled");
        File.Delete(FileFor(configPath, !enabled));
    }
}

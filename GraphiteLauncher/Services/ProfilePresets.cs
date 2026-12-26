using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using GraphiteLauncher.Models;

namespace GraphiteLauncher.Services;

internal sealed record ProfilePreset(int Version, LauncherConfiguration Configuration, WorldClock[] Clocks, bool NotificationBanners, bool? DoNotDisturb = null);

internal static class ProfilePresets
{
    internal static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Graphite Launcher", "Saved Presets");
    private static string Sidecar(string configPath, string name) => Path.Combine(Path.GetDirectoryName(configPath)!, name);
    internal static ProfilePreset Capture(LauncherConfiguration config, string configPath) => new(1, config,
        WorldClocks.Read(Sidecar(configPath, "world-clocks.json")), File.Exists(Sidecar(configPath, "notification-banners.enabled")), NotificationQuietMode.Read(configPath).Enabled);

    internal static void Validate(ProfilePreset profile)
    {
        if (profile.Version != 1 || profile.Configuration is null || profile.Clocks is null)
            throw new InvalidDataException("Not a supported Graphite profile preset.");
        ConfigurationStore.Validate(profile.Configuration);
        WorldClocks.Validate(profile.Clocks);
    }

    internal static ProfilePreset Read(string path)
    {
        var profile = JsonSerializer.Deserialize(File.ReadAllText(path), ProfilePresetJson.Default.ProfilePreset)
            ?? throw new InvalidDataException("Empty preset.");
        Validate(profile);
        return profile;
    }

    internal static void Write(string path, ProfilePreset profile)
    {
        Validate(profile);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(profile, ProfilePresetJson.Default.ProfilePreset));
            File.Move(temporary, path, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }

    internal static void ApplyExtras(ProfilePreset profile, string configPath)
    {
        Validate(profile);
        WorldClocks.Replace(profile.Clocks, Sidecar(configPath, "world-clocks.json"));
        var banners = Sidecar(configPath, "notification-banners.enabled");
        if (profile.NotificationBanners) File.WriteAllText(banners, "enabled");
        else File.Delete(banners);
        if (profile.DoNotDisturb is bool quiet) NotificationQuietMode.Set(quiet, configPath);
    }
}

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(ProfilePreset))]
internal sealed partial class ProfilePresetJson : JsonSerializerContext;

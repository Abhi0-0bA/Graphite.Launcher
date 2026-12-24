using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace GraphiteLauncher.Models;

internal sealed record LauncherEntry(
    string Id, string Name, string Kind, string Target, string IconPath);

internal sealed record LauncherConfiguration(int Version, List<LauncherEntry> Launchers);

[JsonSourceGenerationOptions(WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(LauncherConfiguration))]
[JsonSerializable(typeof(List<RegisteredApp>))]
internal sealed partial class LauncherJsonContext : JsonSerializerContext { }

internal sealed record RegisteredApp(string Name, string AppID);


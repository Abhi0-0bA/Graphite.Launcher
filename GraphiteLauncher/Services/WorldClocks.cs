// Publisher: Abhiraj Singh
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GraphiteLauncher.Services;

internal sealed record WorldClock(string City, string ZoneId)
{
    [JsonIgnore] internal string Key => City + "|" + ZoneId;
    internal DateTimeOffset Time(DateTimeOffset now) => TimeZoneInfo.ConvertTime(now, TimeZoneInfo.FindSystemTimeZoneById(ZoneId));
}

internal static class WorldClocks
{
    private static string FilePath => Path.Combine(Path.GetDirectoryName(GraphiteLauncherCommandsProvider.GetConfigurationPath())!, "world-clocks.json");
    private static readonly object Gate = new();

    internal static WorldClock[] Read(string? path = null)
    {
        lock (Gate)
        {
            path ??= FilePath;
            if (!File.Exists(path)) return [];
            return JsonSerializer.Deserialize(File.ReadAllText(path), WorldClockJsonContext.Default.WorldClockArray) ?? [];
        }
    }
    internal static void Add(WorldClock clock, string? path = null)
    {
        _ = TimeZoneInfo.FindSystemTimeZoneById(clock.ZoneId);
        lock (Gate)
        {
            path ??= FilePath;
            var list = Read(path);
            if (!list.Any(c => c.Key == clock.Key)) Save(path, [.. list, clock]);
        }
    }
    internal static void Remove(string key, string? path = null)
    {
        lock (Gate)
        {
            path ??= FilePath;
            Save(path, Read(path).Where(c => c.Key != key).ToArray());
        }
    }
    internal static void Replace(WorldClock[] clocks, string path)
    {
        Validate(clocks);
        lock (Gate) Save(path, clocks);
    }
    internal static void Validate(WorldClock[] clocks)
    {
        foreach (var clock in clocks)
        {
            if (clock is null || string.IsNullOrWhiteSpace(clock.City) || string.IsNullOrWhiteSpace(clock.ZoneId))
                throw new InvalidDataException("Invalid saved world clock.");
            _ = TimeZoneInfo.FindSystemTimeZoneById(clock.ZoneId);
        }
        if (clocks.Select(c => c.Key).Distinct().Count() != clocks.Length) throw new InvalidDataException("Duplicate world clocks.");
    }
    private static void Save(string path, WorldClock[] clocks)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(clocks, WorldClockJsonContext.Default.WorldClockArray));
            File.Move(temp, path, overwrite: true);
        }
        finally { File.Delete(temp); }
    }

    internal static WorldClock[] Cities { get; } =
    [
        new("Indore", "India Standard Time"), new("Mumbai", "India Standard Time"), new("New Delhi", "India Standard Time"),
        new("Sydney", "AUS Eastern Standard Time"), new("Melbourne", "AUS Eastern Standard Time"), new("Brisbane", "E. Australia Standard Time"),
        new("Perth", "W. Australia Standard Time"), new("Auckland", "New Zealand Standard Time"),
        new("Singapore", "Singapore Standard Time"), new("Hong Kong", "China Standard Time"), new("Tokyo", "Tokyo Standard Time"),
        new("Dubai", "Arabian Standard Time"), new("London", "GMT Standard Time"), new("Paris", "Romance Standard Time"),
        new("Berlin", "W. Europe Standard Time"), new("Rome", "W. Europe Standard Time"), new("New York", "Eastern Standard Time"),
        new("Toronto", "Eastern Standard Time"), new("Chicago", "Central Standard Time"), new("Denver", "Mountain Standard Time"),
        new("Los Angeles", "Pacific Standard Time"), new("Vancouver", "Pacific Standard Time"), new("San Francisco", "Pacific Standard Time"),
        new("São Paulo", "E. South America Standard Time"), new("Cape Town", "South Africa Standard Time")
    ];

    internal static string FormatDate(DateTimeOffset time) =>
        time.ToString("ddd, d MMM · 'UTC'zzz", CultureInfo.CurrentCulture);
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(WorldClock[]))]
internal sealed partial class WorldClockJsonContext : JsonSerializerContext;

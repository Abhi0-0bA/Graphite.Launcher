// Publisher: Abhiraj Singh
using GraphiteLauncher.Models;
using GraphiteLauncher.Services;

static void Check(bool passed, string message)
{
    if (!passed) throw new InvalidOperationException(message);
    Console.WriteLine($"PASS: {message}");
}

var apps = AppDiscovery.ParseApps("""
[
  {"Name":"Terminal","AppID":"test.terminal!App"},
  {"Name":"Spotify","AppID":"test.music!App"},
  {"Name":"ChatGPT","AppID":"test.chat.one!App"},
  {"Name":"ChatGPT","AppID":"test.chat.two!App"},
  {"Name":"Files","AppID":"test.files!App"},
  {"Name":"Invalid","AppID":null},
  {"Name":"MissingId"},
  null
]
""");
Check(apps.Count == 5, "Malformed catalog entries do not discard valid entries");

var orderedDefaults = LauncherPresets.Defaults([new("Terminal", "terminal"), new("Claude", "claude"), new("Apple Music", "music")]);
Check(orderedDefaults.Select(x => x.Name).SequenceEqual(["Browser", "Windows Terminal", "Claude", "Apple Music", "File Explorer"]),
    "New profiles prefer installed AI and music apps in the requested order");
Check(ControlPresets.SystemInfo.Select(x => x.Target).SequenceEqual(["system.tray", "system.wifi", "system.bluetooth",
    "system.battery", "system.clock", "system.notifications"]), "System Band has six ordered defaults");
Check(BatteryEstimate.Format(false, TimeSpan.FromMinutes(75), 40000, -10000, 80, 0) == "1h 15m", "Windows runtime takes priority");
Check(BatteryEstimate.Format(false, TimeSpan.MaxValue, 40000, -10000, 80, 0) == "≈ 4h 00m", "Discharge-rate fallback");
Check(BatteryEstimate.Format(true, default, null, null, 80, 1000) == "Not discharging", "AC resets discharge samples");
Check(BatteryEstimate.Format(false, default, null, null, 80, 2000) == "No rate data" &&
    BatteryEstimate.Format(false, default, null, null, 79, 182000) == "≈ 3h 57m", "Estimate from observed percentage drop");
var entries = new List<LauncherEntry>
{
    new("terminal", "Windows Terminal", "appId", "", "terminal.ico"),
    new("spotify", "Spotify", "appId", "custom.music!App", "custom.ico"),
    new("chatgpt", "ChatGPT", "appId", "", "chat.ico"),
    new("files", "Files", "appId", " ", "files.ico"),
    new("path", "Local app", "path", "", "custom.ico"),
};
Check(TargetResolver.ResolveMissing(entries, apps), "Detects resolvable missing targets");
Check(entries[0].Target == "test.terminal!App", "Recognizes Windows Terminal alias");
Check(entries[1].Target == "custom.music!App", "Preserves existing explicit targets");
Check(entries[2].Target == "", "Keeps ambiguous names unresolved");
Check(entries[3].Target == "test.files!App", "Repairs whitespace-only targets");
Check(entries[4].Target == "", "Does not change executable-path launchers");
string[] expectedIds = ["terminal", "spotify", "chatgpt", "files", "path"];
Check(entries.Select(x => x.Id).SequenceEqual(expectedIds) &&
      entries[1].IconPath == "custom.ico", "Preserves stable IDs, order, and icon settings");
Check(!TargetResolver.ResolveMissing(entries, apps), "Repeat repair is idempotent");
Check(!TargetResolver.ResolveMissing(entries, []), "Empty shell catalog leaves configuration unchanged");
Check(AppDiscovery.ParseApps("\uFEFF[]").Count == 0, "Handles UTF-8 BOM");

if (args.Contains("--discover"))
{
    var installed = AppDiscovery.Discover(20000);
    Check(installed.Count > 0, "Real Windows Start app catalog discovery");
    Console.WriteLine($"Discovered {installed.Count} registered apps");
}

if (args.Contains("--repair-test"))
{
    var folder = Directory.CreateTempSubdirectory("GraphiteTest");
    var file = Path.Combine(folder.FullName, "launchers.json");
    try
    {
        var store = new ConfigurationStore(file);
        var defaults = store.Load();
        Check(defaults.Count == 5 && defaults[0].Kind == "browser" && defaults[0].Id == "palette", "Creates command browser and four app launchers");
        var blank = new LauncherConfiguration(1, defaults.Skip(1).Select(x => x with { Target = "" }).ToList());
        File.WriteAllText(file, System.Text.Json.JsonSerializer.Serialize(blank, LauncherJsonContext.Default.LauncherConfiguration));
        var repaired = store.Load();
        if (repaired.Any(x => string.IsNullOrWhiteSpace(x.Target)))
            repaired = store.Load(explicitRetry: true);
        Check(repaired.Count == 5 && repaired.All(x => !string.IsNullOrWhiteSpace(x.Target)), "Repairs all four existing empty targets");
        foreach (var item in repaired) Console.WriteLine($"{item.Id}: {item.Target}");
        Check(new ConfigurationStore(file).Load().SequenceEqual(repaired), "Repairs persist after reopening the file");
    }
    finally
    {
        File.Delete(file);
        folder.Delete();
    }
}

var example = new LauncherEntry("demo", "Demo", "appId", "example_family!App", "");
var direct = new List<string>();
var shell = new List<string>();
bool Activate(string id) { direct.Add(id); return true; }
ApplicationLauncher.Launch(example, Activate, shell.Add);
Check(direct.Count == 1 && direct[0] == example.Target && shell.Count == 0,
    "Successful direct activation skips Explorer");
ApplicationLauncher.Launch(example, _ => false, shell.Add);
Check(shell.Count == 1 && shell[0] == example.Target, "Rejected activation falls back exactly once");
ApplicationLauncher.Launch(example with { Target = "Desktop.App" }, Activate, shell.Add);
Check(direct.Count == 1 && shell.Count == 2 && shell[1] == "Desktop.App",
    "Classic shell IDs retain their original launch path");

if (args.Contains("--activate-files"))
{
    var target = AppDiscovery.FindUnique(AppDiscovery.Discover(20000), "Files");
    Check(target.Contains('!'), "Found a unique packaged Files application");
    var timer = System.Diagnostics.Stopwatch.StartNew();
    var accepted = PackagedAppActivation.TryActivate(target, out var result);
    Console.WriteLine($"Windows activation request returned in {timer.ElapsedMilliseconds} ms (HRESULT 0x{result:X8})");
    Check(accepted, "Windows accepted direct Files activation");
}

var launches = new List<LauncherEntry>();
ApplicationLauncher.FocusOrLaunch(example, _ => true, launches.Add);
Check(launches.Count == 0, "A matched window suppresses duplicate launches");
ApplicationLauncher.FocusOrLaunch(example, _ => false, launches.Add);
Check(launches.Count == 1 && launches[0] == example, "An unmatched app launches exactly once");

var migrated = LauncherPresets.Upgrade(new(1, [
    new("spotify", "Music", "appId", "my.music", @"Assets\Graphite\Music.ico"),
    new("chatgpt", "Assistant", "appId", "my.chat", "personal.ico"),
    new("palette", "User shortcut", "path", "custom.exe", "shortcut.ico"),
]));
Check(migrated.Version == 2 && migrated.Launchers[0].Kind == "browser" &&
      migrated.Launchers.Select(x => x.Id).Distinct().Count() == 4, "Upgrade handles existing IDs");
Check(migrated.Launchers[1] == new LauncherEntry("spotify", "Music", "appId", "my.music", "graphite:spotify") &&
      migrated.Launchers[2].IconPath == "personal.ico", "Only stock icons change during upgrade");
Check(Indicators.Media("Chrome", "Track - YouTube", "") == "youtube" &&
      Indicators.Media("Chrome", "Track", "") == "googlechrome" &&
      Indicators.Media("Spotify", "Track", "") == "spotify", "Media source identification respects available metadata");
Check(Indicators.Media("SpotifyAB.SpotifyMusic", "Track", "") == "spotify" &&
      Indicators.Media("Spotify.Spotify", "Track", "") == "spotify" &&
      Indicators.Media("MSEdge", "Track | Spotify", "") == "spotify" &&
      Indicators.Media("Other", "Spotify playlist", "") != "spotify" &&
      MediaSource.Executable("SpotifyHelper.exe") == "", "Spotify aliases, browser playback and unrelated sources");
var edgeMedia = new MediaSource("MSEdge", "Video title");
const string edgePath = @"C:\Program Files\Microsoft\Edge\Application\msedge.exe";
Check(edgeMedia.ExecutableName == "msedge.exe" && edgeMedia.IsBrowserApp &&
      Indicators.Media("MSEdge", "Video title - YouTube", "") == "youtube" &&
      Indicators.Media("MSEdge", "Video title", "") == "", "Edge identity and identifiable YouTube artwork");
Check(edgeMedia.WindowScore("", "", edgePath, "Video title - Microsoft Edge") >
      edgeMedia.WindowScore("", "", edgePath, "Other page - Microsoft Edge"), "Prefer the browser window containing the media title");
Check(edgeMedia.WindowScore("", "", @"C:\Apps\chrome.exe", "Video title") == 0 &&
      edgeMedia.WindowScore("", "", @"C:\Apps\notedge.exe", "Video title") == 0, "A title alone cannot match another app");
var spotifyMedia = new MediaSource("Spotify.exe", "Song");
Check(spotifyMedia.WindowScore("", "", @"C:\Apps\Spotify.exe", "Song") > 0 &&
      spotifyMedia.WindowScore("", "", @"C:\Apps\SpotifyHelper.exe", "Song") == 0, "Classic Spotify resolves by exact executable name");
var storeSpotify = new MediaSource("SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify", "Song");
Check(storeSpotify.WindowScore("", storeSpotify.Id, "", "Spotify") > 0 &&
      storeSpotify.WindowScore("", "", @"C:\Apps\Spotify.exe", "Song") == 0 &&
      storeSpotify.WindowScore("", "", @"C:\Program Files\WindowsApps\SpotifyAB.SpotifyMusic_1.2_x64__zpdnekdrzrea0\Spotify.exe", "Song") > 0,
      "Store Spotify matches its package identity or package executable");
var pwa = new MediaSource("MSEdge._crx_example", "Video title");
Check(pwa.WindowScore(pwa.Id, "", edgePath, "YouTube") > 0 &&
      pwa.WindowScore("MSEdge", "", edgePath, "Other site") == 0, "Browser PWA uses its own window identity");
var other = new MediaSource("Vendor.Player", "Track");
Check(other.WindowScore("Vendor.Player", "", @"C:\Apps\player.exe", "Track") > 0 &&
      other.WindowScore("Vendor.Other", "", @"C:\Apps\player.exe", "Track") == 0,
      "Unknown desktop apps match only an exact registered window or process ID");
Check(Indicators.Device("iPhone") == "phone" && Indicators.Device("MX Master 3S") == "mouse" &&
      Indicators.Device("HID Keyboard") == "keyboard" && Indicators.Device("Headphones") == "headphones", "Device-specific indicators");
var scratch = Directory.CreateTempSubdirectory("GraphiteEditor");
var path = Path.Combine(scratch.FullName, "launchers.json");
try
{
    var store = new ConfigurationStore(path);
    var oldCommand = new LauncherEntry("palette", "Command Palette", "palette", "x-cmdpal://", "graphite:command");
    var optionalPalette = LauncherPresets.Create("Command Palette", []);
    var commandProfile = new LauncherConfiguration(3, [example, oldCommand, optionalPalette]);
    store.Save(commandProfile);
    var converted = store.Load();
    Check(converted.SequenceEqual(new[] { example, LauncherPresets.Create("Command browser", []), optionalPalette }),
        "Stock command opens the default browser without changing dock order, icon, or ID; explicit palette remains");
    var persisted = File.ReadAllText(path);
    Check(store.Load().SequenceEqual(converted) && File.ReadAllText(path) == persisted,
        "Command browser migration persists and is idempotent");
    migrated.Launchers.RemoveAt(0);
    migrated.Launchers.Reverse();
    store.Save(migrated, persisted);
    Check(store.Load().SequenceEqual(migrated.Launchers), "Ordering and command icon removal survive reload");
    Check(store.Media.Count == 5 && store.SystemInfo.Count == 6, "Existing profiles receive default controls");
    Check(!store.LiveTrayEnabled && !store.HideTaskbar, "Existing profiles leave experimental and hiding features off");
    var v3 = new LauncherConfiguration(3, migrated.Launchers, [], [ControlPresets.SystemInfo[3] with { ShowLabel = false }], true, true);
    store.Save(v3, File.ReadAllText(path));
    Check(store.Load().SequenceEqual(migrated.Launchers) && store.Media.Count == 0 &&
        store.SystemInfo.Single().ShowLabel == false, "Empty bands and hidden labels survive saving");
    Check(store.LiveTrayEnabled && store.HideTaskbar, "Feature preferences survive saving and reload");
    var appearance = new AppearanceSettings(85, 78, 18, 180, "Slate", false, 3);
    v3 = v3 with { Appearance = appearance };
    store.Save(v3, File.ReadAllText(path));
    store.Load();
    Check(store.Appearance == appearance, "Appearance preferences survive saving and reload");
    var snapshot = File.ReadAllText(path);
    var legacy = System.Text.Json.Nodes.JsonNode.Parse(snapshot)!;
    legacy["appearance"]!.AsObject().Remove("bannerSeconds");
    File.WriteAllText(path, legacy.ToJsonString());
    store.Load();
    Check(store.Error is null && store.Appearance.BannerSeconds == 4, "Legacy settings get a four-second countdown");
    File.WriteAllText(path, snapshot);
    var previous = System.Text.Json.Nodes.JsonNode.Parse(snapshot)!;
    previous["widgets"] = new System.Text.Json.Nodes.JsonObject { ["game"] = true };
    File.WriteAllText(path, previous.ToJsonString());
    store.Load();
    Check(store.Error == null && !store.RunningApps && store.Appearance == appearance,
        "Old profiles keep appearance and start in software mode");
    var extras = v3 with { RunningApps = true,
        Appearance = new(Surface: "Coloured", CustomColor: "#204060") };
    store.Save(extras, File.ReadAllText(store.FilePath));
    store.Load();
    Check(store.RunningApps && store.Appearance.Surface == "Coloured" && store.Appearance.CustomColor == "#204060" &&
        !File.ReadAllText(path).Contains("\"widgets\"", StringComparison.OrdinalIgnoreCase),
        "Running band and Coloured theme round-trip without obsolete tiles");
    store.Save(v3, File.ReadAllText(store.FilePath));
    foreach (var invalid in new[] { v3 with { Appearance = new(CustomColor: "#XYZ123") }, v3 with { Media = [ControlPresets.SystemInfo[0]] },
        v3 with { Media = [ControlPresets.Media[0], ControlPresets.Media[0] with { Id = "repeat" }] } })
    {
        try { store.Save(invalid, snapshot); throw new InvalidOperationException("Unexpected control accepted"); }
        catch (InvalidDataException) { Check(File.ReadAllText(path) == snapshot, "Invalid control leaves profile intact"); }
    }
    File.AppendAllText(path, " ");
    try { store.Save(migrated, snapshot); throw new InvalidOperationException("Edit conflict undetected"); }
    catch (IOException) { Check(File.ReadAllText(path) == snapshot + " ", "Stale saves preserve other edits"); }
}
finally { File.Delete(path); scratch.Delete(); }

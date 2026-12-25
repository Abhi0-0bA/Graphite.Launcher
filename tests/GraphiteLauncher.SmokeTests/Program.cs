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

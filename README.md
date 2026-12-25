# Graphite Launcher

A native Microsoft PowerToys Command Palette extension for a personal application Dock with custom monochrome icons.

**Status:** v0.2.0 development preview. The x64 Debug MSIX builds successfully using .NET SDK 10.0.405 and Windows SDK 10.0.26100.0 (0 errors, 1 packaging warning in the latest build). Version 0.1.2 launched the four configured apps from the Dock. Version 0.1.3 tries Windows IApplicationActivationManager for packaged app IDs and uses the previous Explorer route if activation fails. Dock latency has not yet been measured. This is not yet a release.

## Features

- Three independently pinnable native Dock bands.
- Four initial launchers: Windows Terminal, Spotify, ChatGPT and Files.
- Windows Start app catalog discovery for registered application IDs; no machine-specific IDs are baked into the defaults.
- Direct launches for conventional executables and shortcuts.
- Local editable JSON for launcher targets, custom icons and display order.
- Stable provider, page, Dock band, and launcher IDs.
- Native Command Palette appearance; no taskbar replacements or system theme patches.

## Dock bands

Use Edit Dock and choose a band for each position. Save the layout after adding the bands.

- **Graphite Launcher: Main Applications** preserves the original band ID. Visible top-level windows are matched by process app ID or full executable path, restored if minimized, and brought forward when Windows permits. An existing match flashes if Windows denies focus. Tray-only apps, shortcuts, and apps with hosted or inaccessible windows can fall back to normal launch.
- **Graphite Launcher: Media player controls** sends system previous, play/pause, next, volume down, mute, and volume up keys. The title follows the Windows media session and can be clicked for artist and full title. The installed SDK exposes no wheel callback on individual buttons. Volume changes apply to the system output.
- **Graphite Launcher: System info** opens Wi-Fi and Bluetooth settings, displays device battery data when Windows reports it, and includes the computer charge, local clock and Notification Center (Win+N). Click the device indicator for names and charge details. The battery and clock open their respective settings.

Media data refreshes every three seconds, system status every five seconds and Bluetooth data roughly once per minute while the provider is running. The package requests globalMediaControl and bluetooth. The new bands and native window focus still require desktop verification.

## Development

1. Install the .NET 10 SDK (the repository's global.json permits later 10.0 feature bands).
2. Install Visual Studio with the workloads listed in .vsconfig, including the Windows SDK and Windows application development tools. Enable Windows Developer Mode if required for local deployment.
3. Open GraphiteLauncher.sln in Visual Studio.
4. Choose Debug and x64 or ARM64 to match your device, then Build > Deploy GraphiteLauncher (the packaged profile).
5. In Command Palette run Reload, open Graphite Launcher, and pin its Dock band. For changes to launchers.json, use Reload launchers inside the extension. Reload also retries discovery for blank registered-app targets.

Build an unsigned x64 development MSIX from a Windows terminal:

```powershell
dotnet restore GraphiteLauncher.sln
dotnet build GraphiteLauncher/GraphiteLauncher.csproj -c Debug -p:Platform=x64 -p:GenerateAppxPackageOnBuild=true -p:AppxPackageSigningEnabled=false -p:AppxBundle=Never
```

The manifest presently uses a development publisher identity (CN=Graphite Launcher Development). For distributing an MSIX, use a trusted signing certificate whose subject exactly matches the manifest publisher. Do not commit signing keys or install untrusted certificates. A successful build alone is not the same as deploying. The generated local test package is under GraphiteLauncher/AppPackages. The verified development build produced APPX1707 (extension SDK WinMD has no implementation metadata) and a missing mspdbcmf.exe warning (no symbols package). Runtime registration still requires testing; use Visual Studio Deploy with the packaged profile for local development, without changing the package publisher identity.

## Configuration

The first successful extension start creates launchers.json in the application's local data directory. Open Graphite Launcher > Edit launchers to locate and edit it. An unpackaged debug run falls back to the GraphiteLauncher directory under LocalAppData.

The list order is the Dock order. Add an object to add a launcher, remove an object to remove it, and move objects to reorder. Preserve each existing id when renaming or changing its icon to keep pinned items resolvable. The appId kind accepts registered IDs from Get-StartApps; the path kind accepts an existing fully-qualified .exe or .lnk path. Environment variables are supported for path and iconPath. Relative icon paths resolve from the extension's assets directory root; absolute paths can reference your own icons.

```json
{
  "version": 1,
  "launchers": [
    {
      "id": "terminal",
      "name": "Windows Terminal",
      "kind": "appId",
      "target": "REPLACE_WITH_ID_FROM_GET_STARTAPPS",
      "iconPath": "Assets/Graphite/Terminal.ico"
    },
    {
      "id": "example",
      "name": "Example executable",
      "kind": "path",
      "target": "C:\\path\\to\\example.exe",
      "iconPath": "C:\\path\\to\\example.ico"
    }
  ]
}
```

Find installed app IDs in PowerShell:

```powershell
Get-StartApps | Sort-Object Name
```

Existing blank app IDs are checked on startup. Clicking a button with an empty app ID reads the current settings and retries discovery if needed. Reload launchers also retries the scan (up to 20 seconds). Blank registered-app targets are filled only when a unique match exists; existing targets, icon paths, IDs, order, and executable-path launchers are preserved. If no unique match can be found, edit the target manually. Invalid JSON is not overwritten; a reload retains the previously loaded launchers and displays an error on the Reload launchers row.

## Smoke tests

Run the dependency-free target resolution tests from the repository root:

```powershell
dotnet run --project tests/GraphiteLauncher.SmokeTests -- --discover
```

Use --repair-test on Windows with all four default apps installed to verify recovery and persistence in a temporary configuration. Omit both flags for synthetic tests only. The optional live test verifies that Windows Start app discovery returns entries, not that the apps launch from Command Palette.

The optional --activate-files test opens Files through the direct Windows activation API and reports its HRESULT and elapsed request time. Run this in a normal Windows desktop session. The timer excludes discovery and does not measure time until the window is visible. The restricted build session returned access denied (0x80070005).

## Project structure

- GraphiteLauncher/ — packaged C# extension
- Models/ — configuration and source-generated JSON serialization
- Services/ — app discovery, launch dispatch and configuration persistence
- Pages/ — Command Palette list page
- Assets/Graphite/ — provided Graphite Monochrome v2 icons and vector sources

## Verification checklist

- Build a signed or development-deployed MSIX, then verify discovery in Command Palette.
- Pin the Graphite band at the top, compact size, dark acrylic.
- Verify all four custom icons render correctly and launch their actual registered apps.
- Add a Win32 .exe launcher and verify launch, custom icon, reorder and remove.
- Restart PowerToys; verify order/configuration and pinned IDs survive.
- Edit invalid JSON; verify error and previous configuration preservation.
- Confirm existing Dock bands and taskbar behavior remain unchanged.

## Attribution

Microsoft starter template sourced from PowerToys at commit 0aadbb8c8229ad86d92aa143fc94b909ee47d173; see LICENSE-MICROSOFT.txt and source headers. Official docs: https://learn.microsoft.com/windows/powertoys/command-palette/creating-an-extension and https://learn.microsoft.com/windows/powertoys/command-palette/adding-dock-support.

Graphite Monochrome v2 uses Lucide 0.456.0 outline icon artwork supplied by the project owner. Attribution and license are included in GraphiteLauncher/Assets/Graphite/LICENSE-LUCIDE.txt. Microsoft, PowerToys, and application names belong to their respective owners. This is an independent project, not affiliated with Microsoft.


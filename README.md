# Graphite Launcher

Graphite Launcher is a native C# extension for the Microsoft PowerToys Command Palette Dock. Version 0.7.0 is a release candidate for Windows 11.

## Customize the Dock

Open **Graphite Launcher** from Windows Start or run **Configure Graphite Launcher** in Command Palette. Choose **Main Applications**, **Media Controls** or **System Info**. Pick a preset and click **Add**. You can add apps or custom shortcuts to any band. Select a row to edit its name, choose an installed app, browse for an executable or shortcut, or pick an icon. Use the arrows to set the Dock order. **Save changes** writes all three lists locally and the extension watches for updates. **Cancel** discards edits.

The editor sidebar separates Dock Customization, Dock Appearance, Graphite Notifications and Settings into collapsible branches with indented child pages.

For a built-in control, change its action or select an action already in the band to swap their positions. Remove a control to return it to the Add menu. Select **Automatic** to restore live artwork after choosing a fixed icon. Use **Show name on the Dock** or **Show live value on the Dock** to set labels per item. In the compact Dock, enable **Show titles** for each band that needs any labels. Graphite sends an empty title for icon-only items, so PowerToys can collapse the text column. Now playing keeps its live title by default. In larger Dock sizes, turn off **Show subtitles** to hide secondary text. Device batteries share a single position and style, expanding to a separate item per reporting device.

Presets include Command Palette (âŒ˜), Terminal, Spotify, ChatGPT, Claude, the default browser, Files, File Explorer and custom shortcuts. To use another file manager, select the Files row and choose another app or executable. This affects only the Dock. The browser preset resolves the current Windows HTTPS handler at launch.

### Productivity

Open **Settings > General** to pin the current editor window, start a 25-minute focus timer or a 5-minute break, and pause, resume or reset a session. The timer continues while minimized and ends when the editor closes. Graphite Do Not Disturb silences its completion sound.

Use **Save note** to keep a scratchpad in a local plain-text file alongside your settings. Notes are excluded from profile presets. Closing the editor discards unsaved note edits.

## Dock bands

Use **Edit Dock** to add any combination of the three Graphite bands, then save the layout.

- **Main Applications** restores matching windows before launching. The launcher matches registered app IDs and full executable paths. Windows can limit focus changes. Shortcuts, tray apps and hosted windows can fall back to normal launch.
- **Media player controls** has previous, play/pause, next, one speaker, and the current track. Click the speaker to open the audio panel; use the wheel to adjust volume or right-click the hover surface to mute. Playback state follows Windows media session events with a periodic fallback. Click the track to restore or activate the application that owns the current Windows media session. Graphite looks for a matching window by its shell or process app ID, or a recognized executable, preferring a window whose title contains the media title. Tray-only players are activated via their registered app or existing executable (including Spotify's single-instance behavior). Full title and artist remain in the tooltip. Artwork uses recognized monochrome marks, registered app logos or the installed executable's icon, including Microsoft Edge. YouTube is shown only when Windows metadata identifies it; otherwise the actual browser icon (or a browser glyph if unavailable) is shown. Windows does not expose a browser tab ID or reliable website identity through the media session, and can restrict foreground activation.
- **System info** opens native Graphite Wi-Fi, Bluetooth and notification panels without needing the taskbar. Each connected accessory reporting a percentage gets its own indicator. Windows device categories and names distinguish phones, mice, keyboards and headphones. Click a percentage for details. The computer charge, local digital clock and Notification Center complete the band.

Graphite uses Windows APIs for these bands. Media Controls, System Center and Paired Devices can run independently alongside it. The Command Palette SDK does not provide a way to embed their Dock controls inside a Graphite band.

### Quick panels

Click the Wi-Fi, Bluetooth, bell or speaker icon to open a searchable Graphite panel. Move the pointer outside the Dock, the gap between it and the panel, and the 8-DIP invisible hover margin around the panel for about 120 milliseconds to close it (with a short opening grace period). The margin does not intercept clicks. Escape also closes it. Only one panel opens at a time. Audio has a single master slider, mute control, default-device markers and a mixer subpage with individual input/output and per-app session sliders. The mixer starts on the current default output, can switch to all outputs or a specific endpoint, and excludes inactive audio sessions. Where session metering is available, quiet running streams are hidden after a short audio activity grace period. Selecting a non-default endpoint sets all three Windows audio roles using the optional, undocumented PolicyConfig interface. Windows can restrict app-session access; the Windows mixer/settings links remain available. Wi-Fi scans on opening, puts nearby networks first, disconnects the current network on click, and requests a personal-network password through a masked prompt if existing credentials fail. Wi-Fi/location permission is required; enterprise or unsupported authentication uses Windows settings. Bluetooth lists paired devices, connection state and available battery percentages. Click to request a Classic service discovery or LE GATT connection, or send a targeted disconnect request without unpairing. Some devices and profiles still require Windows settings or device-side reconnect; Windows may reconnect a device automatically. Notification access requires explicit Windows permission; the panel reads current toast notifications locally and lets you dismiss individual notifications or clear all. It does not activate other applicationsâ€™ notification buttons or read notification history. All panels have a Windows settings fallback. Click the laptop battery indicator for a live charge gauge, power state, discharge time, battery health and capacity where hardware reports them. In Settings > Appearance, change menu and banner opacity independently, surface color, corner radius, hover dismissal delay, compact battery artwork. Battery symbols and percentage labels remain plain because the supported Dock API does not expose styling of the label background. These are translucent surfaces, not desktop blur; the Dock host controls the remaining icon-to-label spacing.

### Graphite Notifications

The sidebar groups Dock Customization, Dock Appearance, Graphite Notifications and Settings. Graphite Launcher opens the editor from Main Applications. Remove it and save to hide it, or add it again from the preset picker.

Open Notifications and select an installed app or recent sender. The switch controls both Graphite destinations. The checkboxes select banners and notification center independently. Mutes pause only banners for 15, 30 or 60 minutes or until unmuted. Timed periods start when selected. Save changes to apply these choices. Presets retain sender rules and absolute expiry times. Global DND and the banner preference still apply. Clear all dismisses only senders included in the Graphite center. Windows controls native pop-ups, sounds and lock-screen previews separately. The notification settings link opens Windows settings for those options.

### Profile presets and applying settings

Save changes now applies the current draft without closing the editor. In Settings > Profile presets, save and load named JSON profiles in Documents/Graphite Launcher/Saved Presets. Each includes all three bands, ordering, shortcuts, icon paths, appearance, taskbar/live tray preferences, world clocks, the Graphite banner preference, and Do Not Disturb. Loading a preset stages a draft; Save changes applies it. Custom artwork and executable paths remain references to existing files, not copies. Windows notification permissions and settings are not changed by loading a Graphite profile.

### World clocks and notification banners

The Dock's automatic clock uses the host's readable single-line 24-hour HH:mm text, updated every minute; an empty SDK icon replaces the old transparent clock bitmap. The host may still reserve its fixed icon space. Click it to see local time and saved world clocks. Add cities from the searchable list or Windows time-zone catalog; remove saved clocks with the Remove button. Saved clocks are stored locally in world-clocks.json and follow daylight saving rules.

In the notification panel, turn **Graphite banners** on to opt in to a local mirror of newly delivered Windows notifications. Rounded Graphite cards appear near the top-right of the primary display, close after five seconds unless hovered, and click through to Graphite's notification center. The listener does not replay existing notifications at startup or change native banner settings. Windows banners may also appear until you change their settings; Graphite cannot guarantee that its mirrors follow the native Do Not Disturb banner suppression policy. The preference is local and off by default. Graphite Do Not Disturb is an independent, persistent switch in Settings > Notifications and at the top of the Graphite notification center. Both switches apply immediately (a loaded profile applies when saved). It pauses and dismisses Graphite banners without clearing Windows notifications or changing native Windows DND. Notifications delivered during the quiet period are not replayed after resuming.

Banners and notification center rows share app icons. Phone Link messages labelled WhatsApp use the desktop WhatsApp icon or a local green phone symbol when unavailable. Delivery rules still belong to Phone Link. During a timed or indefinite mute, **Unmute** replaces **Until I unmute**. Select **Save changes** to apply sender edits.

Notification banners measure their text, growing for longer messages and removing empty body space. App artwork comes from the Windows notification sender or installed shell icon, with a bell only as a fallback. Successful icons are cached in memory; only the three newest eligible notifications in a burst are rendered as banners, while the notification center retains all eligible notifications.

**Lock screen:** Graphite does not yet register a Windows widget provider. The notification settings link opens Windows lock screen settings; native Windows notifications remain governed by Windows. A real Graphite lock-screen widget needs a packaged Windows App SDK widget provider supporting the Small size, plus validation on the intended Windows build. It should expose only a notification count by default, not private message contents.

### Search the tray

In **System Info**, add **System tray** and save. Existing tray shortcuts keep the same ID. Click the chevron to open Graphite's searchable list. Type a name or tooltip, use the arrow keys to select, and press Enter or double-click to open. F5 refreshes the list and Esc closes it. Moving the pointer outside also dismisses the flyout.

The list does not require a visible taskbar. Graphite requests a snapshot of Explorer's active icons through the optional, undocumented ITrayNotify interface. If unavailable, it matches running programs to the current user's saved notification icons. If no processes match, it labels the list as saved icons, which can include inactive apps. Graphite never runs executables from the notification icon cache.

**Experimental live tray:** In the Windows editor, select the gear-shaped **Settings** tab, enable **Live system tray** under **Experimental features**, and save. The preference persists across restarts and starts ManagedShell 0.0.379 automatically on the next flyout opening. When off, the snapshot opens as before and you can manually click **Start experimental live tray**. With the permanent toggle on, the receiver is retained between flyouts to avoid repeated Explorer shell re-registration and window movement. Closing a manually started temporary session still releases its receiver. Icons are monochrome by default; **Original colors** shows unmodified artwork. Enter/double-click forwards a left-click callback; right-click/Shift+F10 requests the app's own context menu. Some applications require their original taskbar or special handling and may ignore callbacks. Graphite no longer uses taskbar UI Automation or temporarily reveals the taskbar to invoke an icon. Snapshot-only mode can focus an existing window, but cannot open a native tray menu.

Explorer-owned tray icons are excluded from Graphite's list because the dock already provides system controls. Live refresh updates rows in place and preserves the scroll position and selected icon.

ManagedShell is a shell replacement library, not a supported Windows notification-area API. It creates another `Shell_TrayWnd` and broadcasts `TaskbarCreated`; it may affect shell helpers that locate a taskbar by class name (including TaskbarHider). The library can temporarily change the Explorer auto-tray preference to collect icons. Stop live tray, disable the permanent option, or exit Graphite to dispose the persistent receiver. A temporary session also ends when its flyout closes. Initial startup or final teardown may still affect Explorer. Test manually on the intended Windows 11 build, especially while TaskbarHider is running, before relying on it. No shell replacement, injection, or scheduled task is installed by Graphite.

### Taskbar hider

In the Windows editor's **Settings** tab, enable **Taskbar hider** and save. The built-in hider runs while the Graphite extension is loaded in Command Palette, hides only the real Explorer taskbars (including secondary monitors), and skips the temporary ManagedShell window. The **Taskbar** button inside the tray flyout requests a five-minute pause or early resume. Turning the setting off or normally exiting the extension restores only taskbars it hid. If the process is forcibly terminated, restarting Explorer may be necessary to restore them.

The built-in service defers to the existing separate TaskbarHider helper when its named control event is present, so the two do not fight. Disable the external helper's scheduled logon task and stop the helper before switching to the built-in hider. Graphite does not modify scheduled tasks automatically. Both feature settings default to off for existing profiles and are stored locally in `launchers.json`.

### Icon files

Graphite renders its vector marks, controls and clock to transparent Windows icon files in its local app cache. Both Dock themes receive absolute file paths. Repeated images share a file, and a different image gets a new path to prevent stale artwork. Terminal and Files continue to use their bundled icons. Other Command Palette extensions can remain disabled.

### Pointer gestures

Click âŒ˜ to open Command Palette through its registered protocol. Hovering for about half a second also requests search. Hovering over the speaker displays a small wheel surface. One notch changes system output by two percentage points.

The current Dock SDK has no per-button hover or wheel event. Graphite checks the window under the pointer and uses Windows UI Automation only inside the Command Palette process to identify the speaker and Command Palette buttons via their tooltips. The volume surface receives ordinary WPF mouse events while visible. There are no global input hooks. If the host omits accessible tooltip text or the window cannot be identified, these gestures are unavailable. The native click commands still work.

## Development

1. Install the .NET 10 SDK (the repository's global.json permits later 10.0 feature bands).
2. Install Visual Studio with the workloads listed in .vsconfig, including the Windows SDK and Windows application development tools. Enable Windows Developer Mode if required for local deployment.
3. Open GraphiteLauncher.sln in Visual Studio.
4. Exit PowerToys and stop any previous Graphite Launcher debug session before redeploying to avoid a locked executable. Choose Debug and x64 or ARM64 to match your device, then Build > Deploy GraphiteLauncher (the packaged profile).
5. In Command Palette run Reload, open Graphite Launcher, and pin its Dock band. For changes to launchers.json, use Reload launchers inside the extension. Reload also retries discovery for blank registered-app targets.

Build an unsigned x64 development MSIX from a Windows terminal:

```powershell
dotnet restore GraphiteLauncher.sln
dotnet build GraphiteLauncher/GraphiteLauncher.csproj -c Debug -p:Platform=x64 -p:GenerateAppxPackageOnBuild=true -p:AppxPackageSigningEnabled=false -p:AppxBundle=Never
```

The local development MSIX is unsigned. Use Visual Studio Deploy for development. Distribution requires a trusted signing certificate matching the publisher in Package.appxmanifest. Keep signing keys out of Git. A warning about missing mspdbcmf.exe means the optional symbols package is unavailable.

### Microsoft Store package

The Store build uses the opt-in `GraphiteStoreBuild` property and `Package.Store.appxmanifest`, containing the reserved Store product identity. Build the unsigned x64 MSIX for Partner Center:

```powershell
dotnet build GraphiteLauncher/GraphiteLauncher.csproj -c Release -p:Platform=x64 -p:GraphiteStoreBuild=true -p:GenerateAppxPackageOnBuild=true -p:AppxPackageSigningEnabled=false -p:AppxBundle=Never -p:UapAppxPackageBuildMode=SideloadOnly
```

Upload the MSIX from `GraphiteLauncher/AppPackages/Store/` to Partner Center. Microsoft handles Store signing after certification. Keep both manifest versions and extension registrations in sync before future releases. Store and development packages have different identities; back up configuration through profile presets before switching, and avoid running both providers side by side.

## Configuration

The local launchers.json file is also accessible from **Graphite Launcher â†’ Edit launchers**. The editor checks for concurrent changes before replacing the file. The first upgrade from version 1 inserts the Command Palette shortcut and replaces only the original Spotify and ChatGPT placeholders. Version 2 preserves removals. Version 3 adds optional `media` and `systemInfo` arrays. Missing lists use the default controls. An empty list stays empty. Built-in items use kind `control`, an action target such as `media.toggle`, and an empty `iconPath` for automatic artwork. Optional `showLabel` controls the name or live value. Each launcher ID stays the same through renames and reordering.

Kinds include `appId` (Get-StartApps ID), `path` (absolute .exe or .lnk), `palette` (Command Palette) and `browser` (default browser). Use a bundled `graphite:` icon name, an asset path relative to the package, or an absolute icon path. Path and icon fields allow environment variables.

```json
{
  "version": 3,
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

The Debug executable also accepts `--check-desktop` for non-interactive WPF, icon file, media and system band checks on a disposable test profile.

## Project structure

- GraphiteLauncher/ â€” packaged C# extension
- Models/ â€” configuration and source-generated JSON serialization
- Services/ â€” app discovery, launch dispatch and configuration persistence
- Pages/ â€” Command Palette list page
- Bands/ â€” media, system and pointer handling
- Editor/ â€” WPF launcher settings and volume surface
- Artwork/ â€” monochrome vector rendering and brand paths
- Assets/Graphite/ â€” provided Graphite Monochrome v2 icons and vector sources

## Verification checklist

- Build a signed or development-deployed MSIX, then verify discovery in Command Palette.
- Pin the Graphite band at the top, compact size, dark acrylic.
- Verify all four apps, the âŒ˜ click and dwell, speaker panel, right-click mute and wheel, external mute changes, media source changes, clicking Now playing for an open/minimized/tray-only Spotify, and a YouTube video in Edge. Check the media app icon and foreground window.
- Check hover dismissal, the Graphite Wi-Fi, Bluetooth, audio and notification panels, permissions, endpoint selection, device levels and live digital/world-clock times.
- Add a Win32 .exe launcher and verify launch, custom icon, reorder and remove.
- Restart PowerToys; verify order/configuration and pinned IDs survive.
- Edit invalid JSON; verify error and previous configuration preservation.
- Confirm existing Dock bands and taskbar behavior remain unchanged.

## Attribution

The Microsoft starter template comes from PowerToys commit 0aadbb8c8229ad86d92aa143fc94b909ee47d173. See LICENSE-MICROSOFT.txt, the source headers and the official guides for [extensions](https://learn.microsoft.com/windows/powertoys/command-palette/creating-an-extension) and [Dock support](https://learn.microsoft.com/windows/powertoys/command-palette/adding-dock-support).

Graphite Monochrome v2 uses Lucide 0.456.0 outline icon artwork supplied by the project owner. Attribution and license are included in GraphiteLauncher/Assets/Graphite/LICENSE-LUCIDE.txt. Microsoft, PowerToys, and application names belong to their respective owners. This is an independent project, not affiliated with Microsoft.

The experimental live tray uses [ManagedShell](https://github.com/cairoshell/ManagedShell), version 0.0.379, by the ManagedShell contributors under Apache-2.0; see GraphiteLauncher/Assets/Graphite/LICENSE-MANAGEDSHELL.txt.

Brand paths for Spotify, OpenAI, Claude, YouTube, Chrome and Firefox come from [Simple Icons v13.21.0](https://github.com/simple-icons/simple-icons/tree/13.21.0/icons) under [CC0-1.0](https://github.com/simple-icons/simple-icons/blob/13.21.0/LICENSE.md). The respective owners retain their trademark rights. The monochrome marks identify launch targets and playback sources.





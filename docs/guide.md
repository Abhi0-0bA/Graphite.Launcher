# Graphite Launcher — Reference Guide

For a quick overview and installation, see the [README](../README.md).

Graphite Launcher is a native C# extension for the Microsoft PowerToys Command Palette Dock. The 0.9.0 development build targets Windows 11 on x64 and ARM64. Published by Abhiraj Singh.

## Startup, tray and duplicate pins

Windows Start, tray activation and PowerToys share one Graphite process per interactive session. Reopening the editor brings the existing window forward. The first opening per process animates when Windows animations are enabled. In **Settings > General**, **Close to System Tray** keeps the editor available with its current draft. Turn it off and save if closing the window should quit.

Choose **Quit Graphite Launcher** from its tray icon to clear the live bands, stop the Graphite banner listener and managed shortcuts, and restore the taskbars Graphite hid. The saved pins and settings remain. A same-sign-in PowerToys relaunch is suppressed until you open Graphite from Start again. If PowerToys cached a disconnected provider, reload Command Palette. Graphite never changes the native Windows banner settings.

A repeated entire band can be a second pin in PowerToys' saved layout. Exit PowerToys and choose **Settings > General > Repair duplicate Dock pins**. With a local Release build, double-click `scripts/Repair-Dock.cmd` or run `GraphiteLauncher.exe --repair-dock` without installing the package. Confirm the repair, then restart PowerToys. The tool compares exact Graphite pins within each section, keeps the first copy, and saves a dated backup next to Command Palette's settings.json before replacing the file. Different options, sections and other extensions are preserved. If the installed PowerToys version uses a different layout or denies access, remove extra pins using Command Palette settings.

## Customize the Dock

Open **Graphite Launcher** from Windows Start or run **Configure Graphite Launcher** in Command Palette. Choose **Running Applications**, **Media Controls** or **System Band**. Pick a preset and click **Add**. You can add apps or custom shortcuts to these three bands. Select a row to edit its name, choose an installed app, browse for an executable or shortcut, or pick an icon. Use the arrows to set the Dock order. **Save changes** writes all three lists locally and the extension watches for updates. **Close** follows the tray setting. Only saved edits reach the Dock.

The Dock preview follows the current draft. The sidebar groups Dock, Personalization and Settings, with a direct link to the project on GitHub.

For a built-in control, change its action or select an action already in the band to swap their positions. Remove a control to return it to the Add menu. Select **Automatic** to restore live artwork after choosing a fixed icon. Use **Show name on the Dock** or **Show live value on the Dock** to set labels per item. In the compact Dock, enable **Show titles** for each band that needs any labels. Graphite sends an empty title for icon-only items, so PowerToys can collapse the text column. Now playing keeps its live title by default. In larger Dock sizes, turn off **Show subtitles** to hide secondary text. Device batteries share a single position and style, expanding to a separate item per reporting device.

Presets include the Command browser (⌘), an optional Command Palette shortcut, Terminal, Spotify, ChatGPT, Claude, the default browser, Files, File Explorer and custom shortcuts. To use another file manager, select the Files row and choose another app or executable. This affects only the Dock. The browser preset resolves the current Windows HTTPS handler at launch.

### Productivity

Open **Settings > General** to pin the current editor window, start a 25-minute focus timer or a 5-minute break, and pause, resume or reset a session. The timer continues while minimized and ends when the editor closes. Graphite Do Not Disturb silences its completion sound.

Use **Save note** to keep a scratchpad in a local plain-text file alongside your settings. Notes are excluded from profile presets. Closing the editor discards unsaved note edits.

## Dock bands

Use **Edit Dock** to add any combination of the three Graphite bands, then save the layout.

- **Running Applications** is available under **Dock** in Graphite. Use **Edit Dock → +** in Command Palette to add the band. [See setup and rendering preferences](desktop-features.md).
- **Running Applications** restores matching windows before launching. The launcher matches registered app IDs and full executable paths. Windows can limit focus changes. Shortcuts, tray apps and hosted windows can fall back to normal launch.
- **Media player controls** has previous, play/pause, next, one speaker, and the current track. Click the speaker to open the audio panel; use the wheel to adjust volume or right-click the hover surface to mute. The button shows Pause during playback and Play when paused. Graphite reads Windows media session events and checks again after transitions, independently of title and artwork lookups. Click the track to restore or activate the application that owns the current Windows media session. Graphite looks for a matching window by its shell or process app ID, or a recognized executable, preferring a window whose title contains the media title. Tray-only players are activated via their registered app or existing executable (including Spotify's single-instance behavior). Full title and artist remain in the tooltip. Artwork uses recognized monochrome marks, registered app logos or the installed executable's icon, including Microsoft Edge. YouTube is shown only when Windows metadata identifies it; otherwise the actual browser icon (or a browser glyph if unavailable) is shown. Windows does not expose a browser tab ID or reliable website identity through the media session, and can restrict foreground activation.
- **System Band** opens native Graphite Wi-Fi, Bluetooth and notification panels without needing the taskbar. Each connected accessory reporting a percentage gets its own indicator. Windows device categories and names distinguish phones, mice, keyboards and headphones. Click a percentage for details. The computer charge, local digital clock and Notification Center complete the band.

Graphite uses Windows APIs for these bands. Media Controls, System Center and Paired Devices can run independently alongside it. The Command Palette SDK does not provide a way to embed their Dock controls inside a Graphite band.

### Quick panels

Click the Wi-Fi, Bluetooth, bell or speaker icon to open a searchable Graphite panel. Panels stay open when the pointer leaves. Click elsewhere (including the Dock), switch windows or press Escape to dismiss. Scrollable lists reserve a separate track. Motion respects the Windows animation preference. Only one panel opens at a time. Audio has a single master slider, mute control, default-device markers and a mixer subpage with individual input/output and per-app session sliders. The mixer starts on the current default output, can switch to all outputs or a specific endpoint, and excludes inactive audio sessions. Where session metering is available, quiet running streams are hidden after a short audio activity grace period. Selecting a non-default endpoint sets all three Windows audio roles using the optional, undocumented PolicyConfig interface. Windows can restrict app-session access; the Windows mixer/settings links remain available. Wi-Fi scans on opening, puts nearby networks first, disconnects the current network on click, and requests a personal-network password through a masked prompt if existing credentials fail. Wi-Fi/location permission is required; enterprise or unsupported authentication uses Windows settings. Bluetooth lists paired devices, connection state and available battery percentages. Click to request a Classic service discovery or LE GATT connection, or send a targeted disconnect request without unpairing. Some devices and profiles still require Windows settings or device-side reconnect; Windows may reconnect a device automatically. Notification access requires explicit Windows permission; the panel reads current toast notifications locally and lets you dismiss individual notifications or clear all. It does not activate other applications’ notification buttons or read notification history. All panels have a Windows settings fallback. Click the laptop battery indicator for a live charge gauge, power state, discharge time, battery health and capacity where hardware reports them. In Settings > Appearance, change menu and banner opacity independently, surface color, corner radius, banner duration and compact battery artwork. The automatic battery icon fills in proportion to the current charge. The Dock host controls the percentage label background. These are translucent surfaces, not desktop blur; the Dock host controls the remaining icon-to-label spacing.

### Graphite Notifications

Graphite Launcher opens the editor from Running Applications. Remove it and save to hide it, or add it again from the preset picker.

Open Notifications and select an installed app or recent sender. The switch controls both Graphite destinations. The checkboxes select banners and notification center independently. Mutes pause only banners for 15, 30 or 60 minutes or until unmuted. Timed periods start when selected. Save changes to apply these choices. Presets retain sender rules and absolute expiry times. Global DND and the banner preference still apply. Clear all dismisses only senders included in the Graphite center. Windows controls native pop-ups, sounds and lock-screen previews separately. The notification settings link opens Windows settings for those options.

### Profile presets and applying settings

Save changes now applies the current draft without closing the editor. In Settings > Profile presets, save and load named JSON profiles in Documents/Graphite Launcher/Saved Presets. Each includes the three editable lists, running-window tracking, rendering preferences, ordering, shortcuts, icon paths, appearance, taskbar/live tray preferences, world clocks, the Graphite banner preference, and Do Not Disturb. Loading a preset stages a draft; Save changes applies it. Custom artwork and executable paths remain references to existing files, not copies. Windows notification permissions and settings are not changed by loading a Graphite profile.

### World clocks and notification banners

The Dock's automatic clock uses the host's readable single-line 24-hour HH:mm text, updated every minute; an empty SDK icon replaces the old transparent clock bitmap. The host may still reserve its fixed icon space. Click it to see local time and saved world clocks. Add cities from the searchable list or Windows time-zone catalog; remove saved clocks with the Remove button. Saved clocks are stored locally in world-clocks.json and follow daylight saving rules.

In the notification panel, use **Graphite banners** to control a local mirror of newly delivered Windows notifications. Banners default to on once Windows allows notification access. Turning them off creates a persistent disabled preference. Older versions represented both first run and off by the absence of a file, so users who previously opted out may need to turn them off again. Each banner starts a four-second timer (adjustable from 2 to 10 seconds in Dock Appearance). Moving the pointer onto a banner pauses and resets the countdown. Leaving gives it the full interval again. A banner arriving under a stationary pointer keeps counting down.

Click a banner, sender header or icon to focus or open the registered sender. Click a message body in the center to select and copy its text, follow web links, or copy a detected verification code. Dismissing a message is a separate action. Graphite never interprets notification content as a launch target. Windows can restrict foreground activation.

The listener does not replay existing notifications at startup or change native banner settings. Windows banners may also appear until you change their settings; Graphite cannot guarantee that its mirrors follow the native Do Not Disturb banner suppression policy. Use **Notifications → Turn off Windows banners in Settings** to change Windows per-app banners. Graphite leaves those choices untouched on exit. Graphite Do Not Disturb is an independent, persistent switch in Settings > Notifications and at the top of the Graphite notification center. Both switches apply immediately (a loaded profile applies when saved). It pauses and dismisses Graphite banners without clearing Windows notifications or changing native Windows DND. Notifications delivered during the quiet period are not replayed after resuming.

Banners and notification center rows share app icons. For recognized Phone Link and KDE Connect app labels, Graphite prefers a matching installed app, then a bundled brand icon or initials. Clicking falls back to the relay when no matching desktop app is installed. Delivery and mute rules still belong to the relay. No access to remote phone apps or specific conversations is implied. Previews use local Google Noto PNGs for supported emoji sequences and fall back to Windows fonts. Expanded selectable messages preserve original text. The first build fetches three pinned, SHA-512 verified artwork archives. See NOTICE.md for attribution.

Notification banners measure their text, growing for longer messages and removing empty body space. App artwork comes from the Windows notification sender or installed shell icon, with a bell only as a fallback. Successful icons are cached in memory; only the three newest eligible notifications in a burst are rendered as banners, while the notification center retains all eligible notifications.

**Lock screen:** Graphite does not yet register a Windows widget provider. The notification settings link opens Windows lock screen settings; native Windows notifications remain governed by Windows. A real Graphite lock-screen widget needs a packaged Windows App SDK widget provider supporting the Small size, plus validation on the intended Windows build. It should expose only a notification count by default, not private message contents.

### Search the tray

In **System Band**, add **System tray** and save. Existing tray shortcuts keep the same ID. Click the chevron to open Graphite's searchable list. Type a name or tooltip, use the arrow keys to select, and press Enter or double-click to open. F5 refreshes the list and Esc closes it. Click outside or switch windows to dismiss the flyout.

The list does not require a visible taskbar. Graphite requests a snapshot of Explorer's active icons through the optional, undocumented ITrayNotify interface. If unavailable, it matches running programs to the current user's saved notification icons. If no processes match, it labels the list as saved icons, which can include inactive apps. Graphite never runs executables from the notification icon cache.

**Experimental live tray:** In the Windows editor, enable **Live system tray** under **Settings > Experimental Features**, and save. The preference persists across restarts and starts ManagedShell 0.0.379 automatically on the next flyout opening. When off, the snapshot opens as before and you can manually click **Start experimental live tray**. With the permanent toggle on, the receiver is retained between flyouts to avoid repeated Explorer shell re-registration and window movement. Closing a manually started temporary session still releases its receiver. Icons are monochrome by default; **Original colors** shows unmodified artwork. Enter/double-click forwards a left-click callback; right-click/Shift+F10 requests the app's own context menu. Some applications require their original taskbar or special handling and may ignore callbacks. Graphite no longer uses taskbar UI Automation or temporarily reveals the taskbar to invoke an icon. Snapshot-only mode can focus an existing window, but cannot open a native tray menu.

Explorer-owned tray icons are excluded from Graphite's list because the dock already provides system controls. Live refresh updates rows in place and preserves the scroll position and selected icon.

ManagedShell is a shell replacement library, not a supported Windows notification-area API. It creates another `Shell_TrayWnd` and broadcasts `TaskbarCreated`; it may affect shell helpers that locate a taskbar by class name (including TaskbarHider). The library can temporarily change the Explorer auto-tray preference to collect icons. Stop live tray, disable the permanent option, or exit Graphite to dispose the persistent receiver. A temporary session also ends when its flyout closes. Initial startup or final teardown may still affect Explorer. Test manually on the intended Windows 11 build, especially while TaskbarHider is running, before relying on it. No shell replacement, injection, or scheduled task is installed by Graphite.

### Taskbar hider

In the Windows editor's **Settings** tab, enable **Taskbar hider** and save. The built-in hider runs while Graphite is running, hides only the real Explorer taskbars (including secondary monitors), and skips the temporary ManagedShell window. The **Taskbar** button inside the tray flyout requests a five-minute pause or early resume. Turning the setting off or normally exiting the extension restores only taskbars it hid. If the process is forcibly terminated, restarting Explorer may be necessary to restore them.

The built-in service defers to the existing separate TaskbarHider helper when its named control event is present, so the two do not fight. For the recognized legacy helper, **Transfer taskbar control** asks before disabling the matching logon task and stopping it. Save changes to use Graphite. Re-enable the legacy task in Task Scheduler to revert the transfer. Turning the built-in hider off and saving offers an optional Explorer restart. Finish file transfers first because open folder windows may close. Graphite does not modify scheduled tasks automatically. Both feature settings default to off for existing profiles and are stored locally in `launchers.json`.

### Icon files

Graphite renders its vector marks, controls and clock to transparent Windows icon files in its local app cache. Both Dock themes receive absolute file paths. Repeated images share a file, and a different image gets a new path to prevent stale artwork. Terminal and Files continue to use their bundled icons. Other Command Palette extensions can remain disabled.

### AutoHotkey and pointer gestures

In **Settings > AutoHotkey**, install v2 if necessary, then select Start or Command Palette for Win, and Windows File Explorer, Files or a local application for Win+E. The master switch defaults to off. Save changes to start or stop the managed script. Selecting both Windows defaults needs no hook. **Retire old startup script** checks the original script, backs up its Startup link in Documents/Graphite Launcher/Scripts, and requests a normal exit from that script. Restore the link to Startup to undo this. Graphite does not stop unrelated scripts.

**New script** creates an editable .ahk file from a blank, Command Palette and Files, always-on-top, or date template. Run custom scripts separately. On ARM64, the launcher runs natively. The optional v2 interpreter can use Windows x64 emulation if needed.


The optional AutoHotkey v2 script in scripts/CommandPalette.ahk brings the topmost Files window forward on Win+E, restoring it if minimized. If no Files window is open, it starts Files using the files-stable.exe alias. When the alias is missing, disabled, or fails to launch, Win+E opens Windows File Explorer. Win combinations such as Win+E and Win+R cancel the solo tap regardless of which key is released first. Holding either Windows key for 400 ms or longer does nothing on release. A shorter solo Windows-key tap opens Command Palette or brings its existing window forward. Both Win and managed Win+E leave an already focused target alone and restore a minimized window. If the palette is hidden or its main English window title cannot be identified, the preset opens the registered URI. Repeated URI requests within one second are suppressed. It falls back to Start if URI activation fails. The script sends no Space keystrokes to the active app. Avoid running a separate copy alongside managed shortcuts. In **AutoHotkey**, turn **Graphite shortcut script** off and save. Graphite stops its managed process and checks for the original unmodified Command Palette.ahk in Documents\AutoHotkey. If Windows refuses to close that copy, exit it from its tray icon and refresh. Saving does not change scheduled tasks or stop your custom scripts.

Click the Command icon to open or focus the current default browser. The optional Command Palette shortcut opens the palette through its registered protocol and requests search on hover. Hovering over the speaker displays a small wheel surface. One notch changes system output by two percentage points.

The current Dock SDK has no per-button hover or wheel event. Graphite checks the window under the pointer and uses Windows UI Automation only inside the Command Palette process to identify the speaker and Command Palette buttons via their tooltips. The volume surface receives ordinary WPF mouse events while visible. There are no global input hooks. If the host omits accessible tooltip text or the window cannot be identified, these gestures are unavailable. The native click commands still work.

## Development

1. Install the .NET 10 SDK (the repository's global.json permits later 10.0 feature bands).
2. Install Visual Studio with the workloads listed in .vsconfig, including the Windows SDK and Windows application development tools. Enable Windows Developer Mode if required for local deployment.
3. Open GraphiteLauncher.sln in Visual Studio.
4. Exit PowerToys and stop any previous Graphite Launcher debug session before redeploying to avoid a locked executable. Choose Debug and x64 or ARM64 to match your device, then Build > Deploy GraphiteLauncher (the packaged profile).
5. In Command Palette run Reload, open Graphite Launcher, and pin its Dock band. For changes to launchers.json, use Reload launchers inside the extension. Reload also retries discovery for blank registered-app targets.

The following builds unsigned development packages for both architectures.

```powershell
dotnet restore GraphiteLauncher.sln
foreach ($platform in 'x64','ARM64') {
    dotnet build GraphiteLauncher/GraphiteLauncher.csproj -c Release -p:Platform=$platform -r "win-$($platform.ToLowerInvariant())" -p:GenerateAppxPackageOnBuild=true -p:AppxPackageSigningEnabled=false -p:AppxBundle=Never -p:UapAppxPackageBuildMode=SideloadOnly
}
```

The local development MSIX is unsigned. Use Visual Studio Deploy for development. Distribution requires a trusted signing certificate matching the publisher in Package.appxmanifest. Keep signing keys out of Git. A warning about missing mspdbcmf.exe means the optional symbols package is unavailable.

### MSI setup

The per-user WiX 5 setup wraps the development MSIX so Command Palette still discovers the packaged COM extension. Install WiX 5 and build a development package first. A layout preview contains no MSIX or deployment actions. For a real installer, omit `-LayoutOnly` and supply a signed development package through `-PackagePath`. Windows validates package trust during deployment. Sign the final MSI separately before distribution. The setup script neither signs packages nor changes certificate trust.

```powershell
.\scripts\Build-Installer.ps1 -Architecture x64 -LayoutOnly
.\scripts\Build-Installer.ps1 -Architecture ARM64 -LayoutOnly
```

Find the results under `GraphiteLauncher/AppPackages/Setup`. The unchecked AutoHotkey option requests an interactive WinGet install after successful setup. Internet and WinGet are needed only for that optional download. You can retry it in Settings. Removing setup removes a matching Graphite version it originally installed. A separately installed package or AutoHotkey remains independently managed.

### Microsoft Store package

The Store build uses the opt-in `GraphiteStoreBuild` property and `Package.Store.appxmanifest`, containing the reserved Store product identity. Run the helper from the repository root to verify each unsigned Partner Center package.

```powershell
.\scripts\Build-Store.ps1 -Architecture x64
.\scripts\Build-Store.ps1 -Architecture ARM64
```

Upload the verified MSIX from `GraphiteLauncher/AppPackages/PartnerCenter/`. The helper checks the embedded name, publisher, publisher display name, version, architecture and signature. Development installers have a separate publisher. Microsoft handles Store signing after certification. Keep both manifest versions and extension registrations in sync before future releases. Store and development packages have different identities; back up configuration through profile presets before switching, and avoid running both providers side by side.

#### Suggested runFullTrust explanation

Graphite Launcher is a desktop extension for the PowerToys Command Palette Dock. Its packaged C# process registers the extension’s COM server, hosts the settings window and tray icon, and uses Windows desktop APIs to launch or focus apps, control audio and media, and manage taskbar visibility. Users can opt in to running an AutoHotkey v2 shortcut preset. These functions require desktop access outside AppContainer. Graphite runs in the signed-in user's session and requests Windows notification access separately.

## Configuration

The local launchers.json file is also accessible from **Graphite Launcher → Edit launchers**. The editor checks for concurrent changes before replacing the file. The first upgrade from version 1 inserts the Command browser shortcut and replaces only the original Spotify and ChatGPT placeholders. Version 2 preserves removals. Existing stock Command Palette icons migrate to the Command browser without changing their IDs or positions. Version 3 adds optional `media` and `systemInfo` arrays. Missing lists use the default controls. An empty list stays empty. Built-in items use kind `control`, an action target such as `media.toggle`, and an empty `iconPath` for automatic artwork. Optional `showLabel` controls the name or live value. Each launcher ID stays the same through renames and reordering.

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

- GraphiteLauncher/ — packaged C# extension
- Models/ — configuration and source-generated JSON serialization
- Services/ — app discovery, launch dispatch and configuration persistence
- Pages/ — Command Palette list page
- Bands/ — media, system and pointer handling
- Editor/ — WPF launcher settings and volume surface
- Artwork/ — monochrome vector rendering and brand paths
- Assets/Graphite/ — provided Graphite Monochrome v2 icons and vector sources

## Verification checklist

- Build a signed or development-deployed MSIX, then verify discovery in Command Palette.
- Pin the Graphite band at the top, compact size, dark acrylic.
- Verify all four apps, the Command icon click, speaker panel, right-click mute and wheel, external mute changes, media source changes, clicking Now playing for an open/minimized/tray-only Spotify, and a YouTube video in Edge. Check the media app icon and foreground window.
- Check outside clicks, Alt+Tab dismissal, active banner hover, selectable messages, copy-code and link actions, the Graphite Wi-Fi, Bluetooth, audio and notification panels, permissions, endpoint selection, device levels and live digital/world-clock times.
- Add a Win32 .exe launcher and verify launch, custom icon, reorder and remove.
- Restart PowerToys; verify order/configuration and pinned IDs survive.
- Edit invalid JSON; verify error and previous configuration preservation.
- Launch from Start twice and from PowerToys. Check the same process and editor, then tray Quit and verify taskbar restoration, stopped shortcuts and no Graphite banners. Check Start relaunch and the next sign-in.
- Test a signed install, update and uninstall on real x64 and ARM64 desktops. Verify the optional WinGet prompt and application behavior with and without AutoHotkey v2.

## Attribution

Graphite Launcher's publisher and developer is **Abhiraj Singh**. Release and MSI builds check package versions, author, company, publisher display names, editor footer, installer manufacturer, CODEOWNERS and the two empty files under `.github/ownership`. Run `scripts/Test-Publisher.ps1` separately to check these values. These checks detect accidental changes. Repository permissions and branch rules control merge access, and package signatures establish trust. Keep private signing material outside the repository.

The Microsoft starter template comes from PowerToys commit 0aadbb8c8229ad86d92aa143fc94b909ee47d173. See LICENSE-MICROSOFT.txt, the source headers and the official guides for [extensions](https://learn.microsoft.com/windows/powertoys/command-palette/creating-an-extension) and [Dock support](https://learn.microsoft.com/windows/powertoys/command-palette/adding-dock-support).

Graphite Monochrome v2 uses Lucide 0.456.0 outline icon artwork supplied by the project owner. Attribution and license are included in GraphiteLauncher/Assets/Graphite/LICENSE-LUCIDE.txt. Microsoft, PowerToys, and application names belong to their respective owners. This is an independent project, not affiliated with Microsoft.

The experimental live tray uses [ManagedShell](https://github.com/cairoshell/ManagedShell), version 0.0.379, by the ManagedShell contributors under Apache-2.0; see GraphiteLauncher/Assets/Graphite/LICENSE-MANAGEDSHELL.txt.

Brand paths for Spotify, OpenAI, Claude, YouTube, Chrome and Firefox come from [Simple Icons v13.21.0](https://github.com/simple-icons/simple-icons/tree/13.21.0/icons) under [CC0-1.0](https://github.com/simple-icons/simple-icons/blob/13.21.0/LICENSE.md). The respective owners retain their trademark rights. The monochrome marks identify launch targets and playback sources.

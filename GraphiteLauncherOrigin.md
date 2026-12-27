# Graphite Launcher — origin and development history

**Abhiraj Singh · Windows 11 · C# / .NET · PowerToys Command Palette**

Graphite began with a question about a desktop setup. If the Command Palette Dock stayed at the top of the screen and the Windows taskbar disappeared, what would still be missing? The first answer was four app shortcuts with matching monochrome icons. The harder answers came during daily use. Where do you find a tray app, switch back to a minimized window, check a headset battery or recover the taskbar when something goes wrong?

This history combines the available project conversations, build and signing reports, and the [41 commits](#commit-record) through [249eeed](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/249eeed168557caf53ff450b8f3a5458d091dffc) on 27 December 2026. It summarizes decisions across chats. Some earlier exchanges survive only as summaries. Dates below follow GitHub UTC dates. Version names identify development milestones and do not by themselves establish publication or Store approval.

## 24 December — from a desktop setup to a project

The starting point was a compact, dark acrylic Dock with a consistent icon set. Existing extensions covered individual needs, but quick controls were grouped behind a single entry. The goal was to put frequent actions directly under the pointer. Hiding the Windows taskbar made those choices consequential. A missing tray icon or a shortcut that launched a second window could interrupt ordinary work.

Abhiraj wanted something useful on his own computer that could also become an open-source portfolio project. He chose a native Command Palette extension with editable shortcuts, custom artwork and an MSIX installation path. Development used AI assistance, with feedback from local builds, screenshots and hands-on testing. The repository became [Abhi0-0bA/Graphite.Launcher](https://github.com/Abhi0-0bA/Graphite.Launcher).

### Getting the first shortcut to work

The v0.1 preview initially hit a missing SDK and Visual Studio workload. On 25 December, with the toolchain in place, the project recorded a successful x64 MSIX build. Deployment exposed a separate problem. A shortcut could exist in the configuration with no usable target.

The early fixes followed the places where that failure surfaced. v0.1.1 recovered targets on reload. v0.1.2 also repaired them at startup and when a Dock item was invoked. v0.1.3 tried direct activation of packaged apps before falling back to Explorer. These changes came from testing real launches and questioning the delay associated with preloading apps.

## 25 December — three bands and an editor

### Opening an app became a window-management decision

v0.2 split the Dock into **Main Applications**, **Media** and **System**. A click on an open app should return to its window, including when minimized. A closed app should launch. Apps that disappear into the tray complicated this rule because a running process does not always have a usable window. Graphite added matching and focus logic while retaining launch fallbacks.

The original command shortcut later gave way to the default browser. That change also mattered for portability. A browser shortcut should follow the machine's chosen browser. The later five-slot preset called for a browser, terminal, available AI client, music player and file manager.

### Making the Dock editable

Editing `launchers.json` was practical for the first tests. Reordering icons, changing artwork and experimenting with labels made a visual editor worthwhile. The v0.3 work added a Windows editor, live profile reload and isolated desktop checks. Default assets had to travel with desktop builds. Dock icons also had to reopen from paths the SDK could use, including icons that changed with mute or clock state.

By the v0.4 work, all three bands could be customized. The editor grew ordering, action selection, icon selection, previews and save/reopen checks. Empty titles had been consuming space, so Graphite collapsed them while retaining useful names, live state and gesture hints. Compact media controls and wheel volume adjustment reduced the need for separate plus and minus buttons.

### The Edge test that changed Now Playing

A video playing in Edge showed a generic music icon. The desired click target was Edge itself. For Spotify, the same control should restore Spotify or reopen it from the tray where possible. v0.4.3 connected media artwork and activation to the playback source, added desktop app and browser resolution, and guarded clicks when there was no source.

### Replacing access lost with the taskbar

An overflow shortcut alone was insufficient. The team added a searchable Graphite tray popup with guarded actions. The System controls also grew a clock, connectivity panels, per-device battery information and notification access. The main design test was whether an everyday action still worked with the Windows taskbar hidden.

## 26 December — tray experiments, notifications and distribution

### Deciding what Graphite can safely control

The ManagedShell experiment offered an opt-in live tray without depending on UI Automation against the taskbar. A saved tray entry can supply a name or image even when there is no live target. Graphite therefore distinguishes browsing saved entries from invoking native actions. Desktop checks cover search, empty results, selection and scroll retention during refresh.

The v0.7 release-candidate period brought notification artwork, sender-specific mute choices and focus controls. Graphite's own Do Not Disturb settings needed to agree across surfaces and avoid replaying a backlog when resumed. Later changes opened notification senders, rendered app marks and Noto emoji locally, and preferred exact sender names to avoid assigning the wrong logo.

### Shell shortcuts and startup

The desktop setup also involved a standalone Windows-key shortcut for Command Palette and Win+E for the Files app. Task Scheduler was explored for startup after a permissions obstacle. The Win+E work restored an existing Files window first and retained Windows File Explorer as a fallback. These integrations explain why Graphite's setup and recovery paths extend beyond the extension DLL.

### Two packaging paths

The v0.8 work refreshed flyouts, media state and notification actions. Preparing for Microsoft Store distribution required a separate identity and build profile. Several commits corrected and validated the reserved display name, including its punctuation and parentheses. A package that builds locally can still have the wrong Store identity. Listing materials, privacy information and certification remained separate steps.

## 27 December — the preview and the unified Dock

### Making the installation recoverable

The tray and Dock began sharing a process. Work on single-instance wake-up, pin repair and a local repair entry point addressed startup and discovery failures. Packaging expanded to x64 and ARM64, with a per-user WiX setup path and optional AutoHotkey support. Publisher checks, artwork attribution and full-trust documentation became part of release preparation.

For the **v0.9.0 preview**, Abhiraj signed both 0.9.0.0 MSIX packages with a self-signed certificate and exported the public certificate. The signing output confirmed success for both architectures. Private keys and local signing configuration stay outside the repository. The [preview notes](docs/release-v0.9.0.md) describe that snapshot. The README was shortened and detailed instructions moved into the [guide](docs/guide.md).

### Why pressing Windows showed a busy cursor

The palette could already be visible, yet another press produced roughly a second of busy-cursor feedback. The hotkey work reduced repeated URI activation and documented a cooldown for solo Windows-key taps. The wider performance request covered startup, idle cost and motion on 120, 144, 240 and 360 Hz monitors.

Graphite's own WPF panels use elapsed-time animation, respect Windows animation preferences and request the active display's refresh rate where available. Opening takes 160 ms, closing 110 ms and banner entry 200 ms. Preview caching and selective updates reduce repeated work. PowerToys renders the Dock itself. The [performance notes](docs/performance.md) distinguish refresh requests from measured frame delivery.

### Experiments and changes of direction

- **Taskbar control.** A temporary tray override was designed to reveal the taskbar for five minutes. The launcher preference controls whether hiding remains enabled. The requested distinction between ordinary exit and stopping Graphite, Command Palette and PowerToys together came from the need for a recovery option.
- **Personalization and power.** Requests included custom menu colors, more specific settings links, a battery-saver shortcut and a useful fallback when battery time stayed on “Estimating”. The work included theme and battery-estimation changes. Host-wide theme synchronization and battery accuracy on individual laptops require device checks.
- **System Band.** The requested preset order became System Tray, Wi-Fi, Bluetooth, Battery, Clock and Notification Centre. The shorter name replaced System Info in the design.
- **Desktop widgets.** The idea included resizable desktop-only tiles for media visualization, a mini-game and shortcut clusters. A widget implementation landed alongside running-window work. Abhiraj then chose to remove desktop widgets and leave them for a possible separate app.
- **Rendering.** Hardware acceleration was introduced as an experiment. The follow-up decision prioritized optimized software rendering by default. GPU use remains opt-in.

### Why Main Applications disappeared

The first Running Applications implementation was hard to find. Graphite made the band discoverable even with tracking disabled and moved its controls into the Dock tree. Using it exposed two more problems. Pinning sent an app to a different band, and the context menu offered **Bring to front** twice because the host already displayed the primary action.

The final change in this history removed the separate Main Applications band. Existing launcher entries became ordered pins inside **Dock → Running Applications**. The editor preview and the band share the same merging rules. Packaged apps can match by app identity, ordinary programs by executable path, and supported shortcuts by their resolved target. The first matching window represents the app.

| Action | Expected result at this snapshot |
| --- | --- |
| Turn Show running apps off | Keep ordered pins and stop periodic window scans. |
| Turn it on | Add open apps after pins and merge matching windows into one entry. |
| Pin an open app | Keep its place among saved shortcuts after it closes. |
| Unpin an open app | Remove the saved pin. With tracking on, the live app remains until closed. |
| Toggle Show labels | Change app names in the preview and Dock without changing pins. |
| Open a live item's menu | Use the host's primary focus action, Pin or Unpin, and Close window. |

The remaining bands are **Running Applications**, **Media** and **System**. The running band retains `org.graphite.launcher.running`. Keeping identities stable matters because PowerToys saves references to them.

## Where development stood

At the last code commit, x64 and ARM64 debug builds completed without warnings. Publisher, smoke, feature and desktop checks passed. The feature tests exercised pin persistence, duplicate windows, context actions, labels and catalog discovery with tracking off and on. A WPF shutdown exception during testing led to draining pending layout work before the test process exited.

The next device check should start with an existing profile. Confirm that saved shortcuts appear, open two windows of a pinned app, inspect the actual PowerToys menu, unpin while running, change modes and restart. Check packaged apps and tray-only apps separately. Then measure panel latency, idle resource usage and frame delivery on real displays. The signed v0.9.0 packages predate the unified band.

For future changes, preserve provider and launcher identities, keep Microsoft template and Lucide attribution, and keep machine-specific profiles, build outputs and signing material out of source control.

## Commit record

Chronological order, oldest first. Each link opens the corresponding change.

### 2026-12-24

- [`238c211`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/238c2110a40e340bf32e24022261e7f41166ad40) Initial commit
- [`480d660`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/480d6608d8f13438ba8d150d06a0836982b5a72d) Initialize Graphite Launcher v0.1 development preview

### 2026-12-25

- [`c49590a`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/c49590a8ca1fb556162627296d430bb013bd3d50) Document successful x64 MSIX build and canonical repository
- [`521e289`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/521e289fba88b47dda872cbc601eafdaf9cc1769) Recover missing launcher targets on reload (v0.1.1)
- [`15e02a4`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/15e02a40e3ff00c9f132afeac394d0221f694a8c) Repair empty app targets at startup and on Dock invocation (v0.1.2)
- [`af54556`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/af54556c8d77ae54d72f004c157262a36cbf6cf1) Try direct packaged app activation before Explorer fallback (v0.1.3)
- [`47f363f`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/47f363fe08da8579a14e236c071284454ed756b6) Add separate media and system Dock bands and focus matching windows (v0.2.0)
- [`95a95df`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/95a95dfb965a5d7405201f3c345dfe4033e06b62) Refresh Graphite Dock bands with media state, per-device batteries, clock and palette gestures
- [`470503e`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/470503ecbdad82d8f7a54f6f8efb7ae1c9fcd2a9) Add a Windows launcher editor, live profile reload and disposable desktop checks
- [`ce5c4fe`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/ce5c4fe4ba4f340ee72242cf65f47cee9e0a7f46) Include default icon assets in desktop builds and test the editor save cycle
- [`1c894b2`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/1c894b20a8e59f97863063c291af498f81d1ec6a) Give Command Palette file-backed Dock icons for controls, app logos and live status
- [`98390e5`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/98390e5214ddfe8864f30fe960b2262c674a8b50) Customize all three Graphite Dock bands, add launcher artwork and an optional Windows tray shortcut
- [`6bda5ae`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/6bda5ae663105d26d5dec811a077c0c6d196aef3) Replace the overflow-only tray button with a searchable Graphite popup and guarded native actions
- [`def154e`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/def154e091e60166b6d0966b6916cfe3d6c4703c) Collapse empty Dock titles across all bands while retaining names and live labels
- [`3a37fdd`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/3a37fdddf5232238d794858f207173f270089afd) Restore now-playing source windows and resolve desktop media app artwork (v0.4.3)

### 2026-12-26

- [`0ab9c97`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/0ab9c97facf96f4003af3164873187b3c47f4072) Prototype opt-in ManagedShell live system tray without taskbar UI Automation
- [`7180c97`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/7180c97a4cc2fe7dfeb44f76b311a6ad5ff76d64) Prepare Graphite Launcher v0.7.0 release candidate
- [`bcfc21b`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/bcfc21bb1d11a582b96db57f037b66e7ac2bf2ee) Share notification artwork, toggle sender mutes, and add focus tools to General
- [`aab18a5`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/aab18a58053e874ef25a7ebe8ac5d274eadebfa1) Add separate Microsoft Store package identity and build profile
- [`02a07f6`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/02a07f6bbd10f3b44a8e59b15eb71bfb15595341) Refresh Graphite flyouts, notification actions, media state and verified Store packaging (0.8.0)
- [`40f06a2`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/40f06a2550fb0f4058e9863b679299fbe1183ef6) Restore or focus an open Files window on Win+E before launching Files
- [`f1ca0fa`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/f1ca0faad476082e5f4713fd586102b4fbc3fd8a) Fall back to Windows File Explorer when Files is unavailable
- [`a354cc4`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/a354cc4f65b07ecbf66477f45fb723a16f328c39) Match reserved Microsoft Store product display name
- [`530e9a3`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/530e9a3a688f902a44274dcecec009c8c985b49b) Verify reserved Store display name in packaged manifest
- [`fcb6dff`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/fcb6dff8cbb1ace47761c74ff62da11c073538b5) Match exact reserved Store name with parentheses
- [`a85a35d`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/a85a35d57750c3e2469af8cf88ecc476c151dd04) Validate parenthesized Store product name

### 2026-12-27

- [`c616b13`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/c616b13444cc06847fc413f972cde33e48a2550e) Open notification senders and render forwarded app artwork and Noto emoji locally
- [`206b3bb`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/206b3bbac562021479bf6e45f2393a81550e1199) Share a single tray and Dock process, repair pins and manage taskbar and Windows shortcuts
- [`a9bc06d`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/a9bc06dda8633529190c57620701c80dcf2b4aaf) Build x64 and ARM64 packages and add per-user WiX setup with opt-in AutoHotkey
- [`404f3ff`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/404f3ff02b4eafb05b8b777ccf12729ed43ee888) Credit Abhiraj Singh across the project, check release metadata and preserve shortcut settings
- [`f1ca3bc`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/f1ca3bcb271bef9dab7f3545cb92bc96006a176d) Prefer exact forwarded app names and verify bundled marks for every declared icon
- [`0d0d514`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/0d0d5140cc5ff421e5d2bccad6647dd7b09f27cc) Add a one-click Dock repair entry point for local builds and document full-trust usage
- [`532453f`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/532453fe86d7a622a296913ca95f8d89d989ccdc) Move detailed Graphite documentation into reference guide
- [`aab4677`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/aab46778ac506bd45914618b50a73e5062d93cb9) Document Graphite Launcher v0.9.0 preview release notes
- [`64c899c`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/64c899c33f9c34df6d373b9a173cce27f57505ad) Simplify README to a quick feature and installation overview
- [`d653a87`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/d653a87b965186abf03d58b8bee77f322b03c208) Avoid repeated URI activation on solo Windows key taps
- [`4df0668`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/4df066829b23f2dd13b8a6e96bd6babffc1d3622) Document solo Windows key activation and URI cooldown
- [`9a9ca5f`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/9a9ca5f64c39e45bf664ad5b226cbe3590a8aaad) Improve dock responsiveness and refresh-aware flyout motion
- [`cc15913`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/cc15913fca42e9d740dd1a537f83feb9e7f27dac) Add desktop widgets and running windows, refine tray controls, startup, themes and battery estimates
- [`184b6e8`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/184b6e88fb52aa3ca77f180c620ae7f77ee4d5a2) Keep Running Applications discoverable, remove desktop widgets and default to optimized WPF software rendering
- [`249eeed`](https://github.com/Abhi0-0bA/Graphite.Launcher/commit/249eeed168557caf53ff450b8f3a5458d091dffc) Unify pinned and running applications with optional live windows, labels and Dock preview

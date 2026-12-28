# Desktop features

## Dock size

Choose **Default** or **Compact** in Command Palette’s Dock settings. Graphite follows the saved size automatically across Running Applications, Media Controls and System Band. It leaves your pins, label choices and compact battery preference in place. PowerToys controls the final button dimensions, spacing and visibility of labels.

Default uses a slim white bar for one open window and a split bar for multiple windows. Play and pause have more visual weight than the skip controls. Track titles can use 32 characters instead of 24. Batteries use centered artwork. The automatic clock pairs an icon with the time in Default and uses text alone in Compact. With host labels hidden it renders the time inside the icon.

Use **Auto**, **Default** or **Compact** beside Dock preview to compare sizes. This selector affects only the editor. Preview percentages are illustrative. If the host settings are temporarily unreadable, Graphite keeps the last recognized size and falls back to Compact on first launch.

## Dock and tray

In **General**, save **Taskbar hider** off to keep Explorer's taskbar visible across restarts. With the hider enabled, the System tray flyout's switch reveals the taskbar for five minutes. Switch it back to resume hiding early. Transfer control from a legacy helper before using this switch.

**Quit Graphite** restores the taskbar and, if Command Palette is running, opens its Dock settings and uses the Enable Dock switch through Windows UI Automation. This affects the whole Dock. PowerToys and Command Palette stay open. If the switch is unavailable, turn it off manually. Re-enable the Dock in Command Palette settings when needed. Closing the editor still sends it to the tray if **Close to System Tray** is enabled.

**Force quit all three** asks for confirmation, then targets the PowerToys runner and Command Palette in the same Windows session and exits Graphite. Elevated processes and unusual install locations can prevent termination. This action may discard unsaved changes.

## Applications

New profiles start with Browser, Terminal, an AI app, a music player and File Explorer. Graphite checks for ChatGPT or Claude, then Spotify, Apple Music or Windows media players. Missing AI or music apps leave an editable shortcut. Existing profiles can use **General → Band defaults** to reset each band separately before saving.

The **System Band** starts with System tray, Wi-Fi, Bluetooth, Battery, Clock and Notification center. Device batteries remain available as an extra control.

**Running Applications** combines saved shortcuts and open apps. Existing Main Applications shortcuts become pins in their saved order. In Command Palette, remove the old band from the layout if present and use **Edit Dock → + → Graphite Launcher: Running Applications**.

In Graphite, open **Dock → Running Applications**. Turn **Show running apps** off for pins only or on to append open apps. **Show labels** controls the whole band. The preview follows window events. Save to apply your settings. The live band updates automatically.

Click a pin to launch or focus it. Right-click an open app to pin, unpin or close its selected window. Unpinning keeps an open app visible until it closes when tracking is enabled. Multiple windows with the same identity share one slot.

Graphite first matches an existing window by executable or app identity. For tray-only apps it tries an exact live tray match when that integration is active, then relies on the app's own activation behavior. Windows foreground restrictions and apps that accept multiple instances can affect the result.

## Appearance and power

**Themes → Custom** accepts a six-digit hex color. Bright colors are darkened so text remains readable. Copy the preview color and paste it into Command Palette's custom Dock color to match the two. The host owns the Dock theme.

Graphite uses WPF software rendering. Choose **Coloured** under **Surface color** and save for native app artwork, Windows-style blue controls and neutral dark menus. A small white bar under each icon marks open apps in either mode. Right-click a shortcut for window controls, app shortcuts, pinning and close actions. Windows of the same app share a single icon across processes. Click the icon to focus the topmost matching window, or choose a numbered title in the menu. Window 1 is the primary window at the time the menu was built. To close a different window individually, focus it first and reopen the menu. Minimize all acts on the group. Close all asks for confirmation and requests normal window closure. These are Graphite actions, not a copy of Windows recent documents.

Battery time uses Windows' estimate first, then measured discharge power, then observed capacity or percentage changes. An approximate runtime is marked ≈. Without usable data the menu reports that no rate is available. The Energy saver switch uses Windows Quick Settings. If no matching English toggle is exposed or Windows doesn't confirm the change, Graphite opens battery settings.

## Validation

Run the smoke project and the Debug build with `--check-features` and `--check-desktop`. Verify pinning in the PowerToys host after deployment. Test minimized windows, tray activation, quit behavior and battery discharge separately on Windows.


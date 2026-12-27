# Desktop features

## Dock and tray

In **General**, save **Taskbar hider** off to keep Explorer's taskbar visible across restarts. With the hider enabled, the System tray flyout's switch reveals the taskbar for five minutes. Switch it back to resume hiding early. Transfer control from a legacy helper before using this switch.

**Quit Graphite** restores the taskbar and, if Command Palette is running, opens its Dock settings and uses the Enable Dock switch through Windows UI Automation. This affects the whole Dock. PowerToys and Command Palette stay open. If the switch is unavailable, turn it off manually. Re-enable the Dock in Command Palette settings when needed. Closing the editor still sends it to the tray if **Close to System Tray** is enabled.

**Force quit all three** asks for confirmation, then targets the PowerToys runner and Command Palette in the same Windows session and exits Graphite. Elevated processes and unusual install locations can prevent termination. This action may discard unsaved changes.

## Applications

New profiles start with Browser, Terminal, an AI app, a music player and File Explorer. Graphite checks for ChatGPT or Claude, then Spotify, Apple Music or Windows media players. Missing AI or music apps leave an editable shortcut. Existing profiles can use **General → Band defaults** to reset each band separately before saving.

The **System Band** starts with System tray, Wi-Fi, Bluetooth, Battery, Clock and Notification center. Device batteries remain available as an extra control.

Enable **General → Running Applications**, save, then add the band in Command Palette's **Edit Dock**. Reload Command Palette if it cached the previous list. Click a window to focus it. Its actions can bring it forward, pin a shortcut to Main Applications, or request a normal close. The window decides whether to prompt, exit or minimize to the tray. Unpin by removing the shortcut from Main Applications.

Graphite first matches an existing window by executable or app identity. For tray-only apps it tries an exact live tray match when that integration is active, then relies on the app's own activation behavior. Windows foreground restrictions and apps that accept multiple instances can affect the result.

## Desktop widgets

Open **Widgets** and enable Now playing, Find the pairs, or Applications. Select a size or adjust the scale from 75% to 150%. The app cluster uses selected Main Applications shortcuts. Save, then drag each tile by its heading. Positions stay local. The optional output meter reads the default playback endpoint, including audio from other apps. It does not record sound.

Widgets are child windows of Explorer's desktop view. They depend on the shell exposing that view. Graphite retries after Explorer restarts and never substitutes an always-on-top overlay. Turning widgets off stops their timers.

## Appearance and power

**Themes → Custom** accepts a six-digit hex color. Bright colors are darkened so text remains readable. Copy the preview color and paste it into Command Palette's custom Dock color to match the two. The host owns the Dock theme.

**Experimental Features → Hardware acceleration** allows WPF to use hardware where available. Turning it off forces software rendering for Graphite. It does not change the renderer in PowerToys.

Battery time uses Windows' estimate first, then measured discharge power, then observed capacity or percentage changes. An approximate runtime is marked ≈. Without usable data the menu reports that no rate is available. The Energy saver switch uses Windows Quick Settings. If no matching English toggle is exposed or Windows doesn't confirm the change, Graphite opens battery settings.

## Validation

Run the smoke project and the Debug build with `--check-features` for isolated configuration, panel and child-window tests. Test desktop stacking, Show Desktop, multi-monitor DPI, Explorer restart, real tray activation, host menus, quit behavior and battery discharge separately on Windows. Measure startup and idle performance with the optional features both on and off.

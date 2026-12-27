# Desktop features

## Dock and tray

In **General**, save **Taskbar hider** off to keep Explorer's taskbar visible across restarts. With the hider enabled, the System tray flyout's switch reveals the taskbar for five minutes. Switch it back to resume hiding early. Transfer control from a legacy helper before using this switch.

**Quit Graphite** restores the taskbar and, if Command Palette is running, opens its Dock settings and uses the Enable Dock switch through Windows UI Automation. This affects the whole Dock. PowerToys and Command Palette stay open. If the switch is unavailable, turn it off manually. Re-enable the Dock in Command Palette settings when needed. Closing the editor still sends it to the tray if **Close to System Tray** is enabled.

**Force quit all three** asks for confirmation, then targets the PowerToys runner and Command Palette in the same Windows session and exits Graphite. Elevated processes and unusual install locations can prevent termination. This action may discard unsaved changes.

## Applications

New profiles start with Browser, Terminal, an AI app, a music player and File Explorer. Graphite checks for ChatGPT or Claude, then Spotify, Apple Music or Windows media players. Missing AI or music apps leave an editable shortcut. Existing profiles can use **General → Band defaults** to reset each band separately before saving.

The **System Band** starts with System tray, Wi-Fi, Bluetooth, Battery, Clock and Notification center. Device batteries remain available as an extra control.

Graphite always lists **Running Applications** in the Dock catalog. In Graphite, open **Dock → Running Applications**, turn on **Track open windows** and save. The page shows a snapshot of eligible windows. Choose **Refresh** for an updated list.

In Command Palette, right-click the Dock background, select **Edit Dock**, click **+** and add **Graphite Launcher: Running Applications**. Save the layout. Reload extensions once after upgrading if the old catalog is still visible. Click a window to focus it. Right-click to bring it forward, pin it to Main Applications or request a normal close. Remove pins from Main Applications. Turning off tracking clears the band and stops enumeration without removing it from the catalog.

Graphite first matches an existing window by executable or app identity. For tray-only apps it tries an exact live tray match when that integration is active, then relies on the app's own activation behavior. Windows foreground restrictions and apps that accept multiple instances can affect the result.

## Appearance and power

**Themes → Custom** accepts a six-digit hex color. Bright colors are darkened so text remains readable. Copy the preview color and paste it into Command Palette's custom Dock color to match the two. The host owns the Dock theme.

Graphite starts with WPF software rendering. Older profiles also start in software mode because the old version saved hardware acceleration as enabled by default. Turn on **Experimental Features → Hardware acceleration** and save to let WPF use hardware when available. The setting affects only Graphite.

Battery time uses Windows' estimate first, then measured discharge power, then observed capacity or percentage changes. An approximate runtime is marked ≈. Without usable data the menu reports that no rate is available. The Energy saver switch uses Windows Quick Settings. If no matching English toggle is exposed or Windows doesn't confirm the change, Graphite opens battery settings.

## Validation

Run the smoke project and the Debug build with `--check-features` and `--check-desktop`. Verify pinning in the PowerToys host after deployment. Test minimized windows, tray activation, quit behavior and battery discharge separately on Windows.


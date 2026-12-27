# Graphite Launcher v0.9.0 — Preview

A more complete, customizable Windows 11 dock experience built on the PowerToys Command Palette.

## What's new

- Redesigned settings editor with live dock preview, personalization and saved profiles.
- Customizable application, media and system bands with monochrome icons.
- Improved now-playing detection, media app activation and volume controls.
- Dedicated Wi-Fi, Bluetooth, audio mixer, battery, notification and world-clock panels.
- Notification banners with per-app rules, Do Not Disturb, selectable messages and improved emoji artwork.
- Single-instance behavior, system tray controls, duplicate-pin repair and optional taskbar hiding.
- Managed AutoHotkey shortcuts, focus timer and scratchpad.

## Installation

Requires Windows 11 and PowerToys with the Command Palette Dock enabled.

Download the x64 or ARM64 MSIX and `GraphiteLauncher.cer`. Verify the downloads, then import the public certificate into **Local Computer → Trusted People** before installing the MSIX. Reload Command Palette and add the Graphite bands through **Edit Dock**.

## Preview notes

- Both architecture packages are self-signed; the certificate is not publicly trusted.
- Installation and hardware testing are still pending; ARM64 compatibility is not fully verified.
- Live tray integration is experimental. Some actions depend on Windows permissions and device support.

Report issues at https://github.com/Abhi0-0bA/Graphite.Launcher/issues.

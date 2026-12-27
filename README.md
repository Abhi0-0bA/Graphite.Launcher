# Graphite Launcher

A native, customizable monochrome dock extension for Microsoft PowerToys Command Palette on Windows 11.

**[Download the latest release](https://github.com/Abhi0-0bA/Graphite.Launcher/releases)** · [Full documentation](docs/guide.md)

## Features

- **App launcher:** customizable shortcuts and icons, with existing-window activation.
- **Media controls:** playback, volume, now playing and media app activation.
- **System controls:** Wi-Fi, Bluetooth, audio, battery, notifications, tray and world clocks.
- **Personalization:** configurable dock bands, appearance, saved profiles and notification banners.
- **Productivity:** focus timer, scratchpad, optional taskbar hiding and AutoHotkey shortcuts.

## Install

1. Install [Microsoft PowerToys](https://github.com/microsoft/PowerToys/releases) and enable Command Palette and its Dock.
2. Download the MSIX for your device (x64 or ARM64) and the public `GraphiteLauncher.cer` certificate from the release page.
3. For this self-signed preview, verify the downloads and trust the certificate in **Local Computer → Trusted People**, then open the MSIX.
4. In Command Palette, reload extensions, open **Edit Dock** and add the Graphite bands.

Open Graphite Launcher from Start to customize your dock.

> v0.9.0 is a testing preview. ARM64 hardware testing is pending; some Windows integrations are experimental or require permissions.

## Development & credits

Built with C# and .NET 10. See the [reference guide](docs/guide.md) for building, configuration, troubleshooting and testing.

Developed by **Abhiraj Singh**. Based on Microsoft's PowerToys template ([MIT license](LICENSE-MICROSOFT.txt)), with [Lucide icons](GraphiteLauncher/Assets/Graphite/LICENSE-LUCIDE.txt). See [third-party notices](NOTICE.md). Independent project, not affiliated with Microsoft.

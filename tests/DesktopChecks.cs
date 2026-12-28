// Publisher: Abhiraj Singh
using System;
using System.IO;
using System.Linq;
using GraphiteLauncher.Editor;
using GraphiteLauncher.Models;
using System.Windows;
using System.Windows.Controls;
using Status = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GraphiteLauncher.Artwork;
using GraphiteLauncher.Bands;
using GraphiteLauncher.Services;

namespace GraphiteLauncher;

// Non-interactive checks. No media keys, app launches, volume changes or live profile writes.
internal static class DesktopChecks
{
    private static readonly string[] NetworkGlyphs = ["wifi", "wifi-off", "ethernet", "vpn"];
    private static void CheckColouredArtwork()
    {
        var prior = FlyoutAppearance.Current;
        try
        {
            FlyoutAppearance.Apply(new(Surface: "Coloured"));
            static int[] Opaque(string glyph)
            {
                var pixels = new int[96 * 96];
                GraphiteIcons.Image(glyph).CopyPixels(pixels, 384, 0);
                return pixels.Where(p => (uint)p >> 24 == 255).Distinct().ToArray();
            }
            foreach (var name in new[] { "tray", "bell", "battery", "battery-25", "charging-90" })
            {
                var tones = Opaque(name);
                // The charging bolt has a dark contrast outline and antialiased edges.
                if (!tones.Contains(-1) || tones.Any(p => (p & 255) != ((p >> 8) & 255) || (p & 255) != ((p >> 16) & 255)))
                    throw new InvalidDataException("Expected white " + name);
            }
            if (Opaque("play").Length < 8 || Opaque("spotify") is not [unchecked((int)0xff1ed760)] ||
                FlyoutAppearance.Background(FlyoutAppearance.Current) is not LinearGradientBrush)
                throw new InvalidDataException("Expected blue gradient and green Spotify mark");
            var player = new RunningWindow(1, 1, "Artist - Track", @"C:\Music\Spotify.exe", "");
            if (!MediaApp.SpotifyMatches(player, "Track", "Artist") ||
                MediaApp.SpotifyMatches(player, "Other", "Artist") ||
                MediaApp.SpotifyMatches(player with { Path = "Other.exe" }, "Track", "Artist"))
                throw new InvalidDataException("Incorrect media ownership fallback");
            Console.WriteLine("PASS: White system icons, gradient transport, Spotify mark and player match.");
        }
        finally { FlyoutAppearance.Apply(prior); }
    }

    internal static void CheckFeatures()
    {
        var folder = Directory.CreateTempSubdirectory("GraphiteFeatures");
        var path = Path.Combine(folder.FullName, "launchers.json");
        try
        {
            var store = new ConfigurationStore(path);
            var entries = store.Load(deferDiscovery: true);
            if (entries.Count != 5 || store.RunningApps || !Rendering.Software)
                throw new InvalidDataException("Software-first defaults");
            var editor = new LauncherWindow(store);
            if (DesktopMigration.IsOriginalScript("Other.ahk - AutoHotkey v2") ||
                DesktopMigration.IsOriginalScript(HotkeyService.Template + " - AutoHotkey v2"))
                throw new InvalidDataException("Unexpected legacy script match");
            editor.HotkeySwitch.IsChecked = true;
            editor.HotkeySwitch.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (editor.WinEPicker.SelectedValue as string != "Explorer")
                throw new InvalidDataException("Win+E should default to Explorer");
            if (!editor.WinEPicker.IsEnabled) throw new InvalidDataException("Shortcut picker disabled");
            editor.HotkeySwitch.IsChecked = false;
            editor.HotkeySwitch.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (editor.WinEPicker.IsEnabled || editor.WinKeyPicker.IsEnabled)
                throw new InvalidDataException("Shortcut picker still enabled");
            Console.WriteLine("PASS: Shortcut switch and unrelated script exclusion.");
            var saved = File.ReadAllText(path);
            var host = Path.Combine(folder.FullName, "dock-size.json");
            File.WriteAllText(host, """{"DockSettings":{"DockSize":"Default","ShowLabels":true}}""");
            var large = DockPresentation.Read(host, DockPresentation.Compact);
            if (!large.DefaultSize || !large.Labels) throw new InvalidDataException("Default Dock detection");
            File.WriteAllText(host, "{");
            if (DockPresentation.Read(host, large) != large) throw new InvalidDataException("Transient write reset size");
            File.WriteAllText(host, """{"DockSettings":{"DockSize":"Compact","ShowLabels":true}}""");
            if (DockPresentation.Read(host, large) != DockPresentation.Compact) throw new InvalidDataException("Compact detection");
            File.Delete(host);
            editor.MediaTab.IsChecked = true;
            var compactArt = ((Image)editor.PreviewStrip.Children[0]).Source;
            editor.PreviewSize.SelectedIndex = 1;
            if (((Image)editor.PreviewStrip.Children[0]).Width != 28 ||
                ReferenceEquals(compactArt, ((Image)editor.PreviewStrip.Children[0]).Source))
                throw new InvalidDataException("Default media preview");
            editor.PreviewSize.SelectedIndex = 2;
            if (!ReferenceEquals(compactArt, ((Image)editor.PreviewStrip.Children[0]).Source) ||
                File.ReadAllText(path) != saved || DockPresentation.Current.DefaultSize)
                throw new InvalidDataException("Compact preview restoration");
            editor.PreviewSize.SelectedIndex = 0;
            editor.RunningTab.IsChecked = true;
            Console.WriteLine("PASS: Default and Compact preview round-trip with unchanged saved profile.");
            var first = editor.PreviewStrip.Children[0];
            editor.Label.Text = "Browser shortcut";
            if (!ReferenceEquals(first, editor.PreviewStrip.Children[0]))
                throw new InvalidDataException("Label edit rebuilt the preview");
            editor.RunningTab.IsChecked = true;
            if (editor.RunningPage.Visibility != Visibility.Visible || editor.GeneralPage.Visibility == Visibility.Visible ||
                editor.RunningSwitch.IsChecked != false || editor.LauncherPanel.Visibility != Visibility.Visible)
                throw new InvalidDataException("Running Applications navigation");
            editor.RunningSwitch.IsChecked = true;
            editor.RunningLabels.IsChecked = true;
            editor.ExperimentalTab.IsChecked = true;
            if (editor.RunningPage.Visibility == Visibility.Visible)
                throw new InvalidDataException("Experimental preferences");
            editor.AppearanceTone.SelectedValue = "Custom";
            editor.CustomColor.Text = "#123456";
            editor.SaveButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            store.Load(deferDiscovery: true);
            if (!store.RunningApps || !store.RunningLabels || store.Appearance.CustomColor != "#123456")
                throw new InvalidDataException(editor.Status.Text);
            editor.ShowActivated = false;
            editor.Opacity = 0;
            editor.Show();
            var own = WindowFocus.Windows().Single(w => w.IsEditor);
            var self = own.Shortcut;
            if (self.Kind != "editor" || RunningBand.Merge([self], [own], false).Single().Window != own ||
                RunningBand.Merge([], [own]).Single().Name != "Graphite Launcher")
                throw new InvalidDataException("Graphite editor identity");
            editor.Hide();
            if (WindowFocus.Windows().Any(w => w.IsEditor)) throw new InvalidDataException("Hidden editor counted");
            var logo = RunningBand.ArtworkFor(new(self, null));
            if (ReferenceEquals(logo, GraphiteIcons.Image("app"))) throw new InvalidDataException("Graphite logo missing");
            CheckFile(DockIconFile.Create(logo));
            CheckFile(DockIconFile.Create(RunningBand.ArtworkFor(new(self, own))));
            var tasks = new System.Collections.Generic.List<string>();
            AppTasks.Append(new("edge", "Edge", "path", @"C:\Apps\msedge.exe", "graphite:app"), null,
                (id, _, _) => tasks.Add(id));
            if (tasks is not ["new", "private", "location"])
                throw new InvalidDataException("Missing Edge tasks");
            Console.WriteLine($"PASS: Graphite editor visible, hidden and pinned with {logo.PixelWidth}px logo.");
            editor.Close();
            CheckColouredArtwork();
            var spotify = MediaApp.IconAsync(new("SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify", ""), "").GetAwaiter().GetResult();
            if (CheckFile(spotify) != CheckFile(GraphiteIcons.For("graphite:spotify")))
                throw new InvalidDataException("Expected transparent Spotify artwork");
            var testPin = new LauncherEntry("test", "Test", "path", Environment.ProcessPath!, "graphite:app");
            var testStore = new ConfigurationStore(Path.Combine(folder.FullName, "icons.json"));
            testStore.Save(new LauncherConfiguration(3, [testPin], EditorShortcutConfigured: true));
            var testEditor = new LauncherWindow(testStore);
            var row = (DockPanel)((ListBoxItem)testEditor.Rows.Items[0]).Content;
            var expected = RunningBand.ArtworkFor(new(testPin, null));
            if (ReferenceEquals(expected, GraphiteIcons.Image("app")) ||
                !ReferenceEquals(((Image)row.Children[0]).Source, expected) || !ReferenceEquals(testEditor.Preview.Source, expected))
                throw new InvalidDataException("Pinned icon mismatch in editor");
            testEditor.Close();
            File.Delete(testStore.FilePath);
            Console.WriteLine("PASS: Pinned list, details, Edge tasks and Spotify artwork.");
            using (var running = new RunningBand(store))
            {
                var sample = new RunningWindow(11, 123, "Example", @"C:\GraphiteTest\Example.exe", "");
                var pin = sample.Shortcut;
                var merged = RunningBand.Merge([pin], [sample, sample with { Handle = 12 }]);
                if (merged.Length != 1 || merged[0].Window == null || merged[0].Pin == null ||
                    merged[0].Others.Length != 1 ||
                    running.Create(merged[0], false).Title.Length != 0)
                    throw new InvalidDataException("Duplicate app or menu command");
                var second = sample with { Handle = 12, Pid = 321 };
                var group = RunningBand.Merge([pin], [sample, second, sample], false).Single();
                var liveItem = running.Create(group, true);
                var commands = liveItem.MoreCommands.OfType<Microsoft.CommandPalette.Extensions.Toolkit.CommandContextItem>()
                    .Select(c => c.Command!.Name).ToArray();
                if (liveItem.Command!.Name != "1 · Example" || group.Others.Single() != second ||
                    commands is not ["2 · Example", "Minimize window 1", "Minimize all windows", "Launch again",
                        "Open file location", "Unpin from Dock", "Close window 1", "Close all 2 windows"])
                    throw new InvalidDataException("Grouped actions: " + string.Join(", ", commands));
                var swapped = RunningBand.Merge([pin], [second, sample]).Single();
                if (swapped.Window != second || group.Matches(swapped) ||
                    !group.Matches(RunningBand.Merge([pin], [sample, second]).Single()) ||
                    group.Matches(RunningBand.Merge([pin], [sample, second with { Caption = "Changed" }]).Single()))
                    throw new InvalidDataException("Window switching or refresh mismatch");
                var idleItem = running.Create(new(pin, null), false);
                if (idleItem.MoreCommands.OfType<Microsoft.CommandPalette.Extensions.Toolkit.CommandContextItem>()
                    .Select(c => c.Command!.Name).ToArray() is not ["Open file location", "Unpin from Dock"])
                    throw new InvalidDataException("Unexpected closed app actions");
                Console.WriteLine("PASS: Multiple processes, equal titles, focus order and pinned menus.");
                var filtered = RunningBand.Merge([pin], [sample, sample with { Path = "Other.exe" }], false);
                if (filtered.Length != 1 || filtered[0].Window == null)
                    throw new InvalidDataException("Pinned-only running state");
                var blank = BitmapSource.Create(96, 96, 96, 96, PixelFormats.Pbgra32, null, new byte[36864], 384);
                var pixels = new byte[36864];
                RunningBand.Highlight(blank).CopyPixels(pixels, 384, 0);
                if (pixels.Take(88 * 384).Any(x => x != 0) ||
                    !pixels.Skip(92 * 384 + 48 * 4).Take(4).All(x => x == 255))
                    throw new InvalidDataException("Expected only a white bar below the icon");
                var terminal = sample with { AppId = "Microsoft.WindowsTerminal_8wekyb3d8bbwe!App" };
                if (ShellAppIdentity.IsRegistered(terminal.AppId))
                {
                    var idle = RunningBand.ArtworkFor(new(terminal.Shortcut, null));
                    if (ReferenceEquals(idle, GraphiteIcons.Image("app")))
                        throw new InvalidDataException("Terminal fell back to placeholder");
                    Console.WriteLine("PASS: Terminal artwork resolved without a live window.");
                }
                else Console.WriteLine("SKIP: Terminal not registered.");
                running.SetPinned(pin, true);
                if (!store.Load(deferDiscovery: true).Contains(pin)) throw new InvalidDataException("Pin failed");
                running.SetPinned(pin, false);
                if (store.Load(deferDiscovery: true).Contains(pin)) throw new InvalidDataException("Unpin failed");
            }
            Console.WriteLine("PASS: Software default, preview reuse and Running Applications navigation.");
            foreach (var tracking in new[] { false, true })
            {
                store.Save(new LauncherConfiguration(3, [], RunningApps: tracking, EditorShortcutConfigured: true), File.ReadAllText(path));
                using var provider = new GraphiteLauncherCommandsProvider(path);
                var catalog = provider.GetDockBands();
                var band = catalog.Single(x => x.Command?.Id == "org.graphite.launcher.running");
                if (catalog.Length != 3 || !ReferenceEquals(band, provider.GetCommandItem("org.graphite.launcher.running")))
                    throw new InvalidDataException("Running band missing from the Dock catalog");
            }
            Console.WriteLine("PASS: All three bands resolve by ID with tracking off and on.");
            foreach (PanelKind kind in Enum.GetValues<PanelKind>())
            {
                var panel = new QuickPanelWindow(kind);
                if (!Equals(panel.SettingsAction.Content, new QuickPanelData(kind).SettingsLabel))
                    throw new InvalidDataException("Missing settings label");
                panel.Close();
            }
            CheckTray();
            // Drain pending WPF layout before the background dispatcher exits with the test process.
            Desktop.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            Console.WriteLine("PASS: Panel settings and tray layout.");
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
            if (!folder.EnumerateFileSystemInfos().Any()) folder.Delete();
        }
    }

    internal static void Run()
    {
        CheckStartup();
        string[] glyphs = ["command", "openai", "spotify", "claude", "youtube", "googlechrome", "firefox",
            "previous", "play", "pause", "next", "volume", "quiet", "muted", "music", "wifi", "tray", "bluetooth",
            "phone", "mouse", "keyboard", "headphones", "clock", "bell", "battery", "browser", "app"];
        foreach (var glyph in glyphs)
        {
            var icon = GraphiteIcons.Image(glyph);
            var pixels = new byte[96 * 96 * 4];
            icon.CopyPixels(pixels, 96 * 4, 0);
            if (pixels.All(v => v == 0)) throw new InvalidDataException("Empty " + glyph);
            var path = CheckFile(GraphiteIcons.For("graphite:" + glyph));
            if (path != CheckFile(GraphiteIcons.For("graphite:" + glyph)))
                throw new InvalidDataException("Unstable icon path");
        }
        var now = new DateTime(2026, 12, 25, 8, 40, 0, DateTimeKind.Local);
        var face = Desktop.Dispatcher.Invoke(() => GraphiteIcons.Render("digital-clock", now));
        var facePixels = new byte[96 * 96 * 4];
        face.CopyPixels(facePixels, 96 * 4, 0);
        var inkPoints = Enumerable.Range(0, 96 * 96).Where(i => facePixels[i * 4 + 3] > 32).ToArray();
        if (inkPoints.Length == 0 || inkPoints.Max(i => i % 96) - inkPoints.Min(i => i % 96) < 80 ||
            inkPoints.Max(i => i / 96) - inkPoints.Min(i => i / 96) > 58)
            throw new InvalidDataException("Clock must be a wide, single-line digital face");
        if (CheckFile(GraphiteIcons.Clock(now)) == CheckFile(GraphiteIcons.Clock(now.AddMinutes(1))) ||
            CheckFile(GraphiteIcons.For("graphite:muted")) == CheckFile(GraphiteIcons.For("graphite:volume")))
            throw new InvalidDataException("Stale clock or volume icon");
        Console.WriteLine($"PASS: {glyphs.Length} icons reopen from SDK paths. Clock and mute paths change with state.");
        var executableIcon = Desktop.Dispatcher.Invoke(() => ShellAppIdentity.ExecutableIcon(Environment.ProcessPath!));
        if (executableIcon is null) throw new InvalidDataException("Shell executable icon unavailable");
        _ = CheckFile(DockIconFile.Create(executableIcon));
        if (ShellAppIdentity.IsSafeId(@"C:\player.exe") || ShellAppIdentity.IsSafeId("shell:AppsFolder") ||
            !ShellAppIdentity.IsSafeId("SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify"))
            throw new InvalidDataException("Source identity validation");
        try { MediaApp.Open(null); throw new InvalidDataException("Missing source accepted"); }
        catch (InvalidOperationException ex) when (ex.Message == "No active media source.") { }
        var edgeIcon = MediaApp.IconAsync(new MediaSource("MSEdge", "Test"), "").GetAwaiter().GetResult();
        if (edgeIcon.Dark.Icon == GraphiteIcons.For("graphite:music").Dark.Icon)
            throw new InvalidDataException("Edge fell back to the music note");
        Console.WriteLine("PASS: Shell executable artwork, Edge source icon or browser fallback, and no-source click guard.");
        var snapshot = TrayCatalog.Read();
        Console.WriteLine($"Tray catalog: {snapshot.Entries.Length} entries, source = {snapshot.Origin}, images = {snapshot.Entries.Count(x => x.Icon != null)}.");
        Desktop.Dispatcher.Invoke(CheckTray);
        Desktop.Dispatcher.Invoke(CheckQuickPanels);
        Desktop.Dispatcher.Invoke(CheckNotificationCards);
        if (!MediaBand.IsPlaying(Status.Playing, false) || MediaBand.IsPlaying(Status.Paused, true) ||
            !MediaBand.IsPlaying(Status.Changing, true) || MediaBand.IsPlaying(Status.Opened, false) ||
            MediaBand.IsPlaying(null, true) || MediaBand.IsPlaying(Status.Stopped, true))
            throw new InvalidDataException("Playback transitions");
        Console.WriteLine("PASS: Stable transport state during session changes.");
        Desktop.Dispatcher.Invoke(() =>
        {
            if (BatterySnapshot.HealthPercent(61700, 83000) != 74 || BatterySnapshot.HealthPercent(100, 0) is not null)
                throw new InvalidDataException("Battery health calculation");
            var settings = new AppearanceSettings(80, 70);
            if (FlyoutAppearance.SurfaceColor(settings, false).A != 204 || FlyoutAppearance.SurfaceColor(settings, true).A != 178)
                throw new InvalidDataException("Surface opacity");
            var view = new BatterySummaryView(new(100, "Plugged in", "Not discharging", 74, 61700, 83000, 61700));
            view.Measure(new Size(428, 300));
            if (view.DesiredSize.Height > 300) throw new InvalidDataException("Battery summary exceeds available space");
            _ = CheckFile(GraphiteIcons.CompactBattery("phone"));
            var batteryPanel = new QuickPanelWindow(PanelKind.Battery);
            batteryPanel.Display([new("Battery", "Battery charge and health", "", "battery", Battery: new(100, "Plugged in", "Not discharging", 74, 61700, 83000, 61700))]);
            var batteryContent = (FrameworkElement)batteryPanel.Content;
            batteryContent.Measure(new Size(batteryPanel.Width, batteryPanel.Height));
            batteryContent.Arrange(new Rect(0, 0, batteryPanel.Width, batteryPanel.Height));
            batteryContent.UpdateLayout();
            if (batteryPanel.Scroller.ComputedVerticalScrollBarVisibility == Visibility.Visible) throw new InvalidDataException("Battery panel requires scrolling");
            Preview(batteryPanel, "battery");
            batteryPanel.Close();
            Console.WriteLine("PASS: Battery summary, compact artwork and translucent appearance.");
        });
        Desktop.Dispatcher.Invoke(CheckEditor);
        using var media = new MediaBand();
        using var system = new SystemBand();
        if (media.Band.Items.Length != 5 || system.Band.Items.Length < 5) throw new InvalidDataException("Dock items");
        CheckDockLabels(media, system);
        Console.WriteLine("PASS: Five media items and system band created.");
        if (new AudioEndpoint(true, 80).Glyph != "muted" || new AudioEndpoint(false, 80).Glyph != "volume")
            throw new InvalidDataException("Mute state");
        try { _ = AudioEndpoint.Read(); Console.WriteLine("PASS: Read system audio endpoint."); }
        catch (Exception ex) { Console.WriteLine($"Audio endpoint unavailable: {ex.Message}"); }
        try { Console.WriteLine($"Default browser resolved: {File.Exists(LauncherPresets.BrowserPath())}"); }
        catch (Exception ex) { Console.WriteLine($"Browser unavailable: {ex.Message}"); }
    }
    private static void CheckDockLabels(MediaBand media, SystemBand system)
    {
        var store = new ConfigurationStore("unused.json");
        media.Configure(store);
        system.Configure(store);
        if (media.Band.Items.Take(4).Any(x => x.Title != string.Empty) ||
            string.IsNullOrWhiteSpace(media.Band.Items[4].Title) ||
            system.Band.Items[0].Title != string.Empty || system.Band.Items[1].Title != string.Empty)
            throw new InvalidDataException("Unlabelled buttons must not reserve title space");

        var app = LauncherPresets.Create("Windows Terminal", []);
        var hidden = BandLayout.App(app with { ShowLabel = false }, store, "app");
        var palette = BandLayout.App(LauncherPresets.Create("Command Palette", []), store, "app");
        var commandBrowser = BandLayout.App(LauncherPresets.Create("Command browser", []), store, "app");
        if (commandBrowser.Title != "" || commandBrowser.Subtitle != "Browser" ||
            DockInteraction.Gesture(commandBrowser.Subtitle) == DockInteraction.PaletteHint)
            throw new InvalidDataException("Command browser must stay icon-only and not trigger palette hover");
        if (hidden.Title != "" || hidden.Command?.Name != app.Name || palette.Title != "" ||
            BandLayout.App(app, store, "app").Title != app.Name ||
            DockInteraction.Gesture(palette.Subtitle) != DockInteraction.PaletteHint ||
            DockInteraction.Gesture(media.Band.Items[3].Subtitle) != DockInteraction.VolumeHint)
            throw new InvalidDataException("Dock app titles or gesture hints");

        store.Media[1] = store.Media[1] with { ShowLabel = true, Name = "Playback" };
        media.Configure(store);
        if (media.Band.Items[1].Title != "Playback") throw new InvalidDataException("Missing explicit label");
        store.Media[1] = store.Media[1] with { ShowLabel = false };
        media.Configure(store);
        if (media.Band.Items[1].Title != "") throw new InvalidDataException("Label not cleared");

        var battery = BandCommand.Button("system.battery", "Charge", "battery", () => { });
        var devices = BandCommand.Button("system.devices", "Devices", "bluetooth", () => { });
        var device = BandCommand.Button("system.device.test", "Mouse", "mouse", () => { }, "35%");
        var clock = BandCommand.Button("system.clock", "Time", "clock", () => { }, "14:16");
        var band = new Microsoft.CommandPalette.Extensions.Toolkit.WrappedDockItem([], "test", "Test");
        var layout = new BandLayout(band, "system");
        foreach (bool visible in new[] { false, true, false })
        {
            layout.Apply([ControlPresets.SystemInfo[3] with { ShowLabel = visible },
                ControlPresets.SystemOptions.Single(x => x.Target == "system.devices") with { ShowLabel = visible }], store,
                target => target == "system.devices" ? devices : battery);
            if (band.Items.Length == 1) layout.Devices([device]);
            layout.Value(battery, "81%");
            if (band.Items[0].Title != (visible ? "81%" : "") ||
                band.Items[1].Title != (visible ? "35%" : ""))
                throw new InvalidDataException("Live label refresh");
        }
        layout.Battery(battery, 12);
        string? low = battery.Icon?.Dark?.Icon;
        layout.Battery(battery, 93);
        if (low == battery.Icon?.Dark?.Icon || battery.Icon?.Dark?.Icon != battery.Command?.Icon?.Dark?.Icon)
            throw new InvalidDataException("Battery level artwork must change with charge");
        var fullIcon = battery.Icon?.Dark?.Icon;
        layout.Battery(battery, 93, true);
        if (battery.Icon?.Dark?.Icon == fullIcon) throw new InvalidDataException("Missing charging bolt");
        layout.Battery(battery, 93, false);
        if (battery.Icon?.Dark?.Icon != fullIcon) throw new InvalidDataException("Stale charging bolt");
        var tooltip = ConnectedNetwork.Tooltip([new("wifi", "Home", "", ""), new("ethernet", "LAN", "", ""), new("vpn", "Work", "", "")]);
        if (!tooltip.Contains("Wi-Fi: Home") || !tooltip.Contains("Ethernet: LAN") || !tooltip.Contains("VPN: Work") ||
            !ConnectedNetwork.Tooltip([new("ethernet", "LAN", "", "")]).Contains("Disconnected") ||
            ConnectedNetwork.Classify(System.Net.NetworkInformation.NetworkInterfaceType.Ethernet, "WireGuard") != "vpn" ||
            NetworkGlyphs.Select(g => CheckFile(GraphiteIcons.For("graphite:" + g))).Distinct().Count() != 4)
            throw new InvalidDataException("Network connection indicators");
        var active = ConnectedNetwork.Read();
        if (ConnectedNetwork.Tooltip(active).Split('\n').Length != active.Length + (active.Any(x => x.Glyph == "wifi") ? 0 : 1))
            throw new InvalidDataException("Missing adapter in network tooltip");
        Console.WriteLine($"PASS: Network tooltip and artwork, {active.Length} live connections, battery charge transitions.");
        var wifi = BandCommand.Button("system.wifi", "Wi-Fi", "wifi", () => { });
        var wifiEntry = ControlPresets.SystemInfo.Single(x => x.Target == "system.wifi");
        layout.Apply([wifiEntry], store, _ => wifi);
        layout.Wifi(wifi, false);
        try
        {
            foreach (var size in new[] { new DockPresentation(true, true), DockPresentation.Compact })
            {
                DockPresentation.Current = size;
                layout.Apply([wifiEntry], store, _ => wifi);
                if (wifi.Icon?.Dark?.Icon != GraphiteIcons.Control("wifi-off").Dark.Icon)
                    throw new InvalidDataException("Disconnected Wi-Fi lost on Dock resize");
            }
            layout.Wifi(wifi, true);
            if (wifi.Icon?.Dark?.Icon != GraphiteIcons.Control("wifi").Dark.Icon)
                throw new InvalidDataException("Wi-Fi reconnect artwork");
        }
        finally { DockPresentation.Current = DockPresentation.Compact; }
        layout.Apply([ControlPresets.SystemInfo[3] with { IconPath = "graphite:app" }], store, _ => battery);
        layout.Battery(battery, 15);
        if (battery.Icon?.Dark?.Icon != GraphiteIcons.For("graphite:app").Dark.Icon)
            throw new InvalidDataException("Custom battery icon was lost");
        layout.Apply([ControlPresets.SystemInfo[4]], store, _ => clock);
        layout.Value(clock, "15:02");
        if (clock.Title != "15:02" || !string.IsNullOrEmpty(clock.Icon?.Dark?.Icon) || !string.IsNullOrEmpty(clock.Command?.Icon?.Dark?.Icon))
            throw new InvalidDataException("Clock should use readable text and an empty SDK icon");
        layout.Apply([ControlPresets.SystemInfo[4] with { IconPath = "graphite:clock" }], store, _ => clock);
        if (string.IsNullOrEmpty(clock.Icon?.Dark?.Icon)) throw new InvalidDataException("Custom clock icon should remain available");
        layout.Apply([ControlPresets.SystemInfo[4]], store, _ => clock);
        if (!string.IsNullOrEmpty(clock.Icon?.Dark?.Icon)) throw new InvalidDataException("Automatic clock icon should clear again");
        try
        {
            DockPresentation.Current = new(true, true);
            layout.Apply([ControlPresets.SystemInfo[4]], store, _ => clock);
            if (clock.Title != "15:02" || string.IsNullOrEmpty(clock.Icon?.Dark?.Icon))
                throw new InvalidDataException("Default clock missing");
            DockPresentation.Current = new(true, false);
            layout.Apply([ControlPresets.SystemInfo[4]], store, _ => clock);
            if (string.IsNullOrEmpty(clock.Icon?.Dark?.Icon)) throw new InvalidDataException("Icon-only clock missing");
        }
        finally { DockPresentation.Current = DockPresentation.Compact; }
        layout.Apply([ControlPresets.SystemInfo[4]], store, _ => clock);
        if (!string.IsNullOrEmpty(clock.Icon?.Dark?.Icon) || clock.Title != "15:02")
            throw new InvalidDataException("Clock did not return to Compact");
        Console.WriteLine("PASS: Default, icon-only and restored Compact clock.");
        Console.WriteLine("PASS: Empty Dock titles, named apps, live media, device labels and gesture hints.");
    }

    private static string CheckFile(Microsoft.CommandPalette.Extensions.Toolkit.IconInfo icon)
    {
        var path = icon.Dark.Icon;
        if (icon.Dark.Data is not null || icon.Light.Data is not null || icon.Light.Icon != path ||
            string.IsNullOrEmpty(path) || !Path.IsPathFullyQualified(path) || !File.Exists(path))
            throw new InvalidDataException("Dock did not receive an absolute icon file path: " + path);
        using var file = File.OpenRead(path);
        var image = new IconBitmapDecoder(file, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
        if (image.PixelWidth != 96 || image.PixelHeight != 96) throw new InvalidDataException("Invalid ICO size");
        var pixels = new byte[96 * 96 * 4];
        image.CopyPixels(pixels, 96 * 4, 0);
        if (pixels.All(v => v == 0)) throw new InvalidDataException("Empty ICO file");
        return path;
    }

    private static void CheckStartup()
    {
        var prefix = @"Local\Graphite.Test." + Guid.NewGuid().ToString("N");
        using (var primary = new LauncherSession(prefix))
        {
            var otherOwner = true;
            var other = new System.Threading.Thread(() =>
            {
                using var secondary = new LauncherSession(prefix);
                otherOwner = secondary.Primary;
                secondary.Show();
            });
            other.Start();
            other.Join();
            using var wake = System.Threading.EventWaitHandle.OpenExisting(prefix + "Show");
            if (!primary.Primary || otherOwner || !wake.WaitOne(1000))
                throw new InvalidDataException("Another activation must wake the owner without starting a second instance.");
        }
        using var replacement = new LauncherSession(prefix);
        if (!replacement.Primary) throw new InvalidDataException("Lock not released");
        var layout = System.Text.Json.Nodes.JsonNode.Parse("""
            {"DockSettings":{"StartBands":[
              {"CommandId":"org.graphite.launcher.dock","ProviderId":"GraphiteLauncher_test!App!ID","ShowTitles":true},
              {"CommandId":"org.graphite.launcher.dock","ProviderId":"GraphiteLauncher_test!App!ID","ShowTitles":true},
              {"CommandId":"org.graphite.launcher.dock","ProviderId":"GraphiteLauncher_test!App!ID","ShowTitles":false},
              {"CommandId":"unrelated"},{"CommandId":"unrelated"}]}}
            """)!.AsObject();
        if (DockPinRepair.Deduplicate(layout) != 1 || DockPinRepair.Deduplicate(layout) != 0 ||
            layout["DockSettings"]!["StartBands"]!.AsArray().Count != 4)
            throw new InvalidDataException("Dock repair must preserve distinct pins");
        if (Environment.GetEnvironmentVariable("GRAPHITE_TEST_LAYOUT") is string path)
        {
            // An optional, read-only input. Exercise file replacement only on a temporary copy.
            var fixture = Directory.CreateTempSubdirectory("GraphitePins");
            try
            {
                var copy = Path.Combine(fixture.FullName, "settings.json");
                File.Copy(path, copy);
                Console.WriteLine(DockPinRepair.Repair(copy));
                if (!DockPinRepair.Repair(copy).StartsWith("No duplicate", StringComparison.Ordinal))
                    throw new InvalidDataException("Repair was not idempotent");
                foreach (var backup in fixture.GetFiles("*.bak"))
                    if (File.ReadAllText(backup.FullName) != File.ReadAllText(path)) throw new InvalidDataException("Incorrect backup");
            }
            finally { fixture.Delete(true); }
        }
        Console.WriteLine("PASS: Single-instance wake, owner release and selective Dock pin repair.");
    }

    private static void CheckLayout(LauncherWindow editor)
    {
        var panel = (FrameworkElement)editor.Content;
        panel.Measure(new Size(1000, 620));
        panel.Arrange(new Rect(0, 0, 1000, 620));
        panel.UpdateLayout();
        if (editor.Rows.ActualWidth < 110 || editor.Art.ActualWidth < 100 ||
            editor.SaveButton.ActualWidth < 80) throw new InvalidDataException("Editor layout");
        if (Environment.GetEnvironmentVariable("GRAPHITE_TEST_PREVIEW") != "1") return;
        var drawing = new DrawingVisual();
        using (var ctx = drawing.RenderOpen())
        {
            ctx.DrawRectangle(editor.Background, null, new Rect(0, 0, 1048, 660));
            ctx.DrawRectangle(new VisualBrush(panel), null, new Rect(24, 20, panel.ActualWidth, panel.ActualHeight));
        }
        var bitmap = new RenderTargetBitmap(1048, 660, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(drawing);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var output = File.Create(Path.Combine(AppContext.BaseDirectory, "layout-test.png"));
        encoder.Save(output);
    }

    private static void CheckTray()
    {
        var tray = new TrayWindow();
        TrayEntry[] items = [new("Music", "Now playing", "", GraphiteIcons.Image("music")),
            new("ChatGPT", "Assistant", "", GraphiteIcons.Image("openai"))];
        tray.Display(items);
        tray.MoveSelection(1);
        tray.MoveSelection(1);
        if (tray.Rows.SelectedIndex != 1) throw new InvalidDataException("Tray navigation");
        tray.Search.Text = " ASSISt ";
        if (!ReferenceEquals(tray.Rows.SelectedItem, items[1]) || tray.Rows.Items.Count != 1 ||
            tray.MenuAction.IsEnabled) throw new InvalidDataException("Tray matching or snapshot menu guard");
        tray.Search.Text = "missing";
        if (tray.MenuAction.IsEnabled || tray.OpenAction.IsEnabled) throw new InvalidDataException("Empty tray actions");
        tray.Search.Text = "";
        if (tray.Rows.Items.Count != 2) throw new InvalidDataException("Tray reset");
        if (!TrayCatalog.IsExplorerIcon(@"C:\Windows\explorer.exe") ||
            !TrayCatalog.IsExplorerIcon("EXPLORER.EXE") ||
            TrayCatalog.IsExplorerIcon(@"C:\Apps\Files.App.Server.exe") || TrayCatalog.IsExplorerIcon(""))
            throw new InvalidDataException("Explorer tray filter");
        var live = Enumerable.Range(0, 40).Select(i => new TrayEntry($"App {i:D2}", "Ready", "",
            GraphiteIcons.Image("app"), $"id-{i}")).ToArray();
        tray.Display(live);
        var content = (FrameworkElement)tray.Content;
        content.Measure(new Size(414, 480));
        content.Arrange(new Rect(0, 0, 414, 480));
        content.UpdateLayout();
        var viewer = tray.Viewport ?? throw new InvalidDataException("Tray scroll viewer");
        var collection = tray.Rows.ItemsSource;
        tray.Rows.SelectedIndex = 0;
        viewer.ScrollToVerticalOffset(20);
        content.UpdateLayout();
        double offset = viewer.VerticalOffset;
        if (offset <= 0) throw new InvalidDataException("Tray test must be scrolled away from the top");
        var updated = live.Select(x => x with { Tip = "Updated", Icon = GraphiteIcons.Image("music") }).ToArray();
        tray.Display(updated);
        content.UpdateLayout();
        if (!ReferenceEquals(collection, tray.Rows.ItemsSource) || viewer.VerticalOffset != offset ||
            tray.Rows.SelectedItem is not TrayEntry current || current.LiveId != live[0].LiveId ||
            current.Tip != "Updated") throw new InvalidDataException("Tray refresh must preserve viewport and selection");
        if (Environment.GetEnvironmentVariable("GRAPHITE_TEST_PREVIEW") == "1")
        {
            tray.Display([.. items, new("Spotify", "Spotify", "", GraphiteIcons.Image("spotify")),
                new("Browser", "Browser", "", GraphiteIcons.Image("browser"))]);
            var panel = (FrameworkElement)tray.Content;
            panel.Opacity = 1;
            panel.Measure(new Size(414, 480));
            panel.Arrange(new Rect(0, 0, 414, 480));
            panel.UpdateLayout();
            var bitmap = new RenderTargetBitmap(414, 480, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(panel);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var output = File.Create(Path.Combine(AppContext.BaseDirectory, "tray-preview.png"));
            encoder.Save(output);
        }
        tray.Close();
        var source = BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgra32, null, new byte[] { 12, 100, 240, 120 }, 4);
        var gray = ManagedTraySession.Grayscale(source);
        var pixel = new byte[4];
        gray.CopyPixels(pixel, 4, 0);
        if (pixel[0] != pixel[1] || pixel[1] != pixel[2] || pixel[3] != 120)
            throw new InvalidDataException("Tray monochrome conversion must preserve alpha");
        Console.WriteLine("PASS: Tray search, Explorer filter, live refresh scroll and selection, snapshot menu guard, empty state and monochrome alpha.");
    }

    private static void Preview(Window window, string name)
    {
        if (Environment.GetEnvironmentVariable("GRAPHITE_TEST_PREVIEW") != "1") return;
        var panel = (FrameworkElement)window.Content;
        panel.Opacity = 1;
        panel.Measure(new Size(window.Width, window.Height));
        panel.Arrange(new Rect(0, 0, window.Width, window.Height));
        panel.UpdateLayout();
        var bitmap = new RenderTargetBitmap((int)window.Width, (int)window.Height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(panel);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var output = File.Create(Path.Combine(AppContext.BaseDirectory, name + "-preview.png"));
        encoder.Save(output);
    }

    private static void CheckNotificationCards()
    {
        var clock = new BannerLifetime(4000);
        var point = new Point(140, 85);
        clock.Start(point, 0);
        if (clock.Expired(point, true, 3999) || !clock.Expired(point, true, 4000))
            throw new InvalidDataException("Stationary cursor must not pin a new banner");
        clock.Start(point, 0);
        if (clock.Expired(new Point(142, 87), true, 3300) || clock.Expired(new Point(142, 87), true, 14000) ||
            clock.Expired(point, false, 15000) || clock.Expired(point, false, 18999) || !clock.Expired(point, false, 19000))
            throw new InvalidDataException("Hover must pause and reset the full countdown");
        if (NotificationText.Code("Your OTP is 012345.") != "012345" ||
            NotificationText.Code("456 123 is your verification code") != "456123" ||
            NotificationText.Code("Order 874512 received.") != null ||
            NotificationText.Code("Login code at https://example.org/12345") != null ||
            NotificationText.Links("file:///temp javascript:alert(1) https://example.org/a?x=1.").Single().Text != "https://example.org/a?x=1")
            throw new InvalidDataException("Notification links or code extraction");
        var relay = new RegisteredApp("KDE Connect", "org.kde.kdeconnect");
        foreach (var app in ForwardedApps.Known)
        {
            if (ForwardedApps.Match(relay, app.Name)?.Name != app.Name || NotificationArt.Badge(app).Width <= 0)
                throw new InvalidDataException("Forwarded sender identity or artwork: " + app.Name);
        }
        Console.WriteLine($"PASS: All {ForwardedApps.Known.Length} forwarded sender names resolve to their own badge.");
        if (ForwardedApps.Match(relay, "Gmail: subject")?.Name != "Gmail" ||
            ForwardedApps.Match(relay, "com.microsoft.office.outlook")?.Icon != "microsoftoutlook" ||
            ForwardedApps.Match(relay, "WhatsApp: chat")?.Name != "WhatsApp" ||
            ForwardedApps.Match(relay, "KFC")?.Icon != "kfc" ||
            ForwardedApps.Match(relay, "Facebook Messenger")?.Icon != "messenger" ||
            ForwardedApps.Match(relay, "Other: Gmail") is not null ||
            ForwardedApps.Match(new("Mail", "mail!app"), "KFC") is not null ||
            NotificationArt.Emoji("😋") is null || NotificationArt.Emoji("👍🏽") is null ||
            NotificationArt.Emoji("👨‍👩‍👧‍👦") is null)
            throw new InvalidDataException($"Relay {ForwardedApps.Match(relay, "Gmail: subject")?.Name}, emoji {NotificationArt.Emoji("😋") is not null} {NotificationArt.Emoji("👍🏽") is not null} {NotificationArt.Emoji("👨‍👩‍👧‍👦") is not null}");
        var panel = new QuickPanelWindow(PanelKind.Notifications);
        var rows = Enumerable.Range(0, 8).Select(i => new PanelRow(i == 0 ? "Messages" : "Calendar",
            i == 0 ? "Sign in to your account" : "Upcoming meeting",
            i == 0 ? "Your verification code is 014356. Visit https://example.org/account for help." : "Design review begins in ten minutes.",
            i == 0 ? "phone" : "clock", () => throw new InvalidDataException("Opening a message must not dismiss it"),
            "test" + i, Received: DateTimeOffset.Now.AddMinutes(-i))).ToArray();
        panel.Display(rows);
        var root = (FrameworkElement)panel.Content;
        root.Measure(new Size(panel.Width, panel.Height));
        root.Arrange(new Rect(0, 0, panel.Width, panel.Height));
        root.UpdateLayout();
        if (panel.Rows.Children.Count != rows.Length || panel.Scroller.ScrollableHeight <= 0 ||
            panel.Scroller.ActualWidth - panel.Rows.ActualWidth < 10)
            throw new InvalidDataException("Cards must be flat with a separate scroll track");
        var card = (StackPanel)((Border)panel.Rows.Children[0]).Child;
        var header = (DockPanel)card.Children[0];
        if (((Button)header.Children[1]).Content is not DockPanel ||
            card.Children[1] is not Button { Content: StackPanel } message)
            throw new InvalidDataException("Separate notification header and message buttons");
        message.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        card = (StackPanel)((Border)panel.Rows.Children[0]).Child;
        var text = card.Children.OfType<RichTextBox>().Single();
        if (!text.IsReadOnly || !text.IsDocumentEnabled || !card.Children.OfType<Button>().Any(b => b.Content as string == "Copy code"))
            throw new InvalidDataException("Read-only notification text and code action");
        text.SelectAll();
        if (!text.Selection.Text.Contains("014356", StringComparison.Ordinal)) throw new InvalidDataException("Message selection");
        text.Selection.Select(text.Document.ContentStart, text.Document.ContentStart);
        Preview(panel, "notifications");
        panel.Close();
        var banner = new NotificationBannerWindow("Messages", rows[0].Title, rows[0].Detail, GraphiteIcons.Image("phone"));
        Preview(banner, "banner");
        banner.Close();
        var bluetooth = new QuickPanelWindow(PanelKind.Bluetooth);
        bluetooth.Display([new("Radio", "Turn Bluetooth off", "On", "bluetooth"),
            new("Paired devices", "MX Master 4", "Connected \u00b7 Low Energy \u00b7 40%", "mouse", Default: true),
            new("Paired devices", "Wireless headset", "Connected \u00b7 Classic \u00b7 75%", "headphones", Default: true),
            .. Enumerable.Range(1, 12).Select(i => new PanelRow("Paired devices", "Keyboard " + i, "Paired \u00b7 Low Energy", "keyboard"))]);
        Preview(bluetooth, "bluetooth");
        bluetooth.Close();
        Console.WriteLine("PASS: Active hover, countdown reset, links, code extraction, selectable cards and scroll gutter.");
    }

    private static void CheckQuickPanels()
    {
        foreach (PanelKind kind in Enum.GetValues<PanelKind>())
        {
            var panel = new QuickPanelWindow(kind);
            panel.Display([new("Group", "Sample device", "Connected", "bluetooth"),
                new("Group", "Example item", "Ready", "bell")]);
            var content = (FrameworkElement)panel.Content;
            content.Measure(new Size(470, 520));
            content.Arrange(new Rect(0, 0, 470, 520));
            content.UpdateLayout();
            if (panel.Rows.Children.Count != 3) throw new InvalidDataException("Quick panel grouped rows");
            panel.Search.Text = "example";
            if (panel.Rows.Children.Count != 2) throw new InvalidDataException("Quick panel filtering");
            if (kind == PanelKind.Notifications)
            {
                panel.Display([new("Example app", "Example notification", "", "bell",
                    () => throw new InvalidDataException("Unexpected notification dismissal"), "test-id")]);
                if (panel.ClearAll.Visibility != Visibility.Visible) throw new InvalidDataException("Clear all notification action missing");
                panel.Display([new("Notifications", "No notifications", "", "bell")]);
                if (panel.ClearAll.Visibility != Visibility.Collapsed) throw new InvalidDataException("Clear all should hide when empty");
            }
            panel.Close();
        }
        var endpoints = AudioDevices.Read();
        if (endpoints.Any(x => string.IsNullOrWhiteSpace(x.Id) || string.IsNullOrWhiteSpace(x.Name)))
            throw new InvalidDataException("Audio endpoint identity");
        foreach (var endpoint in endpoints)
        {
            var level = AudioEndpoint.Read(id: endpoint.Id);
            if (level.Percent is < 0 or > 100) throw new InvalidDataException("Endpoint volume range");
        }
        var (apps, unavailable) = System.Threading.Tasks.Task.Run(() =>
        {
            var sessions = AudioDevices.Sessions(endpoints, out int restricted);
            return (sessions, restricted);
        }).GetAwaiter().GetResult();
        if (apps.Any(x => x.Percent is < 0 or > 100 || string.IsNullOrEmpty(x.InstanceId)))
            throw new InvalidDataException("App session volume or identity");
        var audio = System.Threading.Tasks.Task.Run(() => new QuickPanelData(PanelKind.Audio).ReadAsync(false)).GetAwaiter().GetResult();
        if (audio.Count(r => r.Section == "Volume") != 1 || audio.First(r => r.Section == "Volume").Volume is null ||
            !audio.Any(r => r.Navigate == PanelKind.Mixer) || audio.Count(r => r.Default) != endpoints.Count(e => e.Default))
            throw new InvalidDataException("Master volume or default selection");
        var mixer = System.Threading.Tasks.Task.Run(() => new QuickPanelData(PanelKind.Mixer).ReadAsync(false)).GetAwaiter().GetResult();
        if (mixer.Count(r => r.Volume is not null && r.Section is "Input devices" or "Output devices") != endpoints.Length)
            throw new InvalidDataException("Mixer endpoint sliders");
        var window = new QuickPanelWindow(PanelKind.Mixer);
        PanelVolume volume = new(20, false, _ => throw new InvalidDataException("Unexpected volume write"),
            () => throw new InvalidDataException("Unexpected mute write"));
        var sliderRow = new PanelRow("Volume", "Master volume", "", "volume", Key: "master", Volume: volume);
        window.Display([sliderRow]);
        var rowElement = window.Rows.Children[1];
        window.Display([sliderRow with { Volume = volume with { Percent = 80 } }]);
        if (!ReferenceEquals(rowElement, window.Rows.Children[1])) throw new InvalidDataException("Volume refresh replaced the row");
        window.Display([new("Output devices", "Primary", "Default device", "headphones", Key: "primary", Default: true),
            new("Output devices", "Secondary", "", "headphones", Key: "secondary"),
            new("Apps", "Primary app", "Primary", "volume", Key: "primary|a", Volume: volume),
            new("Apps", "Secondary app", "Secondary", "volume", Key: "secondary|b", Volume: volume)]);
        if ((string?)window.OutputPicker.SelectedItem != "Default device" || window.Rows.Children.Count != 5)
            throw new InvalidDataException("Mixer should start filtered to default output");
        window.OutputPicker.SelectedItem = "All outputs";
        if (window.Rows.Children.Count != 6) throw new InvalidDataException("All outputs filter");
        window.Close();
        if (AudioDevices.IsRunningSession(0) || !AudioDevices.IsRunningSession(1) || AudioDevices.IsRunningSession(2))
            throw new InvalidDataException("Inactive audio session filtering");
        var folder = Directory.CreateTempSubdirectory("GraphiteClocksTest");
        var clockFile = Path.Combine(folder.FullName, "world-clocks.json");
        try
        {
            var indore = new WorldClock("Indore", "India Standard Time");
            var sydney = new WorldClock("Sydney", "AUS Eastern Standard Time");
            WorldClocks.Add(indore, clockFile); WorldClocks.Add(sydney, clockFile); WorldClocks.Add(indore, clockFile);
            var clocks = WorldClocks.Read(clockFile);
            var instant = new DateTimeOffset(2026, 12, 26, 8, 0, 0, TimeSpan.Zero);
            if (clocks.Length != 2 || clocks[0].Time(instant).Offset != TimeSpan.FromMinutes(330) || clocks[1].Time(instant).Offset != TimeSpan.FromHours(11))
                throw new InvalidDataException("World clock persistence or daylight saving time");
            WorldClocks.Remove(indore.Key, clockFile);
            if (WorldClocks.Read(clockFile).Single().City != "Sydney") throw new InvalidDataException("World clock removal");
        }
        finally { folder.Delete(recursive: true); }
        var banner = new NotificationBannerWindow("Example app", "Preview title", "Preview notification body.");
        var longBanner = new NotificationBannerWindow("Example app", "Preview title", string.Concat(Enumerable.Repeat("Long notification message. ", 12)));
        var emptyBanner = new NotificationBannerWindow("Example app", "Preview title", "");
        if (banner.Height >= 111 || longBanner.Height <= banner.Height || emptyBanner.Height >= banner.Height)
            throw new InvalidDataException("Notification card did not size to its content");
        var bannerHandle = new System.Windows.Interop.WindowInteropHelper(banner).EnsureHandle();
        if ((NotificationBannerWindow.GetWindowLongPtrW(bannerHandle, -20) & 0x40080) != 0x80)
            throw new InvalidDataException("Banner must be a tool window excluded from Alt+Tab");
        var bannerContent = (FrameworkElement)banner.Content;
        bannerContent.Measure(new Size(352, banner.Height));
        bannerContent.Arrange(new Rect(0, 0, 352, banner.Height));
        bannerContent.UpdateLayout();
        banner.Close();
        longBanner.Close();
        emptyBanner.Close();
        if (BluetoothConnections.ParseAddress("12:34:56:78:9A:BC") != 0x123456789ABC || BluetoothConnections.ParseAddress("01") != 0)
            throw new InvalidDataException("Bluetooth address validation");
        Console.WriteLine($"PASS: Graphite panels render and filter; {endpoints.Length} endpoint levels, {apps.Length} app sessions, {unavailable} restricted outputs; mixer defaults, world clocks, and banner layout verified.");
    }

    private static void CheckEditor()
    {
        var folder = Directory.CreateTempSubdirectory("GraphiteDesktopTest");
        var path = Path.Combine(folder.FullName, "launchers.json");
        try
        {
            var store = new ConfigurationStore(path);
            var entries = LauncherPresets.Names.Where(p => p is "Command Palette" or "Windows Terminal" or "Spotify" or "ChatGPT" or "Files")
                .Select(p => LauncherPresets.Create(p, [])).Select(e => e.Kind == "appId" ? e with { Target = "test!App" } : e).ToList();
            store.Save(new LauncherConfiguration(2, entries));
            if (!BannerPreference.Read(path)) throw new InvalidDataException("New banners should be on");
            BannerPreference.Write(path, false);
            if (BannerPreference.Read(path)) throw new InvalidDataException("Disabled banners should stay off");
            BannerPreference.Write(path, true);
            var editor = new LauncherWindow(store);
            if (editor.Rows.Items.Count != 6 || editor.Preview.Source is null) throw new InvalidDataException("Editor state");
            editor.Rows.SelectedIndex = 2;
            CheckLayout(editor);
            editor.Label.Text = "My player";
            editor.Down.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            if (editor.Rows.SelectedIndex != 3 || editor.Label.Text != "My player") throw new InvalidDataException("Editor reorder");
            editor.MediaTab.IsChecked = true;
            if (editor.Rows.Items.Count != 5 || editor.Art.SelectedItem as string != "Automatic")
                throw new InvalidDataException("Media presets");
            editor.ActionPicker.SelectedIndex = 2;
            editor.SystemTab.IsChecked = true;
            editor.RemoveButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            editor.HotkeyTab.IsChecked = true;
            editor.WinEPicker.SelectedValue = "Custom";
            if (!editor.CloseToTraySwitch.IsChecked.GetValueOrDefault() || editor.HotkeySwitch.IsChecked == true ||
                editor.HotkeyPage.Visibility != Visibility.Visible || editor.ManagerPicker.Visibility != Visibility.Visible)
                throw new InvalidDataException("Hotkey settings or tray defaults");
            editor.WinEPicker.SelectedValue = "Explorer";
            if (editor.ManagerPicker.Visibility != Visibility.Collapsed) throw new InvalidDataException("File picker visibility");
            editor.SettingsTab.IsChecked = true;
            if (editor.SettingsPanel.Visibility != Visibility.Visible || editor.LauncherPanel.Visibility != Visibility.Collapsed)
                throw new InvalidDataException("Settings tab visibility");
            editor.LiveTraySwitch.IsChecked = true;
            editor.HideTaskbarSwitch.IsChecked = true;
            editor.Close();
            if (!store.Load().SequenceEqual(entries) || store.LiveTrayEnabled || store.HideTaskbar)
                throw new InvalidDataException("Cancelled edit saved");
            var save = new LauncherWindow(store);
            save.ThemesTab.IsChecked = true;
            if (save.ThemesPage.Visibility != Visibility.Visible || save.ThemePreview.Background == null) throw new InvalidDataException("Themes");
            save.RunningTab.IsChecked = true;
            var testRule = new SenderRule("Test sender");
            var instant = DateTimeOffset.UtcNow;
            foreach (var duration in new[] { 15, 30, 60 })
            {
                var muted = testRule with { MutedUntil = SenderRule.Deadline(duration, instant) };
                if (!muted.InCenter || muted.CanBanner(instant.UtcTicks) || !muted.CanBanner(instant.AddMinutes(duration).UtcTicks + 1))
                    throw new InvalidDataException("Timed mute");
            }
            if ((testRule with { Enabled = false }).InCenter || (testRule with { Center = false }).InCenter ||
                (testRule with { Banner = false }).CanBanner(instant.UtcTicks) || (testRule with { MutedUntil = long.MaxValue }).CanBanner(instant.UtcTicks))
                throw new InvalidDataException("Sender filters");
            var card = save.SenderCard("test.sender", "Test sender");
            var body = (System.Windows.Controls.StackPanel)card.Child;
            var options = (System.Windows.Controls.StackPanel)body.Children[1];
            var actions = (System.Windows.Controls.WrapPanel)options.Children[3];
            var toggle = (System.Windows.Controls.Button)actions.Children[3];
            if (actions.Children.Count != 4 || (string)toggle.Content != "Until I unmute") throw new InvalidDataException("Mute toggle");
            foreach (int choice in new[] { 0, 1, 2, 3 })
            {
                actions.Children[choice].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                if ((string)toggle.Content != "Unmute") throw new InvalidDataException("Missing unmute action");
                toggle.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                if ((string)toggle.Content != "Until I unmute") throw new InvalidDataException("Unmute failed");
            }
            var phoneLink = new RegisteredApp("Phone Link", "Microsoft.YourPhone_8wekyb3d8bbwe!App");
            if (!NotificationArtwork.IsForwardedWhatsApp(phoneLink, " WhatsApp ") ||
                !NotificationArtwork.IsForwardedWhatsApp(phoneLink, "WhatsApp: message") ||
                NotificationArtwork.IsForwardedWhatsApp(phoneLink, "Other") ||
                NotificationArtwork.IsForwardedWhatsApp(new("Other", "other!App"), "WhatsApp"))
                throw new InvalidDataException("Forwarded notification artwork");
            save.StartBreak.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            if (save.TimeLeft.Text != "05:00" || !save.PauseTimer.IsEnabled) throw new InvalidDataException("Start break");
            save.PauseTimer.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            if ((string)save.PauseTimer.Content != "Resume") throw new InvalidDataException("Timer pause");
            save.PauseTimer.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            save.ResetSession.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            if (save.TimeLeft.Text != "25:00" || save.PauseTimer.IsEnabled) throw new InvalidDataException("Timer reset");
            save.QuickNote.Text = "Local scratchpad";
            save.SaveNoteButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            string note = Path.Combine(folder.FullName, "quick-note.txt");
            if (File.ReadAllText(note) != save.QuickNote.Text) throw new InvalidDataException("Quick note");
            File.Delete(note);
            Console.WriteLine("PASS: Mute toggle, Phone Link artwork routing and local note save.");
            var bannerCheck = (System.Windows.Controls.CheckBox)options.Children[0];
            bannerCheck.IsChecked = false;
            bannerCheck.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.CheckBox.ClickEvent));
            var quietPanel = new QuickPanelWindow(PanelKind.Notifications, quietConfigPath: path);
            if (quietPanel.QuietRow.Visibility != Visibility.Visible || quietPanel.QuietSwitch.IsChecked == true)
                throw new InvalidDataException("DND switch default state");
            quietPanel.QuietSwitch.IsChecked = true;
            quietPanel.QuietSwitch.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.CheckBox.ClickEvent));
            var enabledQuiet = NotificationQuietMode.Read(path);
            if (!enabledQuiet.Enabled || enabledQuiet.AllowsBanner(DateTimeOffset.UtcNow.UtcTicks)) throw new InvalidDataException("DND failed to suppress banners");
            quietPanel.Close();
            var quietEditor = new LauncherWindow(store);
            if (quietEditor.QuietSwitch.IsChecked != true) throw new InvalidDataException("Editor did not load Dock DND setting");
            quietEditor.QuietSwitch.IsChecked = false;
            quietEditor.QuietSwitch.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.CheckBox.ClickEvent));
            var resumedQuiet = NotificationQuietMode.Read(path);
            if (resumedQuiet.Enabled || resumedQuiet.AllowsBanner(resumedQuiet.ChangedAtUtcTicks) || !resumedQuiet.AllowsBanner(resumedQuiet.ChangedAtUtcTicks + 1))
                throw new InvalidDataException("DND replay suppression or resume failed");
            quietEditor.Close();
            var resumedPanel = new QuickPanelWindow(PanelKind.Notifications, quietConfigPath: path);
            if (resumedPanel.QuietSwitch.IsChecked == true) throw new InvalidDataException("Dock did not load editor DND setting");
            resumedPanel.Close();
            Console.WriteLine("PASS: Graphite DND switches share persistent state and do not replay paused banners.");
            save.Preset.SelectedItem = "Default browser";
            save.AddButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            save.Label.Text = "My browser";
            save.Art.SelectedItem = "Firefox";
            save.Rows.SelectedIndex = 0;
            save.RemoveButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            save.MediaTab.IsChecked = true;
            if (save.ActionPicker.SelectedIndex != 0) throw new InvalidDataException("Cancelled swap saved");
            save.Rows.SelectedIndex = 1;
            save.Label.Text = "Playback";
            save.Art.SelectedItem = "Spotify";
            save.Up.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            save.SystemTab.IsChecked = true;
            if (save.Rows.Items.Count != 6) throw new InvalidDataException("System presets");
            save.Preset.SelectedItem = "Device batteries";
            save.AddButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            save.Preset.SelectedItem = "Default browser";
            save.AddButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            save.MediaTab.IsChecked = true;
            if (save.Label.Text != "Playback") throw new InvalidDataException("Lost unsaved edits");
            CheckLayout(save);
            save.SettingsTab.IsChecked = true;
            save.LiveTraySwitch.IsChecked = true;
            save.CloseToTraySwitch.IsChecked = false;
            save.WinKeyPicker.SelectedValue = "Start";
            save.WinEPicker.SelectedValue = "Explorer";
            save.SaveButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            if (save.Status.Text != "Changes applied.") throw new InvalidDataException("Save confirmation missing");
            save.SaveButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            if (save.Status.Text != "Changes applied.") throw new InvalidDataException("Repeat save failed");
            var updated = store.Load();
            if (store.CloseToTray || store.Hotkeys is not { Enabled: false, WinKey: "Start", WinE: "Explorer" })
                throw new InvalidDataException("Saved automation settings did not survive a reload");
            if (!store.EditorShortcutConfigured || updated.Count(x => x.Kind == "editor") != 1 ||
                store.MainWithEditor(updated.Where(x => x.Kind != "editor").ToList()).Any(x => x.Kind == "editor") ||
                store.Senders["test.sender"].Banner || !store.Senders["test.sender"].Center) throw new InvalidDataException("Editor shortcut or center-only sender");
            Console.WriteLine("PASS: Graphite shortcut, navigation, sender delivery and mute intervals.");
            if (updated.Count != 6 || updated[^1].Kind != "browser" || updated[^1].Name != "My browser" ||
                updated[^1].IconPath != "graphite:firefox" || updated[0].Id != entries[1].Id)
                throw new InvalidDataException($"Editor save: {save.Status.Text}");
            if (store.Media[0].Name != "Playback" || store.Media[0].IconPath != "graphite:spotify" ||
                store.SystemInfo[0].Target != "system.tray" || store.SystemInfo[^2].Target != "system.devices" || store.SystemInfo[^1].Kind != "browser" ||
                !store.LiveTrayEnabled || store.HideTaskbar)
                throw new InvalidDataException("Control configuration lost");
            using var media = new MediaBand();
            using var system = new SystemBand();
            media.Configure(store);
            system.Configure(store);
            Console.WriteLine("PASS: Configured media and system bands on the UI thread.");
            if (media.Band.Items[0].Command?.Id != "org.graphite.launcher.media.toggle" ||
                system.Band.Items[0].Command?.Id != "org.graphite.launcher.system.tray" ||
                system.Band.Items[^1].Command?.Id != "org.graphite.launcher.system.app.browser")
                throw new InvalidDataException("Configured command identities");
            var profilePath = Path.Combine(folder.FullName, "preset.json");
            var profile = new ProfilePreset(1, new LauncherConfiguration(3, [.. updated], store.Media, store.SystemInfo, true, false, store.Appearance),
                [new("Sydney", "AUS Eastern Standard Time")], true, true);
            ProfilePresets.Write(profilePath, profile);
            var restored = ProfilePresets.Read(profilePath);
            if (!restored.Configuration.Launchers.SequenceEqual(updated) || !restored.Configuration.Media!.SequenceEqual(store.Media) ||
                !restored.Configuration.SystemInfo!.SequenceEqual(store.SystemInfo) || restored.Configuration.Appearance != store.Appearance || !restored.Clocks.SequenceEqual(profile.Clocks) || !restored.NotificationBanners)
                throw new InvalidDataException("Incomplete preset round trip");
            ProfilePresets.ApplyExtras(restored, path);
            if (!ProfilePresets.Capture(restored.Configuration, path).Clocks.SequenceEqual(profile.Clocks) || !ProfilePresets.Capture(restored.Configuration, path).NotificationBanners || ProfilePresets.Capture(restored.Configuration, path).DoNotDisturb != true)
                throw new InvalidDataException("Preset extras not restored");
            File.Delete(profilePath); File.Delete(Path.Combine(folder.FullName, "world-clocks.json")); File.Delete(Path.Combine(folder.FullName, "notification-banners.enabled"));
            File.Delete(Path.Combine(folder.FullName, "notification-dnd.state"));
            save.Close();
            Console.WriteLine("PASS: Band tabs, action swap, custom icon, system tray preset, cross-tab save and stable IDs.");
            Console.WriteLine("PASS: Editor layout, reorder, cancel, add, remove, icon selection, save and reopen.");
        }
        finally { File.Delete(path); folder.Delete(); }
    }
}

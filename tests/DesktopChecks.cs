using System;
using System.IO;
using System.Linq;
using GraphiteLauncher.Editor;
using GraphiteLauncher.Models;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GraphiteLauncher.Artwork;
using GraphiteLauncher.Bands;
using GraphiteLauncher.Services;

namespace GraphiteLauncher;

// Non-interactive checks. No media keys, app launches, volume changes or live profile writes.
internal static class DesktopChecks
{
    internal static void Run()
    {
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
        var band = new Microsoft.CommandPalette.Extensions.Toolkit.WrappedDockItem([], "test", "Test");
        var layout = new BandLayout(band, "system");
        foreach (bool visible in new[] { false, true, false })
        {
            layout.Apply([ControlPresets.SystemInfo[3] with { ShowLabel = visible },
                ControlPresets.SystemInfo[2] with { ShowLabel = visible }], store,
                target => target == "system.devices" ? devices : battery);
            if (band.Items.Length == 1) layout.Devices([device]);
            layout.Value(battery, "81%");
            if (band.Items[0].Title != (visible ? "81%" : "") ||
                band.Items[1].Title != (visible ? "35%" : ""))
                throw new InvalidDataException("Live label refresh");
        }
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

    private static void CheckLayout(LauncherWindow editor)
    {
        var panel = (FrameworkElement)editor.Content;
        panel.Measure(new Size(790, 520));
        panel.Arrange(new Rect(0, 0, 790, 520));
        panel.UpdateLayout();
        if (editor.Rows.ActualWidth < 110 || editor.Art.ActualWidth < 100 ||
            editor.SaveButton.ActualWidth < 80) throw new InvalidDataException("Editor layout");
        if (Environment.GetEnvironmentVariable("GRAPHITE_TEST_PREVIEW") != "1") return;
        var drawing = new DrawingVisual();
        using (var ctx = drawing.RenderOpen())
        {
            ctx.DrawRectangle(editor.Background, null, new Rect(0, 0, 790, 590));
            ctx.DrawRectangle(new VisualBrush(panel), null, new Rect(24, 20, panel.ActualWidth, panel.ActualHeight));
            int x = 22;
            foreach (var name in new[] { "command", "openai", "spotify", "claude", "youtube", "googlechrome", "firefox",
                "previous", "play", "pause", "next", "volume", "quiet", "muted", "music", "wifi", "bluetooth",
                "phone", "mouse", "keyboard", "headphones", "clock", "bell", "battery", "browser", "app" })
            {
                ctx.DrawImage(GraphiteIcons.Image(name), new Rect(x, 535, 24, 24));
                x += 29;
            }
        }
        var bitmap = new RenderTargetBitmap(790, 590, 96, 96, PixelFormats.Pbgra32);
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
        if (Environment.GetEnvironmentVariable("GRAPHITE_TEST_PREVIEW") == "1")
        {
            tray.Display([.. items, new("Spotify", "Spotify", "", GraphiteIcons.Image("spotify")),
                new("Browser", "Browser", "", GraphiteIcons.Image("browser"))]);
            var panel = (FrameworkElement)tray.Content;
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
        Console.WriteLine("PASS: Tray search, snapshot menu guard, empty state and monochrome alpha.");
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
            var editor = new LauncherWindow(store);
            if (editor.Rows.Items.Count != 5 || editor.Preview.Source is null) throw new InvalidDataException("Editor state");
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
            editor.Close();
            if (!store.Load().SequenceEqual(entries)) throw new InvalidDataException("Cancelled edit saved");
            var save = new LauncherWindow(store);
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
            save.Preset.SelectedItem = "System tray";
            save.AddButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            save.Preset.SelectedItem = "Default browser";
            save.AddButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            save.MediaTab.IsChecked = true;
            if (save.Label.Text != "Playback") throw new InvalidDataException("Lost unsaved edits");
            CheckLayout(save);
            save.SaveButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            var updated = store.Load();
            if (updated.Count != 5 || updated[^1].Kind != "browser" || updated[^1].Name != "My browser" ||
                updated[^1].IconPath != "graphite:firefox" || updated[0].Id != entries[1].Id)
                throw new InvalidDataException($"Editor save: {save.Status.Text}");
            if (store.Media[0].Name != "Playback" || store.Media[0].IconPath != "graphite:spotify" ||
                store.SystemInfo[^2].Target != "system.tray" || store.SystemInfo[^1].Kind != "browser")
                throw new InvalidDataException("Control configuration lost");
            using var media = new MediaBand();
            using var system = new SystemBand();
            media.Configure(store);
            system.Configure(store);
            if (media.Band.Items[0].Command?.Id != "org.graphite.launcher.media.toggle" ||
                system.Band.Items[^2].Command?.Id != "org.graphite.launcher.system.tray" ||
                system.Band.Items[^1].Command?.Id != "org.graphite.launcher.system.app.browser")
                throw new InvalidDataException("Configured command identities");
            Console.WriteLine("PASS: Band tabs, action swap, custom icon, system tray preset, cross-tab save and stable IDs.");
            Console.WriteLine("PASS: Editor layout, reorder, cancel, add, remove, icon selection, save and reopen.");
        }
        finally { File.Delete(path); folder.Delete(); }
    }
}

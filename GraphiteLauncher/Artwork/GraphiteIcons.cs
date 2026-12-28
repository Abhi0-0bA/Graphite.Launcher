// Publisher: Abhiraj Singh
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GraphiteLauncher.Editor;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace GraphiteLauncher.Artwork;

internal static class GraphiteIcons
{
    private static readonly Brush Mono = Frozen(new SolidColorBrush(Color.FromRgb(232, 232, 232)));
    private static readonly Brush Spotify = Frozen(new SolidColorBrush(Color.FromRgb(30, 215, 96)));
    private static readonly Brush OpenAi = Frozen(new SolidColorBrush(Color.FromRgb(16, 163, 127)));
    private static readonly Brush Claude = Frozen(new SolidColorBrush(Color.FromRgb(217, 119, 87)));
    // One continuous ramp across the 24-unit canvas, including disconnected strokes.
    private static readonly Brush Blue = Frozen(new LinearGradientBrush(
        Color.FromRgb(139, 228, 255), Color.FromRgb(57, 138, 255), new Point(6, 2), new Point(18, 22))
        { MappingMode = BrushMappingMode.Absolute });

    private static Brush Frozen(Brush brush)
    {
        brush.Freeze();
        return brush;
    }

    private static readonly ConcurrentDictionary<string, BitmapSource> Cache = new(StringComparer.Ordinal);
    internal static bool Coloured => FlyoutAppearance.Current.Surface == "Coloured";
    internal const string Prefix = "graphite:";

    internal static IconInfo For(string value)
    {
        if (!value.StartsWith(Prefix, StringComparison.Ordinal))
        {
            var path = Environment.ExpandEnvironmentVariables(value);
            if (!Path.IsPathRooted(path)) path = Path.Combine(AppContext.BaseDirectory, path);
            return new IconInfo(File.Exists(path) ? path : "\uE756");
        }
        return DockIconFile.Create(Image(value[Prefix.Length..]));
    }

    internal static BitmapSource Image(string name) => Cache.GetOrAdd((Coloured ? "color:" : "") + name,
        _ => Desktop.Dispatcher.Invoke(() => Render(name)));

    internal static BitmapSource ControlImage(string name, bool large)
    {
        if (!large || name is not ("previous" or "next" or "play" or "pause" or "volume" or "muted" or "quiet"))
            return Image(name);
        return Cache.GetOrAdd("default:" + Coloured + name, _ => Desktop.Dispatcher.Invoke(() =>
        {
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                // Give play/pause slightly more visual weight than the adjacent skip buttons.
                double inset = name is "play" or "pause" ? 1 : 6;
                dc.DrawImage(Image(name), new Rect(inset, inset, 96 - inset * 2, 96 - inset * 2));
            }
            var image = new RenderTargetBitmap(96, 96, 96, 96, PixelFormats.Pbgra32);
            image.Render(visual);
            image.Freeze();
            return image;
        }));
    }

    internal static IconInfo Control(string name) =>
        DockIconFile.Create(ControlImage(name, Services.DockPresentation.Current.DefaultSize));

    internal static string BatteryGlyph(int? percent, bool plugged = false) => percent is int p
        ? (plugged ? "charging-" : "battery-") + Math.Clamp(p, 0, 100).ToString(CultureInfo.InvariantCulture) : "battery";

    internal static IconInfo Clock(DateTime local) =>
        DockIconFile.Create(Desktop.Dispatcher.Invoke(() => Render("digital-clock", local)), "\uE823");

    internal static IconInfo CompactBattery(string glyph) => DockIconFile.Create(Cache.GetOrAdd("compact:" + Coloured + glyph, _ =>
    {
        var source = Image(glyph);
        var pixels = new byte[96 * 96 * 4];
        source.CopyPixels(pixels, 96 * 4, 0);
        int right = 0;
        for (int y = 0; y < 96; y++)
            for (int x = 0; x < 96; x++)
                if (pixels[(y * 96 + x) * 4 + 3] > 0) right = Math.Max(right, x);
        int shift = Math.Max(0, 94 - right);
        if (shift == 0) return source;
        var shifted = new byte[pixels.Length];
        for (int y = 0; y < 96; y++)
            Buffer.BlockCopy(pixels, y * 384, shifted, y * 384 + shift * 4, (96 - shift) * 4);
        var result = BitmapSource.Create(96, 96, 96, 96, PixelFormats.Pbgra32, null, shifted, 384);
        result.Freeze();
        return result;
    }));

    // Coordinates are in a 24-unit square. The transport glyphs have extra optical padding.
    internal static BitmapSource Render(string name, DateTime time = default)
    {
        var visual = new DrawingVisual();
        Brush ink = !Coloured ? Mono : name switch
        {
            "tray" or "bell" or "battery" => Brushes.White,
            _ when name.StartsWith("battery-", StringComparison.Ordinal) ||
                name.StartsWith("charging-", StringComparison.Ordinal) => Brushes.White,
            "spotify" => Spotify,
            "openai" => OpenAi,
            "claude" => Claude,
            "youtube" => Brushes.Red,
            _ => Blue
        };
        var pen = new Pen(ink, 1.95) { StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        using (var dc = visual.RenderOpen())
        {
            dc.PushTransform(new ScaleTransform(4, 4));
            void Draw(string path, bool fill = false) =>
                dc.DrawGeometry(fill ? ink : null, fill ? null : pen, Geometry.Parse(path));
            var mark = BrandPaths.Get(name);
            bool charging = name.StartsWith("charging-", StringComparison.Ordinal);
            if ((charging || name.StartsWith("battery-", StringComparison.Ordinal)) &&
                int.TryParse(name.AsSpan(charging ? 9 : 8), NumberStyles.None, CultureInfo.InvariantCulture, out int charge))
            {
                dc.DrawRoundedRectangle(null, new Pen(ink, 1.5), new Rect(1.1, 5.8, 19, 12.4), 3, 3);
                Draw("M22.6 10.5V13.5");
                if (charge > 0)
                    dc.DrawRoundedRectangle(ink, null, new Rect(3, 7.7, Math.Max(1, 15.2 * charge / 100), 8.6), 1.3, 1.3);
                if (charging)
                {
                    var bolt = Geometry.Parse("M13.8 2L5.8 13H10.6L8.4 22L16.8 10.5H12Z");
                    dc.DrawGeometry(null, new Pen(Brushes.Black, 2.2) { LineJoin = PenLineJoin.Round }, bolt);
                    dc.DrawGeometry(ink, null, bolt);
                }
            }
            else if (mark is not null)
            {
                dc.PushTransform(new ScaleTransform(0.91, 0.91, 12, 12));
                Draw(mark, true);
                dc.Pop();
            }
            else switch (name)
            {
                case "window": Draw("M3 4H21V20H3Z M3 9H21"); break;
                case "new-window": Draw("M10 5H3V20H19V13 M17 2V10 M13 6H21"); break;
                case "private-window": Draw("M7 11V8A5 5 0 0 1 17 8V11 M5 11H19V21H5Z M12 15V17"); break;
                case "folder-open": Draw("M2 19V5H9L12 8H20V11 M2 19L5 11H22L19 19Z"); break;
                case "heart": Draw("M12 20L4 12C-2 5 7 0 12 7C17 0 26 5 20 12Z"); break;
                case "search": Draw("M16 10A6 6 0 1 1 4 10A6 6 0 1 1 16 10 M15 15L21 21"); break;
                case "pin":
                case "unpin":
                    Draw("M7 3H17 M8 3V10L5 14H19L16 10V3 M12 14V21");
                    if (name == "unpin") Draw("M3 3L21 21");
                    break;
                case "minimize": Draw("M4 15H20"); break;
                case "close": Draw("M5 5L19 19 M19 5L5 19"); break;
                case "command":
                    Draw("M8.7 8.7H5.6A3.1 3.1 0 1 1 8.7 5.6V18.4A3.1 3.1 0 1 1 5.6 15.3H18.4A3.1 3.1 0 1 1 15.3 18.4V5.6A3.1 3.1 0 1 1 18.4 8.7Z");
                    break;
                case "previous":
                case "next":
                    if (name == "previous") dc.PushTransform(new ScaleTransform(-1, 1, 12, 12));
                    Draw("M5 6.9Q5 5 6.9 6L14.4 10.9Q16 12 14.4 13.1L6.9 18Q5 19 5 17.1Z", true);
                    Draw("M18.2 6.3V17.7");
                    if (name == "previous") dc.Pop();
                    break;
                case "play":
                    Draw("M6.8 5.9Q6.8 3.7 9 4.9L18.9 10.7Q21 12 18.9 13.3L9 19.1Q6.8 20.3 6.8 18.1Z", true);
                    break;
                case "pause":
                    dc.DrawRoundedRectangle(ink, null, new Rect(6, 5, 4, 14), 1.6, 1.6);
                    dc.DrawRoundedRectangle(ink, null, new Rect(14, 5, 4, 14), 1.6, 1.6);
                    break;
                case "muted":
                case "volume":
                case "quiet":
                    Draw("M3 10Q3 9 4 9H7L11 5.4Q12.5 4 12.5 6V18Q12.5 20 11 18.6L7 15H4Q3 15 3 14Z");
                    if (name == "muted") Draw("M16.5 10L21 14.5M21 10L16.5 14.5");
                    else
                    {
                        Draw("M16.2 9Q18.5 12 16.2 15");
                        if (name == "volume") Draw("M19 6.6Q23.8 12 19 17.4");
                    }
                    break;
                case "music": Draw("M9 17V6L20 4V15M9 9L20 7M9 17A3.2 2.6 0 1 1 8.99 16.9M20 15A3.2 2.6 0 1 1 19.99 14.9"); break;
                case "tray": Draw("M5 8.5L12 15.5L19 8.5"); break;
                case "wifi-off":
                    Draw("M2 3L22 21M2 8Q3 7 4 6.7M9 4.2Q16 3 22 8M5.5 12Q7 10.8 8.5 10.2M15 9.9Q17 10.5 18.5 12M9 15.7Q10 14.7 12 14.5");
                    dc.DrawEllipse(ink, null, new Point(12, 19), 1.4, 1.4); break;
                case "network": dc.DrawEllipse(null, pen, new Point(12, 12), 10, 10); Draw("M2 12H22M12 2Q3 12 12 22Q21 12 12 2"); break;
                case "ethernet": Draw("M3 5H21V16H16V19H8V16H3ZM7 9V12M12 9V12M17 9V12"); break;
                case "vpn": Draw("M12 2L21 6V11Q21 18 12 22Q3 18 3 11V6ZM8 12L11 15L16 9"); break;
                case "wifi": Draw("M2 8Q12 0 22 8M5.5 12Q12 6.6 18.5 12M9 15.7Q12 13 15 15.7"); dc.DrawEllipse(ink, null, new Point(12, 19), 1.4, 1.4); break;
                case "bluetooth": Draw("M6 7L17.5 16.5L12 21V3L17.5 7.5L6 17"); break;
                case "mouse": dc.DrawRoundedRectangle(null, pen, new Rect(5, 2, 14, 20), 7, 7); Draw("M12 6V9"); break;
                case "phone": dc.DrawRoundedRectangle(null, pen, new Rect(5.5, 2, 13, 20), 3, 3); Draw("M10.5 18.5H13.5"); break;
                case "keyboard":
                    dc.DrawRoundedRectangle(null, pen, new Rect(1.5, 5, 21, 14), 3, 3);
                    Draw("M8 15H16");
                    for (int x = 6; x <= 18; x += 4) Draw($"M{x} 9V9.2M{x} 12V12.2");
                    break;
                case "mic": Draw("M9 3Q12 1 15 3V12Q15 15 12 15Q9 15 9 12ZM5 11V12A7 7 0 0 0 19 12V11M12 19V22M9 22H15"); break;
                case "headphones": Draw("M3 15V11A9 9 0 0 1 21 11V15M3 13H6Q8 13 8 15V18Q8 20 6 20H5Q3 20 3 18ZM21 13H18Q16 13 16 15V18Q16 20 18 20H19Q21 20 21 18Z"); break;
                case "bell": Draw("M5.5 10A6.5 6.5 0 0 1 18.5 10Q18.5 14 20.5 16Q21.5 18 18 18H6Q2.5 18 3.5 16Q5.5 14 5.5 10M10 21Q12 22.6 14 21"); break;
                case "battery": dc.DrawRoundedRectangle(null, pen, new Rect(1.5, 6.5, 18, 11), 3, 3); Draw("M22.5 10.5V13.5"); break;
                case "clock":
                    dc.DrawEllipse(null, pen, new Point(12, 12), 10, 10);
                    void Hand(double angle, double length) => dc.DrawLine(pen, new Point(12, 12),
                        new Point(12 + length * Math.Sin(angle), 12 - length * Math.Cos(angle)));
                    Hand((time.Hour + time.Minute / 60d) * Math.PI / 6, 4.7);
                    Hand(time.Minute * Math.PI / 30, 7.3);
                    break;
                case "digital-clock":
                    // Fit the actual glyph outlines rather than font line metrics:
                    // this uses nearly the whole square Dock slot without padding.
                    var typeface = new Typeface(new FontFamily("Bahnschrift"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Condensed);
                    var digits = new FormattedText(time.ToString("HH:mm", CultureInfo.InvariantCulture),
                        CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, 20, ink, 1);
                    var outline = digits.BuildGeometry(new Point(0, 0));
                    var bounds = outline.Bounds;
                    double sx = 23.4 / bounds.Width;
                    double sy = Math.Min(12.5 / bounds.Height, sx * 1.55);
                    dc.PushTransform(new TranslateTransform((24 - bounds.Width * sx) / 2 - bounds.X * sx,
                        (24 - bounds.Height * sy) / 2 - bounds.Y * sy));
                    dc.PushTransform(new ScaleTransform(sx, sy));
                    dc.DrawGeometry(ink, null, outline);
                    dc.Pop();
                    dc.Pop();
                    break;
                case "browser": dc.DrawEllipse(null, pen, new Point(12, 12), 10, 10); dc.DrawEllipse(null, pen, new Point(12, 12), 4.6, 10); Draw("M2 12H22"); break;
                default: dc.DrawRoundedRectangle(null, pen, new Rect(3, 3, 18, 18), 5, 5); Draw("M8 12H16M12 8V16"); break;
            }
            dc.Pop();
        }
        var bitmap = new RenderTargetBitmap(96, 96, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }
}


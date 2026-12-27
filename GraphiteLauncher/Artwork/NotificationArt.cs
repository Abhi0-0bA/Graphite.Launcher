// Publisher: Abhiraj Singh
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml.Linq;
using GraphiteLauncher.Services;

namespace GraphiteLauncher.Artwork;

// Accessed only by the WPF dispatcher. Use a bounded decoded-image cache,
// never cache message text or download anything when a toast arrives.
internal static class NotificationArt
{
    private static readonly Lazy<ZipArchive?> Pack = new(() =>
    {
        try { return ZipFile.OpenRead(Path.Combine(AppContext.BaseDirectory, "Assets", "NotificationArt.zip")); }
        catch (Exception) { return null; }
    });
    private static readonly Dictionary<string, ImageSource> EmojiCache = [];
    private static readonly FontFamily Fallback = new("Segoe UI Emoji, Segoe UI Symbol");

    internal static ImageSource Badge(ForwardedApp app)
    {
        var group = new DrawingGroup();
        var ink = (Color)ColorConverter.ConvertFromString("#" + app.Color);
        using (var dc = group.Open())
        {
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(33, 34, 37)), null, new Rect(0, 0, 32, 32), 8, 8);
            Geometry? mark = null;
            try
            {
                using var stream = Pack.Value?.GetEntry("icons/" + app.Icon + ".svg")?.Open();
                if (stream is not null && XElement.Load(stream).Elements().FirstOrDefault(e => e.Name.LocalName == "path")?.Attribute("d")?.Value is string path)
                    mark = Geometry.Parse(path);
            }
            catch (Exception) { /* Fall through to a labelled badge. */ }
            if (mark is not null)
            {
                dc.PushTransform(new TranslateTransform(4, 4));
                dc.DrawGeometry(new SolidColorBrush(ink), null, mark);
                dc.Pop();
            }
            else
            {
                var letters = string.Concat(app.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(w => w[0]));
                var text = new FormattedText(letters, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                    letters.Length == 1 ? 21 : 15, new SolidColorBrush(ink), 1);
                dc.DrawText(text, new Point((32 - text.Width) / 2, (32 - text.Height) / 2));
            }
        }
        var image = new DrawingImage(group);
        image.Freeze();
        return image;
    }

    internal static ImageSource? Emoji(string cluster)
    {
        var key = string.Join("-", cluster.EnumerateRunes().Select(r => r.Value.ToString("x4", CultureInfo.InvariantCulture)));
        if (EmojiCache.TryGetValue(key, out var cached)) return cached;
        try
        {
            var entry = Pack.Value?.GetEntry("emoji/" + key + ".png")
                ?? Pack.Value?.GetEntry("emoji/" + key.Replace("-fe0f", "") + ".png")
                ?? Pack.Value?.GetEntry("emoji/" + key + "-fe0f.png");
            if (entry is null) return null;
            using var input = entry.Open();
            using var stream = new MemoryStream();
            input.CopyTo(stream);
            stream.Position = 0;
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            if (EmojiCache.Count >= 256) EmojiCache.Clear();
            EmojiCache[key] = image;
            return image;
        }
        catch (Exception) { return null; }
    }

    internal static void Preview(TextBlock block, string text)
    {
        var elements = StringInfo.GetTextElementEnumerator(text);
        int plain = 0;
        while (elements.MoveNext())
        {
            var start = elements.ElementIndex;
            var scalar = char.ConvertToUtf32(text, start);
            if (scalar is not (>= 0x1F000 and <= 0x1FAFF or >= 0x2300 and <= 0x27BF)
                && (start + 1 >= text.Length || text[start + 1] != '\ufe0f')) continue;
            var cluster = elements.GetTextElement();
            if (cluster.Contains('\ufe0e')) continue;
            if (plain < start) block.Inlines.Add(new Run(text[plain..start]));
            if (Emoji(cluster) is { } source)
            {
                var size = Math.Ceiling(block.FontSize * 1.12);
                var icon = new Image { Source = source, Height = size, Width = size, IsHitTestVisible = false };
                System.Windows.Automation.AutomationProperties.SetName(icon, cluster);
                block.Inlines.Add(new InlineUIContainer(icon) { BaselineAlignment = BaselineAlignment.Center });
            }
            else block.Inlines.Add(new Run(cluster) { FontFamily = Fallback });
            plain = start + cluster.Length;
        }
        if (plain < text.Length) block.Inlines.Add(new Run(text[plain..]));
    }
}

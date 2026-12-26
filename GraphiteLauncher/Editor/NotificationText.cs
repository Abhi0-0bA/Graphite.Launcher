using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using GraphiteLauncher.Bands;

namespace GraphiteLauncher.Editor;

// Untrusted toast contents are always literal text. Never interpret markup,
// commands, local paths or application protocols from another app.
internal static partial class NotificationText
{
    [GeneratedRegex("""https?://[^\s<>"'\p{C}]+""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex WebPattern();

    [GeneratedRegex(@"\b(?:otp|one[- ]time(?:[- ](?:password|passcode|code|pin))?|(?:verification|security|login|sign[- ]in|authentication|confirmation|access|2fa|auth)\s+(?:code|pin)|passcode|code)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex CuePattern();

    [GeneratedRegex(@"\b[0-9]{4,8}\b|\b[0-9]{3}[- ][0-9]{3}\b", RegexOptions.NonBacktracking)]
    private static partial Regex Digits();

    internal static string? Code(string text)
    {
        var message = WebPattern().Replace(text, " ");
        var cues = CuePattern().Matches(message);
        if (cues.Count == 0) return null;
        var numbers = Digits().Matches(message);
        string? best = null;
        int index = 0, closest = 33;
        foreach (Match m in numbers)
        {
            while (index < cues.Count && cues[index].Index + cues[index].Length < m.Index - 32) index++;
            for (int i = index; i < cues.Count && cues[i].Index <= m.Index + m.Length + 32; i++)
            {
                int start = Math.Min(m.Index + m.Length, cues[i].Index + cues[i].Length);
                int end = Math.Max(m.Index, cues[i].Index);
                if (end - start >= closest || message.AsSpan(start, end - start).IndexOfAnyInRange('0', '9') >= 0) continue;
                closest = end - start;
                best = m.Value.Replace("-", "").Replace(" ", "");
            }
        }
        return best;
    }

    internal static IEnumerable<(int Start, string Text, Uri Address)> Links(string text)
    {
        foreach (Match match in WebPattern().Matches(text))
        {
            string raw = match.Value.TrimEnd('.', ',', '!', '?', ':', ';', ']', '}', '\u201d', '\u2019');
            if (raw.EndsWith(')') && raw.Count(c => c == ')') > raw.Count(c => c == '(')) raw = raw.TrimEnd(')');
            if (Uri.TryCreate(raw, UriKind.Absolute, out var url) && url.Scheme is "https" or "http" &&
                url.Host.Length > 0 && url.UserInfo.Length == 0 && !raw.Contains('\\'))
                yield return (match.Index, raw, url);
        }
    }

    internal static void Populate(InlineCollection inlines, string text)
    {
        int last = 0;
        foreach (var (start, label, address) in Links(text))
        {
            if (start > last) inlines.Add(new Run(text[last..start]));
            var link = new Hyperlink(new Run(label)) { Foreground = Brushes.White, Cursor = Cursors.Hand,
                ToolTip = address.AbsoluteUri, TextDecorations = TextDecorations.Underline };
            link.Click += (_, e) =>
            {
                e.Handled = true;
                try { BandCommand.Open(address.AbsoluteUri); }
                catch (Exception) { link.ToolTip = "Could not open the browser"; }
            };
            inlines.Add(link);
            last = start + label.Length;
        }
        if (last < text.Length) inlines.Add(new Run(text[last..]));
    }

    internal static Button CopyButton(string code)
    {
        var button = new Button { Content = "Copy code", Cursor = Cursors.Hand,
            Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left,
            BorderThickness = new Thickness(0), Margin = new Thickness(0, 9, 0, 0),
            Padding = new Thickness(12, 5, 12, 5), FontSize = 12, FontWeight = FontWeights.SemiBold };
        var face = new FrameworkElementFactory(typeof(Border));
        face.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
        face.SetValue(Border.BackgroundProperty, new SolidColorBrush(Color.FromArgb(36, 255, 255, 255)));
        face.SetValue(Border.PaddingProperty, button.Padding);
        face.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        button.Template = new ControlTemplate(typeof(Button)) { VisualTree = face };
        button.Click += (_, e) =>
        {
            e.Handled = true;
            try
            {
                var data = new DataObject();
                data.SetText(code, TextDataFormat.UnicodeText);
                data.SetData("ExcludeClipboardContentFromMonitorProcessing", new System.IO.MemoryStream([0, 0, 0, 0]));
                Clipboard.SetDataObject(data, true);
                button.Content = "Copied";
            }
            catch (System.Runtime.InteropServices.ExternalException) { button.Content = "Retry copy"; }
        };
        return button;
    }
}

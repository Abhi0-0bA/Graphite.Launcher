// Publisher: Abhiraj Singh
using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using GraphiteLauncher.Artwork;
using GraphiteLauncher.Services;

namespace GraphiteLauncher.Editor;

internal sealed partial class QuickPanelWindow
{
    private string? _expandedKey;
    private readonly SolidColorBrush _cardInk = new(Color.FromArgb(16, 255, 255, 255));
    private readonly SolidColorBrush _cardHighlight = new(Color.FromArgb(29, 255, 255, 255));

    private Border NotificationCard(PanelRow row)
    {
        var expanded = _expandedKey == row.Key;
        var layout = new StackPanel();
        var card = new Border { Background = _cardInk,
            Margin = new Thickness(1, 3, 1, 4), CornerRadius = new CornerRadius(15),
            Padding = new Thickness(14, 11, 10, 13), Child = layout };
        var header = new DockPanel();
        var dismiss = new Button { Content = "\u00d7", FontSize = 17, Padding = new Thickness(8, 1, 8, 2),
            VerticalAlignment = VerticalAlignment.Center, ToolTip = "Dismiss notification" };
        AutomationProperties.SetName(dismiss, "Dismiss notification from " + row.Section);
        dismiss.Click += async (_, _) =>
        {
            var current = _rows.FirstOrDefault(r => r.Key == row.Key);
            if (current?.Action is not null) await Act(current.Action);
        };
        DockPanel.SetDock(dismiss, Dock.Right);
        header.Children.Add(dismiss);
        var info = new DockPanel();
        info.Children.Add(new Image { Source = row.Artwork ?? GraphiteIcons.Image("bell"),
            Width = 23, Height = 23, Margin = new Thickness(0, 0, 9, 0) });
        var received = row.Received!.Value.LocalDateTime;
        var stamp = new TextBlock { Text = received.ToString(received.Date == DateTime.Today ? "t" : "g", CultureInfo.CurrentCulture),
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 5, 0), Foreground = Brushes.Silver, FontSize = 11.5 };
        DockPanel.SetDock(stamp, Dock.Right);
        info.Children.Add(stamp);
        info.Children.Add(new TextBlock { Text = row.Section, Foreground = Brushes.Gainsboro, FontSize = 12.5,
            FontWeight = FontWeights.Medium, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        var toggle = new Button { Content = info, HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(0), Cursor = Cursors.Hand };
        AutomationProperties.SetName(toggle, "Open " + row.Section);
        header.Children.Add(toggle);
        layout.Children.Add(header);
        void Expand()
        {
            _expandedKey = expanded ? null : row.Key;
            Render(true);
            var next = Rows.Children.OfType<Border>().FirstOrDefault(b => Equals(b.Tag, row.Key));
            if (next is null) return;
            next.BringIntoView(new Rect(0, 0, next.ActualWidth, Math.Min(next.ActualHeight, Scroller.ViewportHeight)));
            if (next.Child is StackPanel stack) stack.Children.OfType<RichTextBox>().FirstOrDefault()?.Focus();
        }
        card.Tag = row.Key;
        toggle.ToolTip = "Open " + row.Section;
        toggle.Click += (_, _) =>
        {
            if (row.Sender is not { } sender) return;
            Close();
            _ = ForwardedApps.Open(sender, row.Title);
        };

        if (expanded)
        {
            var doc = new FlowDocument { PagePadding = new Thickness(0), FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI Emoji, Segoe UI"),
                FontSize = 14, Foreground = Brushes.Gainsboro, LineHeight = 21 };
            var heading = new Paragraph { FontWeight = FontWeights.SemiBold, FontSize = 15,
                Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 4) };
            NotificationText.Populate(heading.Inlines, row.Title);
            doc.Blocks.Add(heading);
            if (row.Detail.Length > 0)
            {
                var body = new Paragraph { Margin = new Thickness(0) };
                NotificationText.Populate(body.Inlines, row.Detail);
                doc.Blocks.Add(body);
            }
            var box = new RichTextBox(doc) { IsReadOnly = true, IsDocumentEnabled = true, IsUndoEnabled = false,
                Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(0),
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Margin = new Thickness(0, 8, 4, 0), SelectionBrush = Brushes.SlateGray };
            AutomationProperties.SetName(box, "Notification message");
            layout.Children.Add(box);
            var collapse = new Button { Content = "Collapse", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0,4,0,0) };
            collapse.Click += (_, _) => Expand();
            layout.Children.Add(collapse);
        }
        else
        {
            var preview = new StackPanel();
            var bodyButton = new Button { Content = preview, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Cursor = Cursors.IBeam, Padding = new Thickness(6, 3, 6, 5), Margin = new Thickness(0, 4, 0, 0) };
            AutomationProperties.SetName(bodyButton, "Select text from " + row.Title);
            bodyButton.Click += (_, _) => Expand();
            layout.Children.Add(bodyButton);
            void Preview(string value, bool heading)
            {
                var line = new TextBlock { TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis,
                    Margin = new Thickness(0, heading ? 7 : 3, 5, 0), LineHeight = 20, MaxHeight = heading ? 40 : 60,
                    Foreground = heading ? Brushes.White : Brushes.Gainsboro, FontSize = heading ? 15 : 13.5,
                    FontWeight = heading ? FontWeights.SemiBold : FontWeights.Normal };
                NotificationArt.Preview(line, value);
                preview.Children.Add(line);
            }
            if (row.Title != row.Section || row.Detail.Length == 0) Preview(row.Title, true);
            if (row.Detail.Length > 0) Preview(row.Detail, false);
        }
        if (NotificationText.Code(row.Title + "\n" + row.Detail) is string code)
            layout.Children.Add(NotificationText.CopyButton(code));
        return card;
    }
}

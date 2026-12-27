// Publisher: Abhiraj Singh
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using GraphiteLauncher.Artwork;
using GraphiteLauncher.Bands;
using GraphiteLauncher.Models;
using GraphiteLauncher.Services;

namespace GraphiteLauncher.Editor;

internal sealed partial class DesktopTile
{
    private static Button ActionButton(object label, string hint, Action click)
    {
        var button = new Button { Content = label, ToolTip = hint, Margin = new Thickness(3),
            Background = new SolidColorBrush(Color.FromArgb(28, 255, 255, 255)), Foreground = Brushes.White,
            BorderThickness = new Thickness(0), FontSize = 15, Padding = new Thickness(6, 4, 6, 4) };
        System.Windows.Automation.AutomationProperties.SetName(button, hint);
        button.Click += (_, _) =>
        {
            try { click(); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Graphite Launcher"); }
        };
        return button;
    }

    internal UIElement Player(MediaBand media, bool visualize)
    {
        var panel = new StackPanel();
        var title = new TextBlock { FontSize = 16, FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.Wrap, Height = 46 };
        panel.Children.Add(title);
        var meter = new ProgressBar { Minimum = 0, Maximum = 1, Height = 5, Margin = new Thickness(3, 7, 3, 9),
            Background = Brushes.DimGray, Foreground = Brushes.White, BorderThickness = new Thickness(0),
            Visibility = visualize ? Visibility.Visible : Visibility.Hidden };
        panel.Children.Add(meter);
        var transport = new UniformGrid { Columns = 3, Height = 44 };
        var toggle = ActionButton("▶", "Play or pause", media.TogglePlayback);
        transport.Children.Add(ActionButton("⏮", "Previous", () => BandCommand.Press(0xB1)));
        transport.Children.Add(toggle);
        transport.Children.Add(ActionButton("⏭", "Next", () => BandCommand.Press(0xB0)));
        panel.Children.Add(transport);
        void Refresh()
        {
            var playing = media.Playing;
            if (title.Text != media.NowPlaying) title.ToolTip = title.Text = media.NowPlaying;
            toggle.Content = playing ? "Ⅱ" : "▶";
            bool active = playing && visualize && SystemParameters.ClientAreaAnimation;
            if (active)
            {
                try { meter.Value = _meter.ReadPeak(); }
                catch (Exception) { active = false; _meter.Dispose(); meter.Value = 0; }
            }
            else { meter.Value = 0; _meter.Dispose(); }
            var interval = TimeSpan.FromMilliseconds(active ? 80 : 600);
            if (_tick.Interval != interval) _tick.Interval = interval;
        }
        Refresh();
        _tick.Tick += (_, _) => Refresh();
        _tick.Start();
        return panel;
    }

    internal UIElement Game()
    {
        var board = new UniformGrid { Rows = 2, Columns = 4 };
        var grid = new DockPanel();
        var score = new TextBlock { Foreground = Brushes.LightGray, VerticalAlignment = VerticalAlignment.Center };
        var footer = new DockPanel();
        DockPanel.SetDock(footer, Dock.Bottom);
        grid.Children.Add(footer);
        grid.Children.Add(board);
        string[] symbols = ["●", "◆", "▲", "★", "●", "◆", "▲", "★"];
        Button? first = null, second = null;
        int turns = 0, pairs = 0;
        void Reset()
        {
            _tick.Stop();
            first = second = null;
            turns = pairs = 0;
            score.Text = "Match four pairs";
            Random.Shared.Shuffle(symbols);
            board.Children.Clear();
            foreach (string symbol in symbols)
            {
                Button? card = null;
                card = ActionButton("?", "Reveal card", () =>
                {
                    if (card == null || card == first || second != null || !card.IsHitTestVisible) return;
                    card.Content = symbol;
                    if (first == null) { first = card; return; }
                    turns++;
                    if ((string)first.Content == symbol)
                    {
                        first.IsHitTestVisible = card.IsHitTestVisible = false;
                        first.Focusable = card.Focusable = false;
                        first = null;
                        pairs++;
                    }
                    else { second = card; _tick.Start(); }
                    score.Text = pairs == 4 ? $"Solved in {turns} turns" : $"{pairs} / 4 pairs · {turns} turns";
                });
                board.Children.Add(card);
            }
        }
        _tick.Interval = TimeSpan.FromMilliseconds(650);
        _tick.Tick += (_, _) =>
        {
            _tick.Stop();
            if (first != null && second != null) first.Content = second.Content = "?";
            first = second = null;
        };
        var reset = ActionButton("↻", "New game", Reset);
        DockPanel.SetDock(reset, Dock.Right);
        footer.Children.Add(reset);
        footer.Children.Add(score);
        Reset();
        return grid;
    }

    internal static UIElement Apps(ConfigurationStore store, IEnumerable<LauncherEntry> entries)
    {
        var panel = new WrapPanel();
        foreach (var entry in entries)
        {
            var command = new LaunchApplicationCommand(entry, store);
            var label = new StackPanel();
            try
            {
                var image = entry.IconPath.StartsWith("graphite:", StringComparison.Ordinal)
                    ? GraphiteIcons.Image(entry.IconPath[9..])
                    : new System.Windows.Media.Imaging.BitmapImage(new Uri(System.IO.Path.GetFullPath(
                        Environment.ExpandEnvironmentVariables(entry.IconPath), AppContext.BaseDirectory)));
                label.Children.Add(new Image { Source = image, Width = 20, Height = 20 });
            }
            catch (Exception) { }
            label.Children.Add(new TextBlock { Text = entry.Name, TextTrimming = TextTrimming.CharacterEllipsis,
                TextAlignment = TextAlignment.Center, FontSize = 11, Width = 63 });
            var button = ActionButton(label, entry.Name, () => command.Invoke());
            button.Width = 70;
            button.Height = 51;
            button.Padding = new Thickness(0);
            panel.Children.Add(button);
        }
        if (panel.Children.Count == 0) return new TextBlock { Text = "Choose shortcuts in Widgets.", TextWrapping = TextWrapping.Wrap };
        return new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
    }
}

// Publisher: Abhiraj Singh
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using GraphiteLauncher.Services;
using GraphiteLauncher.Artwork;

namespace GraphiteLauncher.Editor;

internal sealed class BatterySummaryView : StackPanel
{
    internal BatterySummaryView(BatterySnapshot battery)
    {
        Margin = new Thickness(13, 12, 13, 10);
        var top = new Grid { Margin = new Thickness(0, 6, 0, 16) };
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });
        top.ColumnDefinitions.Add(new ColumnDefinition());
        var gauge = new Canvas { Width = 192, Height = 112 };
        gauge.Children.Add(Arc(0, 100, 82, 13, "#28FFFFFF"));
        if (battery.Percent is int level)
        {
            if (level > 0) gauge.Children.Add(Arc(0, level, 82, 13,
                level <= 15 ? "#FC888E" : level <= 30 ? "#F2C26F" : "#83DEA2"));
            gauge.Children.Add(Arc(0, 15, 70, 2.6, "#F6878F"));
            gauge.Children.Add(Arc(16, 30, 70, 2.6, "#EFC66A"));
            gauge.Children.Add(Arc(31, 100, 70, 2.6, "#74C991"));
            var start = Polar(level, 67);
            var end = Polar(level, 92);
            gauge.Children.Add(new Line { X1 = start.X, Y1 = start.Y, X2 = end.X, Y2 = end.Y,
                Stroke = Brushes.White, StrokeThickness = 2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
        }
        var number = new TextBlock { Text = battery.Percent is int percent ? $"{percent}%" : "—", FontSize = 28,
            FontWeight = FontWeights.SemiBold, Width = 192, TextAlignment = TextAlignment.Center };
        Canvas.SetTop(number, 54); gauge.Children.Add(number);
        var caption = new TextBlock { Text = "Charge", FontSize = 12, Foreground = Brushes.LightGray, Width = 192, TextAlignment = TextAlignment.Center };
        Canvas.SetTop(caption, 87); gauge.Children.Add(caption);
        top.Children.Add(new Viewbox { Child = gauge, MaxHeight = 134 });
        var state = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0) };
        var chip = new StackPanel { Orientation = Orientation.Horizontal };
        chip.Children.Add(new Image { Width = 17, Height = 17, Margin = new Thickness(0, 0, 7, 0),
            Source = GraphiteIcons.Image(GraphiteIcons.BatteryGlyph(battery.Percent, battery.Plugged)) });
        chip.Children.Add(new TextBlock { Text = battery.Status, FontSize = 13, FontWeight = FontWeights.Medium });
        state.Children.Add(new Border { Child = chip, CornerRadius = new CornerRadius(14), HorizontalAlignment = HorizontalAlignment.Left,
            Background = Tone("#18FFFFFF"), Padding = new Thickness(10, 5, 10, 5) });
        state.Children.Add(new TextBlock { Text = "Time remaining", FontSize = 12, Foreground = Brushes.LightGray, Margin = new Thickness(0, 12, 0, 3) });
        state.Children.Add(new TextBlock { Text = battery.Remaining, FontSize = 18, FontWeight = FontWeights.Medium, TextWrapping = TextWrapping.Wrap });
        Grid.SetColumn(state, 1); top.Children.Add(state); Children.Add(top);
        var metrics = new Grid();
        metrics.ColumnDefinitions.Add(new ColumnDefinition()); metrics.ColumnDefinitions.Add(new ColumnDefinition());
        var health = Metric("Battery health", battery.Health is int h ? $"{h}%" : "Unavailable");
        health.Margin = new Thickness(0, 0, 5, 0); metrics.Children.Add(health);
        var capacity = Metric("Full charge capacity", BatterySnapshot.Capacity(battery.FullCapacity));
        capacity.Margin = new Thickness(5, 0, 0, 0); Grid.SetColumn(capacity, 1); metrics.Children.Add(capacity);
        Children.Add(metrics);
        if (battery.Percent != null)
        {
            var row = new DockPanel { Margin = new Thickness(2, 12, 2, 0) };
            var saver = new CheckBox { IsChecked = battery.Saver == true, VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "Use Windows Quick Settings to change Energy saver" };
            saver.SetResourceReference(StyleProperty, "QuietToggleStyle");
            System.Windows.Automation.AutomationProperties.SetName(saver, "Energy saver");
            saver.Click += async (_, _) =>
            {
                var enable = saver.IsChecked == true;
                saver.IsEnabled = false;
                try
                {
                    if (await System.Threading.Tasks.Task.Run(() => EnergySaverShortcut.Set(enable))) return;
                }
                catch (Exception) { }
                finally { saver.IsEnabled = true; }
                saver.IsChecked = battery.Saver == true;
                try { Bands.BandCommand.Open("ms-settings:batterysaver"); }
                catch (Exception ex) { MessageBox.Show(ex.Message, "Energy saver"); }
            };
            DockPanel.SetDock(saver, Dock.Right);
            row.Children.Add(saver);
            row.Children.Add(new TextBlock { Text = "Energy saver", VerticalAlignment = VerticalAlignment.Center });
            Children.Add(row);
        }
        if (battery.DesignCapacity is >= 0 || battery.RemainingCapacity is >= 0)
            Children.Add(new TextBlock { Text = $"Design: {BatterySnapshot.Capacity(battery.DesignCapacity)}   ·   Remaining: {BatterySnapshot.Capacity(battery.RemainingCapacity)}",
                Margin = new Thickness(2, 13, 0, 0), Foreground = Brushes.LightGray, FontSize = 12, TextWrapping = TextWrapping.Wrap });
    }

    private static Border Metric(string label, string value)
    {
        var content = new StackPanel();
        content.Children.Add(new TextBlock { Text = label, FontSize = 12, Foreground = Brushes.LightGray });
        content.Children.Add(new TextBlock { Text = value, FontSize = 22, FontWeight = FontWeights.Medium, Margin = new Thickness(0, 5, 0, 0), TextWrapping = TextWrapping.Wrap });
        return new Border { Padding = new Thickness(12), CornerRadius = new CornerRadius(15), Background = Tone("#12FFFFFF"), Child = content };
    }

    private static SolidColorBrush Tone(string hex) => new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));

    private static Point Polar(int percent, double radius)
    {
        double angle = Math.PI * (1 - percent / 100d);
        return new Point(96 + radius * Math.Cos(angle), 100 - radius * Math.Sin(angle));
    }

    private static Path Arc(int start, int end, double radius, double width, string color)
    {
        var figure = new PathFigure { StartPoint = Polar(start, radius) };
        figure.Segments.Add(new ArcSegment(Polar(end, radius), new Size(radius, radius), 0, false, SweepDirection.Clockwise, true));
        return new Path { Data = new PathGeometry([figure]), Stroke = Tone(color), StrokeThickness = width,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
    }
}

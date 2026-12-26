using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using GraphiteLauncher.Services;

namespace GraphiteLauncher.Editor;

internal sealed class BatterySummaryView : StackPanel
{
    internal BatterySummaryView(BatterySnapshot battery)
    {
        Margin = new Thickness(16, 12, 16, 16);
        var top = new Grid { Margin = new Thickness(0, 6, 0, 16) };
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(200) });
        top.ColumnDefinitions.Add(new ColumnDefinition());
        var gauge = new Canvas { Width = 192, Height = 112, HorizontalAlignment = HorizontalAlignment.Left };
        gauge.Children.Add(Arc(100, new SolidColorBrush(Color.FromArgb(65, 220, 220, 220))));
        if (battery.Percent is > 0 and <= 100)
            gauge.Children.Add(Arc(battery.Percent.Value, new SolidColorBrush(battery.Percent <= 20
                ? Color.FromRgb(225, 172, 85) : Color.FromRgb(113, 204, 143))));
        var number = new TextBlock { Text = battery.Percent is int percent ? $"{percent}%" : "—", FontSize = 32,
            FontWeight = FontWeights.SemiBold, Width = 192, TextAlignment = TextAlignment.Center };
        Canvas.SetTop(number, 48); gauge.Children.Add(number);
        var caption = new TextBlock { Text = "Charge", FontSize = 12, Foreground = Brushes.LightGray, Width = 192, TextAlignment = TextAlignment.Center };
        Canvas.SetTop(caption, 87); gauge.Children.Add(caption);
        top.Children.Add(gauge);
        var state = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0) };
        state.Children.Add(new TextBlock { Text = battery.Status, FontSize = 16, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
        state.Children.Add(new TextBlock { Text = "Time remaining", FontSize = 12, Foreground = Brushes.LightGray, Margin = new Thickness(0, 12, 0, 3) });
        state.Children.Add(new TextBlock { Text = battery.Remaining, FontSize = 17, TextWrapping = TextWrapping.Wrap });
        Grid.SetColumn(state, 1); top.Children.Add(state); Children.Add(top);
        var metrics = new Grid();
        metrics.ColumnDefinitions.Add(new ColumnDefinition()); metrics.ColumnDefinitions.Add(new ColumnDefinition());
        var health = Metric("Battery health", battery.Health is int h ? $"{h}%" : "Unavailable");
        health.Margin = new Thickness(0, 0, 5, 0); metrics.Children.Add(health);
        var capacity = Metric("Full charge capacity", BatterySnapshot.Capacity(battery.FullCapacity));
        capacity.Margin = new Thickness(5, 0, 0, 0); Grid.SetColumn(capacity, 1); metrics.Children.Add(capacity);
        Children.Add(metrics);
        if (battery.DesignCapacity is >= 0 || battery.RemainingCapacity is >= 0)
            Children.Add(new TextBlock { Text = $"Design: {BatterySnapshot.Capacity(battery.DesignCapacity)}   ·   Remaining: {BatterySnapshot.Capacity(battery.RemainingCapacity)}",
                Margin = new Thickness(2, 13, 0, 0), Foreground = Brushes.LightGray, FontSize = 12, TextWrapping = TextWrapping.Wrap });
    }

    private static Border Metric(string label, string value)
    {
        var content = new StackPanel();
        content.Children.Add(new TextBlock { Text = label, FontSize = 12, Foreground = Brushes.LightGray });
        content.Children.Add(new TextBlock { Text = value, FontSize = 21, FontWeight = FontWeights.Medium, Margin = new Thickness(0, 5, 0, 0), TextWrapping = TextWrapping.Wrap });
        return new Border { Padding = new Thickness(12), CornerRadius = new CornerRadius(9), Background = new SolidColorBrush(Color.FromArgb(22, 255, 255, 255)), Child = content };
    }

    private static Path Arc(int percent, Brush color)
    {
        double angle = Math.PI * (1 - percent / 100d);
        var figure = new PathFigure { StartPoint = new Point(14, 100) };
        figure.Segments.Add(new ArcSegment(new Point(96 + 82 * Math.Cos(angle), 100 - 82 * Math.Sin(angle)),
            new Size(82, 82), 0, false, SweepDirection.Clockwise, true));
        return new Path { Data = new PathGeometry(new[] { figure }), Stroke = color, StrokeThickness = 10,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
    }
}

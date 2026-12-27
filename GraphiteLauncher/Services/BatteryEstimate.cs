// Publisher: Abhiraj Singh
using System;

namespace GraphiteLauncher.Services;

internal static class BatteryEstimate
{
    private static readonly object Gate = new();
    private static (long Start, int Percent, int? Capacity)? _sample;

    internal static string Format(bool plugged, TimeSpan system, int? capacity, int? rate, int percent, long now)
    {
        lock (Gate)
        {
            if (plugged) { _sample = null; return "Not discharging"; }
            if (_sample is not { } first || now < first.Start || now - first.Start > 3600000 ||
                percent > first.Percent || capacity > first.Capacity)
                _sample = (now, percent, capacity);
            var start = _sample.Value;
            if (system.TotalMinutes is > 0 and < 10080)
                return $"{(int)system.TotalHours}h {system.Minutes:00}m";
            double hours = 0;
            if (capacity > 0 && rate < 0 && rate != int.MinValue)
                hours = capacity.Value / -(double)rate.Value;
            if (hours is <= 0 or >= 168)
            {
                var elapsed = (now - start.Start) / 3600000d;
                if (elapsed >= 1d / 60 && start.Capacity > capacity && capacity > 0)
                    hours = elapsed * capacity.Value / (start.Capacity.Value - capacity.Value);
                else if (elapsed >= 1d / 60 && start.Percent > percent)
                    hours = elapsed * percent / (start.Percent - percent);
                else return "No rate data";
            }
            if (hours is <= 0 or >= 168) return "Unavailable";
            int minutes = Math.Max(1, (int)Math.Round(hours * 60));
            return $"≈ {minutes / 60}h {minutes % 60:00}m";
        }
    }
}

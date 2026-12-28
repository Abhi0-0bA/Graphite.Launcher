// Publisher: Abhiraj Singh
using System;
using System.Globalization;
using Windows.Devices.Power;
using Windows.System.Power;

namespace GraphiteLauncher.Services;

internal sealed record BatterySnapshot(int? Percent, string Status, string Remaining, int? Health, int? FullCapacity, int? DesignCapacity, int? RemainingCapacity, bool? Saver = null, bool Plugged = false)
{
    internal static int? HealthPercent(int? full, int? design) => full >= 0 && design > 0
        ? (int)Math.Round(full.Value * 100d / design.Value) : null;

    internal static string Capacity(int? mWh) => mWh is >= 0
        ? (mWh.Value / 1000d).ToString("0.0", CultureInfo.CurrentCulture) + " Wh" : "Unavailable";

    internal static BatterySnapshot Read()
    {
        var status = PowerManager.BatteryStatus;
        if (status == BatteryStatus.NotPresent) return new(null, "AC power", "No battery detected", null, null, null, null);
        int percent = Math.Clamp(PowerManager.RemainingChargePercent, 0, 100);
        bool plugged = PowerManager.PowerSupplyStatus != PowerSupplyStatus.NotPresent;
        string state = status == BatteryStatus.Charging ? "Charging" : plugged ? "Plugged in" : "On battery";
        TimeSpan remaining = default;
        try { remaining = PowerManager.RemainingDischargeTime; } catch (Exception) { }
        int? full = null, design = null, capacity = null, rate = null;
        try
        {
            var report = Battery.AggregateBattery.GetReport();
            rate = report.ChargeRateInMilliwatts;
            full = report.FullChargeCapacityInMilliwattHours;
            design = report.DesignCapacityInMilliwattHours;
            capacity = report.RemainingCapacityInMilliwattHours;
        }
        catch (Exception) { /* Hardware may not publish detailed capacity data. */ }
        var time = BatteryEstimate.Format(plugged, remaining, capacity, rate, percent, Environment.TickCount64);
        bool? saver = null;
        try { saver = PowerManager.EnergySaverStatus == EnergySaverStatus.On; } catch (Exception) { }
        return new(percent, state, time, HealthPercent(full, design), full, design, capacity, saver, plugged || status == BatteryStatus.Charging);
    }
}

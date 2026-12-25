using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CommandPalette.Extensions.Toolkit;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;
using Windows.Networking.Connectivity;
using Windows.System.Power;
using static GraphiteLauncher.Bands.BandCommand;

namespace GraphiteLauncher.Bands;

internal sealed partial class SystemBand : IDisposable
{
    private static readonly string[] ContainerProperties = ["System.Devices.Aep.ContainerId"];
    private static readonly string[] BatteryProperties = ["{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2"];
    private readonly ListItem _wifi = Button("system.wifi", "Wi-Fi", "\uE701", () => Open("ms-settings:network-wifi"));
    private readonly ListItem _bluetooth = Button("system.bluetooth", "Bluetooth", "\uE702", () => Open("ms-settings:bluetooth"));
    private readonly ListItem _devices = Button("system.devices", "Connected device batteries", "\uE7F4", () => { });
    private readonly ListItem _battery = Button("system.battery", "Battery usage", "\uE83F", () => Open("ms-settings:batterysaver-usagedetails"));
    private readonly ListItem _clock = Button("system.clock", "Date and time", "\uE823", () => Open("ms-settings:dateandtime"));
    private readonly Timer _timer;
    private int _busy;
    private long _nextDevices;
    internal WrappedDockItem Band { get; }

    internal SystemBand()
    {
        ((BandCommand)_devices.Command!).Message = () => _devices.Subtitle;
        Band = new WrappedDockItem([
            _wifi, _bluetooth, _devices, _battery, _clock,
            Button("system.notifications", "Notification center", "\uEA8F", () => Press(0x4E, windows: true))
        ], "org.graphite.launcher.system", "Graphite Launcher: System info")
        { Icon = new IconInfo("\uE9D9") };
        _clock.Title = DateTime.Now.ToString("t", CultureInfo.CurrentCulture);
        _timer = new Timer(_ => Update(), null, 0, 5000);
    }

    private void Update()
    {
        try
        {
            _clock.Title = DateTime.Now.ToString("t", CultureInfo.CurrentCulture);
            var percent = PowerManager.RemainingChargePercent;
            _battery.Title = PowerManager.BatteryStatus == BatteryStatus.NotPresent ? "AC" : $"{percent}%";
            _battery.Subtitle = PowerManager.BatteryStatus.ToString();
        }
        catch (Exception) { _battery.Title = "—"; }
        try
        {
            var profile = NetworkInformation.GetInternetConnectionProfile();
            _wifi.Subtitle = profile?.IsWlanConnectionProfile == true ? "Wi-Fi connected" : "Wi-Fi settings";
        }
        catch (Exception) { _wifi.Subtitle = "Wi-Fi settings"; }
        if (Environment.TickCount64 >= Interlocked.Read(ref _nextDevices) &&
            Interlocked.Exchange(ref _busy, 1) == 0) _ = RefreshDevicesAsync();
    }

    private async Task RefreshDevicesAsync()
    {
        try
        {
            var connected = new Dictionary<Guid, string>();
            foreach (var selector in new[] {
                BluetoothDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected),
                BluetoothLEDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected) })
            {
                var devices = await DeviceInformation.FindAllAsync(selector,
                    ContainerProperties, DeviceInformationKind.AssociationEndpoint);
                foreach (var item in devices)
                    if (item.Properties.TryGetValue("System.Devices.Aep.ContainerId", out var value) &&
                        value is Guid id && id != Guid.Empty) connected[id] = item.Name;
            }
            var lines = new List<string>();
            var levels = new List<string>();
            var battery = BatteryProperties[0];
            foreach (var pair in connected)
            {
                var devices = await DeviceInformation.FindAllAsync(
                    $"System.Devices.ContainerId:=\"{pair.Key:B}\"",
                    BatteryProperties, DeviceInformationKind.Device);
                var level = devices.Select(d => d.Properties.TryGetValue(battery, out var v) ? v : null)
                    .OfType<byte>().Where(v => v <= 100).Select(v => $"{v}%").FirstOrDefault();
                lines.Add($"{pair.Value} · {level ?? "battery unavailable"}");
                if (level is not null) levels.Add(level);
            }
            _bluetooth.Subtitle = $"Bluetooth · {connected.Count} connected";
            _devices.Title = levels.Count == 0 ? " " : string.Join(" · ", levels.Take(3));
            _devices.Subtitle = lines.Count == 0 ? "No connected Bluetooth devices" : string.Join("\n", lines);
        }
        catch (Exception) { _devices.Title = " "; _devices.Subtitle = "Bluetooth battery data unavailable"; }
        finally
        {
            Interlocked.Exchange(ref _nextDevices, Environment.TickCount64 + 60000);
            Volatile.Write(ref _busy, 0);
        }
    }

    public void Dispose() => _timer.Dispose();
}

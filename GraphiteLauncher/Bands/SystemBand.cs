// Publisher: Abhiraj Singh
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using GraphiteLauncher.Artwork;
using GraphiteLauncher.Editor;
using GraphiteLauncher.Services;
using Microsoft.CommandPalette.Extensions.Toolkit;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;
using Windows.Networking.Connectivity;
using Windows.System.Power;
using static GraphiteLauncher.Bands.BandCommand;

namespace GraphiteLauncher.Bands;

internal sealed partial class SystemBand : IDisposable
{
    private static readonly string[] ContainerProperties = ["System.Devices.Aep.ContainerId", "System.Devices.Aep.Category"];
    private static readonly string[] BatteryProperties = ["{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2"];
    private readonly ListItem _wifi = Button("system.wifi", "Wi-Fi networks", "wifi", () => QuickPanelWindow.Open(PanelKind.Wifi));
    private readonly ListItem _bluetooth = Button("system.bluetooth", "Bluetooth devices", "bluetooth", () => QuickPanelWindow.Open(PanelKind.Bluetooth));
    private readonly ListItem _devices = Button("system.devices", "Connected device batteries", "bluetooth", () => { });
    private readonly ListItem _battery = Button("system.battery", "Battery usage", "battery", () => QuickPanelWindow.Open(PanelKind.Battery));
    private readonly ListItem _clock = Button("system.clock", "Date and time", "clock", () => QuickPanelWindow.Open(PanelKind.Clock), DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture));
    private readonly ListItem _notifications = Button("system.notifications", "Notification center", "bell", () => QuickPanelWindow.Open(PanelKind.Notifications));
    private readonly ListItem _tray;
    private readonly TaskbarHiderService _hider = new();
    private bool _liveTrayEnabled;
    private readonly BandLayout _layout;
    private readonly Timer _timer;
    private int _busy;
    private int _minute = -1;
    private int _updating;
    private int _systemDirty = 1;
    private volatile bool _disposed;
    private long _nextSystem;
    private long _nextDevices;
    private volatile bool _showDevices;
    private string _deviceSignature = "";
    internal WrappedDockItem Band { get; }
    internal ListItem DeviceDetails => _devices;

    internal SystemBand()
    {
        _tray = Button("system.tray", "System tray", "tray", () =>
            TrayMenu.Open(Volatile.Read(ref _liveTrayEnabled), _hider));
        ((BandCommand)_devices.Command!).Message = () => _devices.Subtitle;
        Band = new WrappedDockItem([_tray, _wifi, _bluetooth, _battery, _clock, _notifications],
            "org.graphite.launcher.system", "Graphite Launcher: System Band")
        { Icon = GraphiteIcons.For("graphite:clock") };
        _layout = new BandLayout(Band, "system");
        _timer = new Timer(_ => Update(), null, 400, 3000);
        try { PowerManager.RemainingChargePercentChanged += OnPowerChanged; } catch (Exception) { }
        try { PowerManager.BatteryStatusChanged += OnPowerChanged; } catch (Exception) { }
        try { NetworkInformation.NetworkStatusChanged += OnNetworkChanged; } catch (Exception) { }
    }

    internal void Configure(ConfigurationStore store)
    {
        Volatile.Write(ref _liveTrayEnabled, store.LiveTrayEnabled);
        FlyoutAppearance.Apply(store.Appearance);
        if (!store.LiveTrayEnabled) _ = Desktop.Dispatcher.InvokeAsync(TrayWindow.StopPersistent);
        _hider.SetEnabled(store.HideTaskbar);
        _showDevices = store.SystemInfo.Any(item => item.Target == "system.devices");
        _layout.Apply(store.SystemInfo, store, target => target switch
        {
            "system.wifi" => _wifi, "system.bluetooth" => _bluetooth, "system.devices" => _devices,
            "system.battery" => _battery, "system.clock" => _clock, "system.notifications" => _notifications,
            "system.tray" => _tray, _ => throw new ArgumentException(target),
        });
    }

    private void OnPowerChanged(object? sender, object args) => Interlocked.Exchange(ref _systemDirty, 1);
    private void OnNetworkChanged(object sender) => Interlocked.Exchange(ref _systemDirty, 1);

    private static void Subtitle(ListItem item, string value)
    {
        if (item.Subtitle != value) item.Subtitle = value;
    }

    private void Update()
    {
        if (_disposed || Interlocked.Exchange(ref _updating, 1) != 0) return;
        try { UpdateCore(); }
        finally { Volatile.Write(ref _updating, 0); }
    }

    private void UpdateCore()
    {
        try
        {
            var now = DateTime.Now;
            var minute = now.Hour * 60 + now.Minute;
            if (minute != _minute)
            {
                _layout.Value(_clock, now.ToString("HH:mm", CultureInfo.InvariantCulture));
                _clock.Subtitle = now.ToString("f", CultureInfo.CurrentCulture);
                _minute = minute;
            }
        }
        catch (Exception) { }
        if (Interlocked.Exchange(ref _systemDirty, 0) != 0 || Environment.TickCount64 >= _nextSystem)
        {
            _nextSystem = Environment.TickCount64 + 15000;
            try
            {
                var percent = PowerManager.RemainingChargePercent;
                var batteryStatus = PowerManager.BatteryStatus;
                // Keep a baseline for hardware without a discharge-rate sensor.
                if (batteryStatus == BatteryStatus.Discharging)
                    BatteryEstimate.Format(false, default, null, null, percent, Environment.TickCount64);
                else BatteryEstimate.Format(true, default, null, null, percent, Environment.TickCount64);
                _layout.Battery(_battery, batteryStatus == BatteryStatus.NotPresent ? null : percent);
                _layout.Value(_battery, batteryStatus == BatteryStatus.NotPresent ? "AC" : $"{percent}%");
                Subtitle(_battery, batteryStatus.ToString());
            }
            catch (Exception) { _layout.Value(_battery, "—"); }
            try
            {
                var profile = NetworkInformation.GetInternetConnectionProfile();
                Subtitle(_wifi, profile?.IsWlanConnectionProfile == true ? "Wi-Fi connected" : "Available networks");
            }
            catch (Exception) { Subtitle(_wifi, "Available networks"); }
        }
        if (_showDevices && !_disposed && Environment.TickCount64 >= Interlocked.Read(ref _nextDevices) &&
            Interlocked.Exchange(ref _busy, 1) == 0) _ = RefreshDevicesAsync();
    }

    private async Task RefreshDevicesAsync()
    {
        try
        {
            var connected = new SortedDictionary<Guid, (string Name, string Category)>();
            foreach (var selector in new[] {
                BluetoothDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected),
                BluetoothLEDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected) })
            {
                var devices = await DeviceInformation.FindAllAsync(selector,
                    ContainerProperties, DeviceInformationKind.AssociationEndpoint);
                foreach (var item in devices)
                {
                    if (!item.Properties.TryGetValue(ContainerProperties[0], out var value) ||
                        value is not Guid id || id == Guid.Empty) continue;
                    item.Properties.TryGetValue(ContainerProperties[1], out var category);
                    var labels = category is string[] names ? string.Join(' ', names) : category?.ToString();
                    connected.TryGetValue(id, out var previous);
                    connected[id] = (string.IsNullOrWhiteSpace(item.Name) ? previous.Name ?? "Device" : item.Name,
                        previous.Category + " " + labels);
                }
            }
            var lines = new List<string>();
            var levels = new List<(Guid Id, string Name, string Glyph, byte Level)>();
            foreach (var (id, info) in connected)
            {
                var nodes = await DeviceInformation.FindAllAsync(
                    $"System.Devices.ContainerId:=\"{id:B}\"",
                    BatteryProperties, DeviceInformationKind.Device);
                var percent = nodes.Select(d => d.Properties.TryGetValue(BatteryProperties[0], out var v) ? v : null)
                    .OfType<byte>().Where(v => v <= 100).Select(v => (byte?)v).FirstOrDefault();
                lines.Add($"{info.Name} · {(percent is byte charge ? charge + "%" : "battery unavailable")}");
                if (percent is not byte level) continue;
                var glyph = Indicators.Device(info.Category + " " + info.Name);
                if (glyph == "bluetooth") glyph = Indicators.Device(string.Join(" ", nodes.Select(x => x.Name)));
                levels.Add((id, info.Name, glyph, level));
            }
            if (_disposed) return;
            _bluetooth.Subtitle = $"Bluetooth · {connected.Count} connected";
            Subtitle(_devices, lines.Count == 0 ? "No connected Bluetooth devices" : string.Join("\n", lines));
            var signature = string.Join('|', levels);
            if (_deviceSignature != signature)
            {
                var items = levels.Select(x =>
                {
                    var detail = $"{x.Name} · {x.Level}%";
                    var item = Button("system.device." + x.Id.ToString("N"), detail, x.Glyph, () => { }, $"{x.Level}%");
                    ((BandCommand)item.Command!).Message = () => detail;
                    return item;
                });
                _layout.Devices(items.ToArray());
                _deviceSignature = signature;
            }
        }
        catch (Exception)
        {
            _devices.Subtitle = _bluetooth.Subtitle = "Bluetooth battery data unavailable";
            if (_deviceSignature.Length > 0) _layout.Devices([]);
            _deviceSignature = "";
        }
        finally
        {
            Interlocked.Exchange(ref _nextDevices, Environment.TickCount64 + 30000);
            Volatile.Write(ref _busy, 0);
        }
    }

    internal void SetTaskbar(bool hidden) => _hider.SetEnabled(hidden);

    public void Dispose()
    {
        _disposed = true;
        _timer.Dispose();
        try { PowerManager.RemainingChargePercentChanged -= OnPowerChanged; } catch (Exception) { }
        try { PowerManager.BatteryStatusChanged -= OnPowerChanged; } catch (Exception) { }
        try { NetworkInformation.NetworkStatusChanged -= OnNetworkChanged; } catch (Exception) { }
        _hider.Dispose();
        Desktop.Dispatcher.Invoke(TrayWindow.StopPersistent);
    }
}


// Publisher: Abhiraj Singh
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading.Tasks;
using GraphiteLauncher.Bands;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;
using Windows.Devices.Radios;
using Windows.Devices.WiFi;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;
using Windows.Networking.Connectivity;
using Windows.Security.Credentials;

namespace GraphiteLauncher.Services;

internal enum PanelKind { Audio, Wifi, Bluetooth, Notifications, Mixer, Clock, ClockPicker, Battery }
internal sealed record PanelVolume(int Percent, bool Muted, Action<int> Set, Action Toggle);
internal sealed record PanelRow(string Section, string Title, string Detail, string Glyph, Func<Task<string?>>? Action = null, string Key = "",
    PanelVolume? Volume = null, bool Default = false, PanelKind? Navigate = null, string? ActionLabel = null, BatterySnapshot? Battery = null, System.Windows.Media.ImageSource? Artwork = null, DateTimeOffset? Received = null, Models.RegisteredApp? Sender = null);

internal sealed class QuickPanelData(PanelKind kind, MediaBand? media = null, Func<string, string?>? requestPassword = null)
{
    private bool _scanAllowed;
    private bool _scanAttempted;
    private string? _scanError;
    private WiFiAdapter? _adapter;
    private WiFiAvailableNetwork[] _networks = [];
    internal string SettingsLabel => kind switch
    {
        PanelKind.Wifi => "Wi-Fi Settings", PanelKind.Bluetooth => "Bluetooth Settings",
        PanelKind.Audio => "Sound Settings", PanelKind.Mixer => "Volume Mixer Settings",
        PanelKind.Clock or PanelKind.ClockPicker => "Date & Time Settings",
        PanelKind.Battery => "Battery Settings", _ => "Notification Settings",
    };

    internal string Settings => kind switch
    {
        PanelKind.Audio => "ms-settings:sound", PanelKind.Mixer => "ms-settings:apps-volume", PanelKind.Wifi => "ms-settings:network-wifi",
        PanelKind.Bluetooth => "ms-settings:bluetooth", PanelKind.Clock or PanelKind.ClockPicker => "ms-settings:dateandtime", PanelKind.Battery => "ms-settings:powersleep", _ => "ms-settings:notifications",
    };
    internal string Title => kind switch
    {
        PanelKind.Audio => "Audio devices", PanelKind.Mixer => "Volume mixer", PanelKind.Wifi => "Wi-Fi & network",
        PanelKind.Bluetooth => "Bluetooth", PanelKind.Clock => "World clocks", PanelKind.ClockPicker => "Add a city clock", PanelKind.Battery => "Battery & power", _ => "Notifications",
    };
    internal string Glyph => kind switch
    {
        PanelKind.Audio or PanelKind.Mixer => "volume", PanelKind.Wifi => "wifi", PanelKind.Bluetooth => "bluetooth", PanelKind.Clock or PanelKind.ClockPicker => "clock", PanelKind.Battery => "battery", _ => "bell",
    };
    internal async Task<PanelRow[]> ReadAsync(bool refresh)
    {
        return kind switch
        {
            PanelKind.Audio or PanelKind.Mixer => await Task.Run(Audio),
            PanelKind.Wifi => await Wifi(refresh),
            PanelKind.Bluetooth => await Bluetooth(),
            PanelKind.Clock or PanelKind.ClockPicker => await Task.Run(Clocks),
            PanelKind.Battery => await Task.Run(() => new PanelRow[] { new("Battery", "Battery charge and health", "", "battery", Battery: BatterySnapshot.Read()) }),
            _ => await Notifications(),
        };
    }
    private PanelRow[] Clocks()
    {
        var saved = WorldClocks.Read();
        var rows = new List<PanelRow>();
        if (kind == PanelKind.ClockPicker)
        {
            var choices = WorldClocks.Cities.Select(c => (Section: "Cities", Clock: c))
                .Concat(TimeZoneInfo.GetSystemTimeZones().Select(zone => (Section: "All time zones", Clock: new WorldClock(zone.DisplayName, zone.Id))));
            foreach (var (section, clock) in choices.Where(c => !saved.Any(s => s.Key == c.Clock.Key)))
                rows.Add(new(section, clock.City, clock.ZoneId, "clock", () =>
                { WorldClocks.Add(clock); return Task.FromResult<string?>(null); }, Key: clock.Key, Navigate: PanelKind.Clock));
            return [.. rows];
        }
        var now = DateTimeOffset.Now;
        rows.Add(new("Local time", now.ToString("HH:mm", CultureInfo.InvariantCulture), WorldClocks.FormatDate(now), "clock", Key: "local", Default: true));
        foreach (var clock in saved)
        {
            try
            {
                var time = clock.Time(now);
                rows.Add(new("Saved clocks", clock.City + "  ·  " + time.ToString("HH:mm", CultureInfo.InvariantCulture), WorldClocks.FormatDate(time), "clock",
                    () => { WorldClocks.Remove(clock.Key); return Task.FromResult<string?>(null); }, Key: clock.Key, ActionLabel: "Remove"));
            }
            catch (TimeZoneNotFoundException) { /* Skip unavailable time zone. */ }
        }
        rows.Add(new("Manage clocks", "Add a city clock", "Search cities and time zones", "clock", Navigate: PanelKind.ClockPicker));
        return [.. rows];
    }
    private PanelRow[] Audio()
    {
        var rows = new List<PanelRow>();
        try
        {
            var audio = AudioEndpoint.Read();
            rows.Add(new("Volume", "Master volume", "Default output", "volume", Key: "master",
                Volume: new(audio.Percent, audio.Muted, value => { AudioEndpoint.Read(percent: value); media?.Adjust(); },
                    () => { AudioEndpoint.Read(toggle: true); media?.Adjust(); })));
        }
        catch (Exception) { rows.Add(new("Volume", "No active output", "", "muted")); }
        var endpoints = AudioDevices.Read().OrderBy(x => x.Input).ThenByDescending(x => x.Default).ThenBy(x => x.Name).ToArray();
        foreach (var dev in endpoints)
        {
            PanelVolume? volume = null;
            if (kind == PanelKind.Mixer)
            {
                try
                {
                    var audio = AudioEndpoint.Read(id: dev.Id);
                    volume = new(audio.Percent, audio.Muted, value => { AudioEndpoint.Read(id: dev.Id, percent: value); media?.Adjust(); },
                        () => { AudioEndpoint.Read(id: dev.Id, toggle: true); media?.Adjust(); });
                }
                catch (Exception) { /* Some endpoints do not expose volume controls. */ }
            }
            rows.Add(new(dev.Input ? "Input devices" : "Output devices", dev.Name,
                dev.Default ? "Default device" : (kind == PanelKind.Mixer ? "" : "Set as default for media and calls"), dev.Input ? "mic" : "headphones",
                dev.Default || kind == PanelKind.Mixer ? null : () => Task.Run<string?>(() => { AudioDevices.SetDefault(dev.Id); media?.Adjust(); return (string?)null; }), dev.Id,
                volume, dev.Default));
        }
        if (kind == PanelKind.Mixer)
        {
            var sessions = AudioDevices.Sessions(endpoints, out int unavailable);
            foreach (var app in sessions.OrderBy(x => x.Name).ThenBy(x => x.EndpointName))
                rows.Add(new("Apps", app.Name, app.EndpointName, "volume", Key: app.EndpointId + "|" + app.InstanceId,
                    Volume: new(app.Percent, app.Muted, value => AudioDevices.SetSessionVolume(app.EndpointId, app.InstanceId, value),
                        () => AudioDevices.SetSessionVolume(app.EndpointId, app.InstanceId, toggle: true))));
            if (unavailable > 0) rows.Add(new("Apps", "Some app sessions are unavailable", "Windows restricted access. Use the Windows volume mixer if needed.", "volume"));
            else if (sessions.Length == 0) rows.Add(new("Apps", "No active app audio sessions", "", "volume"));
            rows.Add(new("Tools", "Open Windows volume mixer", "", "volume", () => OpenSettings("ms-settings:apps-volume")));
        }
        else rows.Add(new("Tools", "Open volume mixer", "Individual device and app levels", "volume", Navigate: PanelKind.Mixer));
        rows.Add(new("Tools", "Open sound settings", "", "volume", () => OpenSettings("ms-settings:sound")));
        return [.. rows];
    }
    private static Task<string?> OpenSettings(string uri) { BandCommand.Open(uri); return Task.FromResult<string?>(null); }
    private async Task<PanelRow[]> Wifi(bool refresh)
    {
        var rows = new List<PanelRow>();
        var profile = NetworkInformation.GetConnectionProfiles().FirstOrDefault(p => p.IsWlanConnectionProfile &&
            p.GetNetworkConnectivityLevel() != NetworkConnectivityLevel.None) ?? NetworkInformation.GetInternetConnectionProfile();
        string ssid = "";
        try { ssid = profile?.WlanConnectionProfileDetails?.GetConnectedSsid() ?? ""; }
        catch (Exception) { /* Location privacy may restrict even the active SSID. */ }
        rows.Add(new("Connection", ssid.Length > 0 ? ssid : profile?.ProfileName ?? "Not connected",
            profile?.GetNetworkConnectivityLevel().ToString() ?? "", "wifi"));

        if (!_scanAttempted)
        {
            _scanAttempted = true;
            try { _scanAllowed = await WiFiAdapter.RequestAccessAsync() == WiFiAccessStatus.Allowed; }
            catch (Exception) { _scanAllowed = false; }
        }
        if (_scanAllowed && (refresh || _adapter is null))
        {
            try { await Scan(); _scanError = null; }
            catch (Exception ex) { _networks = []; _scanError = ex.Message; }
        }

        if (!_scanAllowed)
        {
            rows.Add(new("Nearby networks", "Allow Wi-Fi scan", "Windows requires Wi-Fi and location permission", "wifi", async () =>
            {
                _scanAllowed = await WiFiAdapter.RequestAccessAsync() == WiFiAccessStatus.Allowed;
                if (!_scanAllowed) return "Wi-Fi access denied. Enable location access for Graphite in Windows privacy settings.";
                try { await Scan(); _scanError = null; }
                catch (Exception ex) { _scanError = ex.Message; return "Wi-Fi scan failed. Check Windows location access or refresh."; }
                return (string?)null;
            }));
            rows.Add(new("Nearby networks", "Open location settings", "", "wifi", () => OpenSettings("ms-settings:privacy-location")));
        }
        else
        {
            if (ssid.Length > 0 && !_networks.Any(n => n.Ssid == ssid) && _adapter is not null)
                rows.Add(new("Nearby networks", ssid, "Connected · Click to disconnect", "wifi",
                    () => { _adapter.Disconnect(); return Task.FromResult<string?>(null); }, Key: ssid, Default: true));
            if (_scanError is not null) rows.Add(new("Nearby networks", "Wi-Fi scan unavailable", "Check location access, then refresh", "wifi",
                () => OpenSettings("ms-settings:privacy-location")));
            else if (_networks.Length == 0) rows.Add(new("Nearby networks", "No networks found", "Refresh to scan again", "wifi"));
            foreach (var network in _networks.OrderByDescending(n => n.Ssid == ssid).ThenByDescending(n => n.SignalBars))
            {
                bool connected = network.Ssid == ssid;
                var auth = network.SecuritySettings.NetworkAuthenticationType;
                rows.Add(new("Nearby networks", network.Ssid, connected ? "Connected · Click to disconnect" :
                    $"{network.SignalBars}/5 signal · {auth} · Click to connect",
                    "wifi", async () =>
                    {
                        if (_adapter is null) return "No Wi-Fi adapter.";
                        if (connected) { _adapter.Disconnect(); return (string?)null; }
                        return await Connect(network);
                    }, Key: network.Ssid + "|" + auth, Default: connected));
            }
        }
        try
        {
            var radio = (await Radio.GetRadiosAsync()).FirstOrDefault(r => r.Kind == RadioKind.WiFi);
            if (radio != null) rows.Add(RadioRow(radio, "Wi-Fi"));
        }
        catch (Exception) { /* Network details are still useful if radio access is unavailable. */ }
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces().Where(x => x.OperationalStatus == OperationalStatus.Up &&
            x.NetworkInterfaceType != NetworkInterfaceType.Loopback))
        {
            var ip = nic.GetIPProperties().UnicastAddresses.FirstOrDefault(x => x.Address.AddressFamily == AddressFamily.InterNetwork)?.Address;
            if (ip is not null) rows.Add(new("Active adapters", nic.Name, ip + " · " + Math.Round(nic.Speed / 1e6) + " Mbps", "wifi"));
        }
        return [.. rows];
    }

    private async Task<string?> Connect(WiFiAvailableNetwork network)
    {
        if (_adapter is null) return "No Wi-Fi adapter.";
        var result = await _adapter.ConnectAsync(network, WiFiReconnectionKind.Automatic);
        if (result.ConnectionStatus == WiFiConnectionStatus.Success) return null;
        var auth = network.SecuritySettings.NetworkAuthenticationType.ToString();
        var encryption = network.SecuritySettings.NetworkEncryptionType.ToString();
        bool personal = auth.Contains("Psk", StringComparison.OrdinalIgnoreCase) ||
            auth.Contains("Sae", StringComparison.OrdinalIgnoreCase) ||
            auth.Contains("Shared", StringComparison.OrdinalIgnoreCase) ||
            encryption.Contains("Wep", StringComparison.OrdinalIgnoreCase);
        if (personal && (result.ConnectionStatus == WiFiConnectionStatus.InvalidCredential ||
            result.ConnectionStatus == WiFiConnectionStatus.UnspecifiedFailure))
        {
            var password = requestPassword?.Invoke(network.Ssid);
            if (password is null) return "Connection cancelled.";
            var credential = new PasswordCredential { Password = password };
            result = await _adapter.ConnectAsync(network, WiFiReconnectionKind.Automatic, credential);
            if (result.ConnectionStatus == WiFiConnectionStatus.Success) return null;
            if (result.ConnectionStatus == WiFiConnectionStatus.InvalidCredential) return "Incorrect password. Click the network to retry.";
        }
        return $"Connection not completed ({result.ConnectionStatus}). Use Windows settings for enterprise or unsupported networks.";
    }
    private async Task Scan()
    {
        if (_adapter is null)
        {
            var adapters = await WiFiAdapter.FindAllAdaptersAsync();
            _adapter = adapters.Count > 0 ? adapters[0] : null;
        }
        if (_adapter is null) { _networks = []; return; }
        await _adapter.ScanAsync();
        _networks = _adapter.NetworkReport.AvailableNetworks.Where(n => !string.IsNullOrWhiteSpace(n.Ssid))
            .GroupBy(n => (n.Ssid, n.SecuritySettings.NetworkAuthenticationType)).Select(g => g.OrderByDescending(n => n.SignalBars).First())
            .OrderByDescending(n => n.SignalBars).ThenBy(n => n.Ssid).ToArray();
    }
    private static PanelRow RadioRow(Radio radio, string name) =>
        new("Radio", radio.State == RadioState.On ? "Turn " + name + " off" : "Turn " + name + " on",
            radio.State.ToString(), name == "Wi-Fi" ? "wifi" : "bluetooth", async () =>
            {
                if (await Radio.RequestAccessAsync() != RadioAccessStatus.Allowed) return "Windows denied radio access.";
                var result = await radio.SetStateAsync(radio.State == RadioState.On ? RadioState.Off : RadioState.On);
                return result == RadioAccessStatus.Allowed ? null : "Windows could not change radio state.";
            });
    private static async Task<PanelRow[]> Bluetooth()
    {
        var rows = new List<PanelRow>();
        try
        {
            var radio = (await Radio.GetRadiosAsync()).FirstOrDefault(r => r.Kind == RadioKind.Bluetooth);
            if (radio != null) rows.Add(RadioRow(radio, "Bluetooth"));
        }
        catch (Exception) { /* Paired device enumeration does not require radio access. */ }
        var props = new[] { "System.Devices.Aep.ContainerId", "System.Devices.Aep.IsConnected", "System.Devices.Aep.DeviceAddress" };
        var devices = new Dictionary<string, (string Name, bool Connected, string Type, string? ClassicId, string? LeId, string[] Addresses)>();
        foreach (var (selector, type) in new[] { (BluetoothDevice.GetDeviceSelectorFromPairingState(true), "Classic"),
            (BluetoothLEDevice.GetDeviceSelectorFromPairingState(true), "Low Energy") })
        {
            foreach (var device in await DeviceInformation.FindAllAsync(selector, props, DeviceInformationKind.AssociationEndpoint))
            {
                var key = device.Properties.TryGetValue(props[0], out var container) && container is Guid id && id != Guid.Empty ? id.ToString() : device.Id;
                bool connected = device.Properties.TryGetValue(props[1], out var state) && state is true;
                string? address = device.Properties.TryGetValue(props[2], out var rawAddress) ? rawAddress as string : null;
                string[] addresses = address is null ? [] : [address];
                string? classic = type == "Classic" ? device.Id : null;
                string? le = type == "Low Energy" ? device.Id : null;
                if (devices.TryGetValue(key, out var previous))
                    devices[key] = (previous.Name, previous.Connected || connected, previous.Type + " + " + type,
                        classic ?? previous.ClassicId, le ?? previous.LeId, [.. previous.Addresses, .. addresses]);
                else devices[key] = (device.Name, connected, type, classic, le, addresses);
            }
        }
        foreach (var (key, device) in devices.OrderByDescending(x => x.Value.Connected).ThenBy(x => x.Value.Name))
        {
            string charge = "";
            if (device.Connected && Guid.TryParse(key, out var containerId))
            {
                try
                {
                    const string battery = "{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2";
                    var nodes = await DeviceInformation.FindAllAsync($"System.Devices.ContainerId:=\"{containerId:B}\"", [battery], DeviceInformationKind.Device);
                    var percent = nodes.Select(n => n.Properties.TryGetValue(battery, out var value) ? value : null)
                        .OfType<byte>().Where(v => v <= 100).Select(v => (byte?)v).FirstOrDefault();
                    if (percent is byte level) charge = $" · {level}%";
                }
                catch (Exception) { /* Not every device exposes a Windows battery property. */ }
            }
            rows.Add(new("Paired devices", device.Name, (device.Connected ? "Connected" : "Paired") + " · " + device.Type + charge,
                Indicators.Device(device.Name), () => BluetoothConnections.Toggle(key, device.ClassicId, device.LeId, device.Addresses, device.Connected), Key: key,
                Default: device.Connected));
        }
        if (devices.Count == 0) rows.Add(new("Paired devices", "No paired devices", "", "bluetooth"));
        rows.Add(new("Manage devices", "Add or manage Bluetooth devices", "Open Windows Bluetooth settings", "bluetooth",
            () => { BandCommand.Open("ms-settings:bluetooth"); return Task.FromResult<string?>(null); }));
        return [.. rows];
    }
    private static async Task<PanelRow[]> Notifications()
    {
        var listener = UserNotificationListener.Current;
        if (listener.GetAccessStatus() != UserNotificationListenerAccessStatus.Allowed)
            return [new("Access", "Allow notification access", "Read Windows notifications locally", "bell", async () =>
            {
                var access = await listener.RequestAccessAsync();
                return access == UserNotificationListenerAccessStatus.Allowed ? null : "Notification access denied. Enable it in Windows privacy settings.";
            })];
        var notifications = await listener.GetNotificationsAsync(NotificationKinds.Toast);
        var rows = new List<PanelRow>();
        foreach (var notification in notifications.OrderByDescending(n => n.CreationTime))
        {
            var sender = NotificationSenders.Identify(notification);
            if (!NotificationSenders.Rule(sender).InCenter) continue;
            var text = notification.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric)?.GetTextElements()
                .Select(t => t.Text).Where(t => !string.IsNullOrWhiteSpace(t)).ToArray() ?? [];
            var app = sender.Name;
            var id = notification.Id;
            string title = text.FirstOrDefault() ?? app;
            var artwork = await NotificationArtwork.Resolve(notification, sender, title);
            rows.Add(new(app, title, string.Join("\n", text.Skip(1)), "bell",
                () => { listener.RemoveNotification(id); return Task.FromResult<string?>(null); },
                $"{id}-{notification.CreationTime.UtcTicks}", Artwork: artwork, Received: notification.CreationTime, Sender: sender));
        }
        if (rows.Count == 0) rows.Add(new("Notifications", "You're all caught up", "", "bell"));
        rows.Add(new("Settings", NotificationBanners.Enabled ? "Graphite banners: On" : "Graphite banners: Off",
            NotificationBanners.Enabled ? "Mirrors new Windows notifications locally" : "Opt in to Graphite-style pop-ups; native Windows banners remain unchanged",
            "bell", NotificationBanners.Toggle));
        return [.. rows];
    }

    internal static async Task<string?> ClearNotifications()
    {
        var listener = UserNotificationListener.Current;
        if (listener.GetAccessStatus() != UserNotificationListenerAccessStatus.Allowed)
            return "Notification access is not allowed.";
        foreach (var toast in await listener.GetNotificationsAsync(NotificationKinds.Toast))
            if (NotificationSenders.Rule(NotificationSenders.Identify(toast)).InCenter) listener.RemoveNotification(toast.Id);
        return null;
    }
}



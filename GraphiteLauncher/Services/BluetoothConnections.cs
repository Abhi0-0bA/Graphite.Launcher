// Publisher: Abhiraj Singh
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;

namespace GraphiteLauncher.Services;

// Never unpair devices or disable their profiles.
internal static partial class BluetoothConnections
{
    private static readonly Dictionary<string, GattSession> LeSessions = new();
    private const string ConnectedProperty = "System.Devices.Aep.IsConnected";

    internal static async Task<string?> Toggle(string key, string? classicId, string? leId, string[] addresses, bool disconnect)
    {
        if (disconnect)
        {
            if (LeSessions.Remove(key, out var session))
            {
                session.MaintainConnection = false;
                session.Dispose();
            }
            var parsed = addresses.Select(ParseAddress).Where(a => a != 0).Distinct().ToArray();
            if (parsed.Length == 0)
            {
                if (classicId is not null)
                {
                    using var device = await BluetoothDevice.FromIdAsync(classicId);
                    if (device is not null) parsed = [device.BluetoothAddress];
                }
                else if (leId is not null)
                {
                    using var device = await BluetoothLEDevice.FromIdAsync(leId);
                    if (device is not null) parsed = [device.BluetoothAddress];
                }
            }
            if (parsed.Length > 0) await Task.Run(() => Disconnect(parsed));
            for (int i = 0; i < 4; i++)
            {
                await Task.Delay(400);
                if (await IsConnected(classicId, leId) == false) return null;
            }
            return "Windows or another client is keeping this device connected. Use Bluetooth settings if needed.";
        }
        if (await IsConnected(classicId, leId) == true) return null;
        if (LeSessions.Remove(key, out var stale)) { stale.MaintainConnection = false; stale.Dispose(); }
        if (classicId is not null)
        {
            try
            {
                using var device = await BluetoothDevice.FromIdAsync(classicId);
                if (device is not null)
                {
                    var services = await device.GetRfcommServicesAsync(BluetoothCacheMode.Uncached);
                    foreach (var service in services.Services) service.Dispose();
                    if (device.ConnectionStatus == BluetoothConnectionStatus.Connected) return null;
                }
            }
            catch (Exception) { /* Try LE for dual-mode devices. */ }
        }
        if (leId is not null)
        {
            using var device = await BluetoothLEDevice.FromIdAsync(leId);
            if (device is not null)
            {
                var session = await GattSession.FromDeviceIdAsync(device.BluetoothDeviceId);
                if (session is not null)
                {
                    try
                    {
                        if (session.CanMaintainConnection)
                        {
                            session.MaintainConnection = true;
                            for (int i = 0; i < 10; i++)
                            {
                                if (device.ConnectionStatus == BluetoothConnectionStatus.Connected)
                                {
                                    LeSessions[key] = session;
                                    return null;
                                }
                                await Task.Delay(400);
                            }
                            session.MaintainConnection = false;
                        }
                    }
                    finally { if (!LeSessions.ContainsKey(key)) session.Dispose(); }
                }
            }
        }
        if (await IsConnected(classicId, leId) == true) return null;
        return "Device did not connect. Some audio and HID profiles require Windows Bluetooth settings or device-side reconnect.";
    }

    private static async Task<bool?> IsConnected(string? classicId, string? leId)
    {
        bool known = false;
        foreach (var id in new[] { classicId, leId })
        {
            if (id is null) continue;
            try
            {
                var device = await DeviceInformation.CreateFromIdAsync(id, [ConnectedProperty], DeviceInformationKind.AssociationEndpoint);
                if (device?.Properties.TryGetValue(ConnectedProperty, out var value) == true && value is bool state)
                { known = true; if (state) return true; }
            }
            catch (Exception) { }
        }
        return known ? false : null;
    }

    internal static ulong ParseAddress(string value)
    {
        var hex = value.Replace(":", "").Replace("-", "");
        return hex.Length == 12 && ulong.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var address) ? address : 0;
    }

    // SDK bthioctl.h: targeted IOCTL_BTH_DISCONNECT_DEVICE accepts one BTH_ADDR.
    private static void Disconnect(ulong[] addresses)
    {
        uint size = sizeof(uint);
        nint find = BluetoothFindFirstRadio(ref size, out nint radio);
        if (find == 0) return;
        try
        {
            do
            {
                try
                {
                    foreach (var address in addresses)
                    {
                        ulong input = address;
                        _ = DeviceIoControl(radio, (0x41u << 16) | (3u << 2), ref input, sizeof(ulong), 0, 0, out _, 0);
                    }
                }
                finally { _ = CloseHandle(radio); }
            } while (BluetoothFindNextRadio(find, out radio) != 0);
        }
        finally { _ = BluetoothFindRadioClose(find); }
    }

    [LibraryImport("bthprops.cpl")] private static partial nint BluetoothFindFirstRadio(ref uint size, out nint radio);
    [LibraryImport("bthprops.cpl")] private static partial int BluetoothFindNextRadio(nint find, out nint radio);
    [LibraryImport("bthprops.cpl")] private static partial int BluetoothFindRadioClose(nint find);
    [LibraryImport("kernel32")] private static partial int CloseHandle(nint handle);
    [LibraryImport("kernel32")] private static partial int DeviceIoControl(nint handle, uint code, ref ulong input,
        uint inputSize, nint output, uint outputSize, out uint returned, nint overlapped);
}

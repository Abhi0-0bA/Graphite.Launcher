// Publisher: Abhiraj Singh
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Windows.Networking.Connectivity;

namespace GraphiteLauncher.Services;

internal sealed record ConnectedNetwork(string Glyph, string Name, string Ssid, string Detail)
{
    internal string Kind => Glyph switch
    {
        "wifi" => "Wi-Fi", "vpn" => "VPN", "ethernet" => "Ethernet", _ => "Network"
    };

    // The host renders plain text in Dock tooltips. Use a symbol plus an accessible label.
    internal static string Tooltip(ConnectedNetwork[] links)
    {
        var lines = new List<string>();
        if (!links.Any(x => x.Glyph == "wifi")) lines.Add("\U0001F4F6 Wi-Fi: Disconnected");
        foreach (var link in links)
        {
            var symbol = link.Glyph switch
            {
                "wifi" => "\U0001F4F6", "vpn" => "\U0001F512", "ethernet" => "\U0001F50C", _ => "\U0001F310"
            };
            lines.Add($"{symbol} {link.Kind}: {link.Name.ReplaceLineEndings(" ")}");
        }
        return string.Join("\n", lines);
    }

    internal static string Classify(NetworkInterfaceType type, string adapter)
    {
        if (type == NetworkInterfaceType.Wireless80211) return "wifi";
        // Some VPN clients expose an Ethernet TAP adapter instead of a tunnel.
        if (type is NetworkInterfaceType.Ppp or NetworkInterfaceType.Tunnel ||
            VpnMarkers.Any(marker => adapter.Contains(marker, StringComparison.OrdinalIgnoreCase))) return "vpn";
        return type is NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet
            or NetworkInterfaceType.FastEthernetFx or NetworkInterfaceType.FastEthernetT ? "ethernet" : "network";
    }

    private static readonly string[] VpnMarkers = ["VPN", "WireGuard", "Wintun", "Tailscale", "TAP-Windows", "AnyConnect", "GlobalProtect", "ZeroTier"];

    internal static ConnectedNetwork[] Read()
    {
        var profiles = new Dictionary<Guid, (string Name, string Ssid)>();
        try
        {
            foreach (var profile in NetworkInformation.GetConnectionProfiles())
            {
                if (profile.NetworkAdapter is not { } adapter ||
                    profile.GetNetworkConnectivityLevel() == NetworkConnectivityLevel.None) continue;
                string ssid = "";
                try { ssid = profile.WlanConnectionProfileDetails?.GetConnectedSsid() ?? ""; }
                catch (Exception) { } // Windows may restrict SSID access.
                profiles[adapter.NetworkAdapterId] = (profile.ProfileName, ssid);
            }
        }
        catch (Exception) { } // Adapter names also work without profile access.

        var result = new List<ConnectedNetwork>();
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
            try
            {
                (string Name, string Ssid) profile = default;
                var known = Guid.TryParse(nic.Id, out var id) && profiles.TryGetValue(id, out profile);
                var addresses = nic.GetIPProperties().UnicastAddresses.Select(a => a.Address).ToArray();
                var ip = addresses.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork)
                    ?? addresses.FirstOrDefault(a => !a.IsIPv6LinkLocal);
                if (!known && ip is null) continue;
                var glyph = Classify(nic.NetworkInterfaceType, nic.Name + " " + nic.Description);
                var name = !string.IsNullOrWhiteSpace(profile.Ssid) ? profile.Ssid :
                    !known || glyph == "vpn" ? nic.Name : profile.Name;
                if (string.IsNullOrWhiteSpace(name)) name = nic.Name;
                var detail = ip?.ToString() ?? "";
                if (nic.Speed > 0) detail += $"  {Math.Round(nic.Speed / 1e6)} Mbps";
                result.Add(new(glyph, name, profile.Ssid ?? "", detail.Trim()));
            }
            catch (NetworkInformationException) { } // Adapter disappeared during enumeration.
        }
        return result.OrderBy(x => x.Glyph == "wifi" ? 0 : x.Glyph == "ethernet" ? 1 : 2).ThenBy(x => x.Name).ToArray();
    }
}

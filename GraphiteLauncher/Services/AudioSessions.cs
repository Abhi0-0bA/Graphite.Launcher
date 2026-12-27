// Publisher: Abhiraj Singh
using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace GraphiteLauncher.Services;

internal sealed record AppVolume(string EndpointId, string EndpointName, string InstanceId, string Name, int Percent, bool Muted);

internal static partial class AudioDevices
{
    private static readonly ConcurrentDictionary<string, long> Heard = new();
    internal static bool IsRunningSession(int state) => state == 1;

    internal static AppVolume[] Sessions(IEnumerable<AudioDevice> endpoints, out int unavailable)
    {
        var result = new List<AppVolume>();
        long now = Environment.TickCount64;
        foreach (var entry in Heard)
            if (now - entry.Value > 12000) Heard.TryRemove(entry.Key, out _);
        unavailable = 0;
        foreach (var endpoint in endpoints)
        {
            if (endpoint.Input) continue;
            try
            {
                VisitSessions(endpoint.Id, (control, volume) =>
                {
                    control.GetState(out int state);
                    if (!IsRunningSession(state)) return;
                    control.GetSessionInstanceIdentifier(out string instance);
                    volume.GetMasterVolume(out float level);
                    volume.GetMute(out int muted);
                    // An active stream can still be silent (e.g. a browser helper).
                    // Retain recent audio briefly across quiet passages and keep muted
                    // active sessions controllable. Some drivers expose no session meter.
                    string key = endpoint.Id + "|" + instance;
                    if (muted == 0 && level > 0 && control is ISessionMeter meter)
                    {
                        try
                        {
                            meter.GetPeakValue(out float peak);
                            if (peak > 0.0001f) Heard[key] = now;
                            else if (!Heard.ContainsKey(key)) return;
                        }
                        catch (COMException) { /* Use running state when metering is unavailable. */ }
                    }
                    control.GetDisplayName(out string name);
                    control.GetProcessId(out uint pid);
                    if (control.IsSystemSoundsSession() == 0) name = "System sounds";
                    else if (string.IsNullOrWhiteSpace(name) || name.StartsWith('@'))
                    {
                        try { using var process = Process.GetProcessById((int)pid); name = process.ProcessName; }
                        catch (ArgumentException) { name = "App audio"; }
                    }
                    result.Add(new(endpoint.Id, endpoint.Name, instance, name, (int)Math.Round(level * 100), muted != 0));
                });
            }
            catch (Exception ex) when (ex is COMException or UnauthorizedAccessException or InvalidCastException)
            { unavailable++; /* Endpoint may have disappeared or Windows denied access to sessions. */ }
        }
        return [.. result];
    }

    internal static void SetSessionVolume(string endpoint, string instance, int? percent = null, bool toggle = false)
    {
        bool found = false;
        VisitSessions(endpoint, (control, volume) =>
        {
            control.GetSessionInstanceIdentifier(out string id);
            if (id != instance) return;
            if (percent.HasValue)
            {
                volume.SetMasterVolume(Math.Clamp(percent.Value / 100f, 0, 1), 0);
                if (percent.Value > 0) volume.SetMute(0, 0);
            }
            if (toggle) { volume.GetMute(out int muted); volume.SetMute(muted == 0 ? 1 : 0, 0); }
            found = true;
        });
        if (!found) throw new InvalidOperationException("The audio session is no longer active.");
    }

    private static void VisitSessions(string endpoint, Action<ISessionControl, ISimpleVolume> visit)
    {
        var enumerator = (IEnumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"), true)!)!;
        try
        {
            enumerator.GetDevice(endpoint, out var device);
            try
            {
                var iid = typeof(ISessionManager).GUID;
                device.Activate(ref iid, 23, 0, out nint pointer);
                object managerObject;
                try { managerObject = Marshal.GetObjectForIUnknown(pointer); }
                finally { Marshal.Release(pointer); }
                try
                {
                    var manager = (ISessionManager)managerObject;
                    manager.GetSessionEnumerator(out var sessions);
                    try
                    {
                        sessions.GetCount(out int count);
                        for (int i = 0; i < count; i++)
                        {
                            sessions.GetSession(i, out nint sessionPointer);
                            object session;
                            try { session = Marshal.GetObjectForIUnknown(sessionPointer); }
                            finally { Marshal.Release(sessionPointer); }
                            try { visit((ISessionControl)session, (ISimpleVolume)session); }
                            catch (COMException) { /* Session can expire during enumeration. */ }
                            finally { Marshal.ReleaseComObject(session); }
                        }
                    }
                    finally { Marshal.ReleaseComObject(sessions); }
                }
                finally { Marshal.ReleaseComObject(managerObject); }
            }
            finally { Marshal.ReleaseComObject(device); }
        }
        finally { Marshal.ReleaseComObject(enumerator); }
    }

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISessionManager
    {
        void GetAudioSessionControl();
        void GetSimpleAudioVolume();
        void GetSessionEnumerator(out ISessionEnumerator enumerator);
    }
    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISessionEnumerator
    {
        void GetCount(out int count);
        void GetSession(int index, out nint control);
    }
    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISessionControl
    {
        void GetState(out int state);
        void GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string name);
        void SetDisplayName();
        void GetIconPath();
        void SetIconPath();
        void GetGroupingParam();
        void SetGroupingParam();
        void RegisterAudioSessionNotification();
        void UnregisterAudioSessionNotification();
        void GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);
        void GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);
        void GetProcessId(out uint pid);
        [PreserveSig] int IsSystemSoundsSession();
    }
    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISimpleVolume
    {
        void SetMasterVolume(float value, nint context);
        void GetMasterVolume(out float value);
        void SetMute(int mute, nint context);
        void GetMute(out int mute);
    }
    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISessionMeter
    {
        void GetPeakValue(out float peak);
    }
}

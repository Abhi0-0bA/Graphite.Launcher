// Publisher: Abhiraj Singh
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace GraphiteLauncher.Services;

internal sealed record AudioDevice(string Id, string Name, bool Input, bool Default);

internal static partial class AudioDevices
{
    internal static AudioDevice[] Read()
    {
        var enumerator = (IEnumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"), true)!)!;
        var result = new List<AudioDevice>();
        try
        {
            for (int flow = 0; flow < 2; flow++)
            {
                string defaultId = "";
                try
                {
                    enumerator.GetDefault(flow, 1, out var primary);
                    try { primary.GetId(out defaultId); } finally { Marshal.ReleaseComObject(primary); }
                }
                catch (COMException) { }
                enumerator.Enum(flow, 1, out var collection);
                try
                {
                    collection.GetCount(out var count);
                    for (uint i = 0; i < count; i++)
                    {
                        collection.Item(i, out var device);
                        try
                        {
                            device.GetId(out var id);
                            var name = id;
                            device.OpenStore(0, out var store);
                            try
                            {
                                var key = new PropertyKey { Format = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), Id = 14 };
                                store.GetValue(ref key, out var value);
                                try { if (value.Type == 31) name = Marshal.PtrToStringUni(value.Pointer) ?? id; }
                                finally { _ = PropVariantClear(ref value); }
                            }
                            finally { Marshal.ReleaseComObject(store); }
                            result.Add(new(id, name, flow == 1, id == defaultId));
                        }
                        finally { Marshal.ReleaseComObject(device); }
                    }
                }
                finally { Marshal.ReleaseComObject(collection); }
            }
        }
        finally { Marshal.ReleaseComObject(enumerator); }
        return [.. result];
    }

    // Windows has no documented desktop setter for the default endpoint.
    // Isolate the optional PolicyConfig interface and surface failures to the UI.
    internal static void SetDefault(string id)
    {
        var policy = (IPolicyConfig)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9"), true)!)!;
        try { for (int role = 0; role < 3; role++) policy.SetDefaultEndpoint(id, role); }
        finally { Marshal.ReleaseComObject(policy); }
    }

    [StructLayout(LayoutKind.Sequential)] private struct PropertyKey { internal Guid Format; internal uint Id; }
    [StructLayout(LayoutKind.Explicit, Size = 24)] private struct PropVariant
    {
        [FieldOffset(0)] internal ushort Type;
        [FieldOffset(8)] internal nint Pointer;
    }
    [LibraryImport("ole32")] private static partial int PropVariantClear(ref PropVariant value);
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IEnumerator
    {
        void Enum(int flow, uint state, out ICollection collection);
        void GetDefault(int flow, int role, out IDevice device);
        void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IDevice device);
    }
    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ICollection
    {
        void GetCount(out uint count);
        void Item(uint index, out IDevice device);
    }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDevice
    {
        void Activate(ref Guid iid, uint context, nint parameters, out nint result);
        void OpenStore(uint access, out IPropertyStore store);
        void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }
    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        void GetCount(out uint count);
        void GetAt(uint index, out PropertyKey key);
        void GetValue(ref PropertyKey key, out PropVariant value);
    }
    [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPolicyConfig
    {
        void GetMixFormat(); void GetDeviceFormat(); void ResetDeviceFormat();
        void SetDeviceFormat(); void GetProcessingPeriod(); void SetProcessingPeriod();
        void GetShareMode(); void SetShareMode(); void GetPropertyValue(); void SetPropertyValue();
        void SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
    }
}


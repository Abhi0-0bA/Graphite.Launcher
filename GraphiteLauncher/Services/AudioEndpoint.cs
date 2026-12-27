// Publisher: Abhiraj Singh
using System;
using System.Runtime.InteropServices;

namespace GraphiteLauncher.Services;

// Only retain the endpoint for one operation. This follows device changes and
// avoids keeping a disconnected Bluetooth headset alive.
internal readonly record struct AudioEndpoint(bool Muted, int Percent)
{
    internal string Glyph => Muted || Percent == 0 ? "muted" : Percent < 45 ? "quiet" : "volume";

    internal static AudioEndpoint Read(bool toggle = false, int delta = 0, string? id = null, int? percent = null)
    {
        var type = Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"), true)!;
        var devices = (IEnumDevices)Activator.CreateInstance(type)!;
        IDevice? device = null;
        IVolume? volume = null;
        try
        {
            if (id is null) devices.DefaultEndpoint(0, 1, out device); // eRender, eMultimedia
            else devices.GetDevice(id, out device);
            var iid = typeof(IVolume).GUID;
            device.Activate(ref iid, 23, 0, out volume);
            volume.GetMute(out var muted);
            volume.GetScalar(out var level);
            if (delta != 0 || percent.HasValue)
            {
                level = Math.Clamp(percent.HasValue ? percent.Value / 100f : level + (delta / 100f), 0, 1);
                volume.SetScalar(level, 0);
            }
            if (toggle || ((delta > 0 || percent > 0) && muted != 0))
            {
                muted = muted == 0 ? 1 : 0;
                volume.SetMute(muted, 0);
            }
            return new(muted != 0, (int)Math.Round(level * 100));
        }
        finally
        {
            if (volume != null) Marshal.ReleaseComObject(volume);
            if (device != null) Marshal.ReleaseComObject(device);
            Marshal.ReleaseComObject(devices);
        }
    }

    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMeter { void GetPeakValue(out float value); }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMeterDevice
    {
        void Activate(ref Guid iid, uint context, nint parameters, out IMeter meter);
    }

    internal sealed class OutputMeter : IDisposable
    {
        private IMeter? _meter;
        private long _expires;
        internal float ReadPeak()
        {
            if (_meter == null || Environment.TickCount64 >= _expires)
            {
                Dispose();
                var devices = (IEnumDevices)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"), true)!)!;
                IDevice? device = null;
                try
                {
                    devices.DefaultEndpoint(0, 1, out device);
                    var iid = typeof(IMeter).GUID;
                    ((IMeterDevice)device).Activate(ref iid, 23, 0, out _meter);
                    _expires = Environment.TickCount64 + 5000;
                }
                finally
                {
                    if (device != null) Marshal.ReleaseComObject(device);
                    Marshal.ReleaseComObject(devices);
                }
            }
            _meter.GetPeakValue(out float value);
            return Math.Clamp(value, 0, 1);
        }

        public void Dispose()
        {
            if (_meter != null) Marshal.ReleaseComObject(_meter);
            _meter = null;
        }
    }

    // Core Audio COM vtable order from mmdeviceapi.h and endpointvolume.h.
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IEnumDevices
    {
        void EnumAudioEndpoints(int flow, uint state, out nint devices);
        void DefaultEndpoint(int flow, int role, out IDevice device);
        void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDevice
    {
        void Activate(ref Guid iid, uint context, nint parameters, out IVolume volume);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IVolume
    {
        void Register(nint callback);
        void Unregister(nint callback);
        void ChannelCount(out uint channels);
        void SetDb(float level, nint context);
        void SetScalar(float level, nint context);
        void GetDb(out float level);
        void GetScalar(out float level);
        void SetChannelDb(uint channel, float level, nint context);
        void SetChannelScalar(uint channel, float level, nint context);
        void GetChannelDb(uint channel, out float level);
        void GetChannelScalar(uint channel, out float level);
        void SetMute(int value, nint context);
        void GetMute(out int value);
    }
}

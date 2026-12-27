// Publisher: Abhiraj Singh
using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace GraphiteLauncher.Services;

[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
[Guid("2E941141-7F97-4756-BA1D-9DECDE894A3D")]
internal partial interface IApplicationActivationManager
{
    [PreserveSig]
    int ActivateApplication(string appUserModelId, string? arguments, uint options, out uint processId);
}

internal static partial class PackagedAppActivation
{
    private static readonly Guid ClassId = new("45BA127D-10A8-46EA-8AB7-56EA9078943C");
    private static readonly Guid InterfaceId = typeof(IApplicationActivationManager).GUID;
    private const uint LocalServer = 4;
    private const uint NoErrorUi = 2;

    [LibraryImport("ole32.dll")]
    private static partial int CoCreateInstance(in Guid clsid, nint outer, uint context,
        in Guid iid, out IApplicationActivationManager? manager);

    internal static bool TryActivate(string target) => TryActivate(target, out _);

    internal static bool TryActivate(string target, out int result)
    {
        result = -1;
        if (!OperatingSystem.IsWindows()) return false;
        try
        {
            result = CoCreateInstance(in ClassId, 0, LocalServer, in InterfaceId, out var manager);
            if (result < 0 ||
                manager is null) return false;

            result = manager.ActivateApplication(target, null, NoErrorUi, out _);
            return result >= 0;
        }
        catch (COMException) { return false; }
        catch (InvalidCastException) { return false; }
    }
}

// Publisher: Abhiraj Singh
using System.Windows.Interop;
using System.Windows.Media;

namespace GraphiteLauncher.Editor;

internal static class Rendering
{
    internal static bool Software => RenderOptions.ProcessRenderMode == RenderMode.SoftwareOnly;

    internal static void Apply(bool allowHardware)
    {
        var mode = allowHardware ? RenderMode.Default : RenderMode.SoftwareOnly;
        if (RenderOptions.ProcessRenderMode != mode) RenderOptions.ProcessRenderMode = mode;
    }
}

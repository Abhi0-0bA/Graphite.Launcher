// Publisher: Abhiraj Singh
using System.Windows.Interop;
using System.Windows.Media;

namespace GraphiteLauncher.Editor;

internal static class Rendering
{
    internal static bool Software => RenderOptions.ProcessRenderMode == RenderMode.SoftwareOnly;

    internal static void Apply() => RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
}

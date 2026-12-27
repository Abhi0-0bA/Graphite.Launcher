// Publisher: Abhiraj Singh
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace GraphiteLauncher.Editor;

// The extension server stays in its MTA. WPF windows and rendering share one STA.
internal static class Desktop
{
    private static readonly Lazy<Dispatcher> Ui = new(() =>
    {
        var ready = new TaskCompletionSource<Dispatcher>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            ready.SetResult(Dispatcher.CurrentDispatcher);
            Dispatcher.Run();
        }) { Name = "Graphite UI", IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return ready.Task.GetAwaiter().GetResult();
    });

    internal static Dispatcher Dispatcher => Ui.Value;
}


using System.Threading;

namespace CodexTaskbarMonitor;

public partial class App : System.Windows.Application
{
    private Mutex? _instanceMutex;
    private bool _ownsMutex;

    protected override void OnStartup(
        System.Windows.StartupEventArgs e)
    {
        _instanceMutex = new Mutex(
            true,
            @"Local\CodexTaskbarMonitor.SingleInstance",
            out bool createdNew);

        if (!createdNew)
        {
            _instanceMutex.Dispose();
            _instanceMutex = null;
            Shutdown();
            return;
        }

        _ownsMutex = true;
        base.OnStartup(e);
    }

    protected override void OnExit(
        System.Windows.ExitEventArgs e)
    {
        if (_ownsMutex && _instanceMutex != null)
            _instanceMutex.ReleaseMutex();

        _instanceMutex?.Dispose();
        base.OnExit(e);
    }
}

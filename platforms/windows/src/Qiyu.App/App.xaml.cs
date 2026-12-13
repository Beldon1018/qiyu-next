using System.Threading;
using System.Windows;

namespace Qiyu.Next;

public partial class App : Application
{
    private Mutex? _instanceMutex;

    protected override void OnStartup(StartupEventArgs e)
    {
        var allowMultiple =
            Environment.GetEnvironmentVariable("QIYU_ALLOW_MULTIPLE_INSTANCES") == "1" ||
            Environment.GetEnvironmentVariable("QIYU_SMOKE") == "1";
        if (!allowMultiple)
        {
            _instanceMutex = new Mutex(
                initiallyOwned: true,
                name: "Local\\QiyuNext.Desktop.Singleton",
                createdNew: out var createdNew);
            if (!createdNew)
            {
                _instanceMutex.Dispose();
                _instanceMutex = null;
                Shutdown();
                return;
            }
        }
        base.OnStartup(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_instanceMutex is not null)
        {
            _instanceMutex.ReleaseMutex();
            _instanceMutex.Dispose();
            _instanceMutex = null;
        }
        base.OnExit(e);
    }
}

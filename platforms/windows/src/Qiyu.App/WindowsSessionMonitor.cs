using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Qiyu.Next;

internal enum WindowsUserNotificationState
{
    NotPresent = 1,
    Busy = 2,
    RunningD3DFullScreen = 3,
    PresentationMode = 4,
    AcceptsNotifications = 5,
    QuietTime = 6,
    App = 7,
}

internal sealed class WindowsSessionMonitor : IDisposable
{
    private readonly System.Windows.Threading.DispatcherTimer _timer;
    private bool _sessionAvailable = true;
    private bool _started;

    public event Action<bool>? AvailabilityChanged;

    public WindowsSessionMonitor()
    {
        _timer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _timer.Tick += (_, _) => Refresh();
    }

    public void Start()
    {
        if (_started) return;
        _started = true;
        SystemEvents.SessionSwitch += OnSessionSwitch;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        _timer.Start();
        Refresh();
    }

    public void Refresh()
    {
        var notificationState = UserNotificationState();
        var available = _sessionAvailable && !ShouldHideForNotificationState(notificationState);
        AvailabilityChanged?.Invoke(available);
    }

    private void OnSessionSwitch(object sender, SessionSwitchEventArgs args)
    {
        _sessionAvailable = !ShouldHideForSession(args.Reason);
        AvailabilityChanged?.Invoke(_sessionAvailable);
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs args)
    {
        _sessionAvailable = !ShouldHideForPower(args.Mode);
        AvailabilityChanged?.Invoke(_sessionAvailable);
    }

    internal static bool ShouldHideForSession(SessionSwitchReason reason) =>
        reason is SessionSwitchReason.SessionLock
            or SessionSwitchReason.ConsoleDisconnect
            or SessionSwitchReason.RemoteDisconnect;

    internal static bool ShouldHideForPower(PowerModes mode) => mode == PowerModes.Suspend;

    internal static bool ShouldHideForNotificationState(WindowsUserNotificationState state) =>
        state is WindowsUserNotificationState.Busy
            or WindowsUserNotificationState.RunningD3DFullScreen
            or WindowsUserNotificationState.PresentationMode;

    private static WindowsUserNotificationState UserNotificationState()
    {
        try
        {
            return SHQueryUserNotificationState(out var state) == 0
                ? state
                : WindowsUserNotificationState.AcceptsNotifications;
        }
        catch (DllNotFoundException)
        {
            return WindowsUserNotificationState.AcceptsNotifications;
        }
        catch (EntryPointNotFoundException)
        {
            return WindowsUserNotificationState.AcceptsNotifications;
        }
    }

    [DllImport("shell32.dll")]
    private static extern int SHQueryUserNotificationState(out WindowsUserNotificationState state);

    public void Dispose()
    {
        if (!_started) return;
        _started = false;
        _timer.Stop();
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
    }

    internal static bool SmokeTest()
    {
        return ShouldHideForSession(SessionSwitchReason.SessionLock)
            && !ShouldHideForSession(SessionSwitchReason.SessionUnlock)
            && ShouldHideForPower(PowerModes.Suspend)
            && !ShouldHideForPower(PowerModes.Resume)
            && ShouldHideForNotificationState(WindowsUserNotificationState.RunningD3DFullScreen)
            && !ShouldHideForNotificationState(WindowsUserNotificationState.AcceptsNotifications);
    }
}

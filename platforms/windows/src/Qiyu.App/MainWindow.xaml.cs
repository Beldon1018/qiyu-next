using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

namespace Qiyu.Next;

public partial class MainWindow : Window
{
    private HwndSource? _source;
    private IntPtr _handle;
    private System.Windows.Threading.DispatcherTimer? _monitorTimer;
    private PixelRect? _lastMonitor;
    private readonly double _scale = QiyuScale.Value;
    private uint _dock = DockSelection.Value;
    private bool _dragArmed;
    private bool _dragging;
    private bool _mediaSeeking;
    private bool _freePlacement;
    private (int X, int Y) _dragCursor;
    private Point _grabOffset;
    private bool _pressedExpanded;
    private double _dragThreshold;
    private QiyuActiveTheme _activeTheme = ThemeStore.Current;
    private ThemeEditorWindow? _themeEditor;
    private SettingsWindow? _settingsWindow;
    private OnboardingWindow? _onboardingWindow;
    private AboutWindow? _aboutWindow;
    private TrayController? _tray;
    private WindowsMediaSessionManager? _mediaManager;
    private WindowsNotificationManager? _notificationManager;
    private WindowsBluetoothManager? _bluetoothManager;
    private WindowsSystemTelemetryManager? _telemetryManager;
    private WindowsDailyBriefingManager? _dailyManager;
    private WindowsSessionMonitor? _sessionMonitor;
    private WindowsProductivityManager? _productivityManager;
    private WindowsClipboardHistoryManager? _clipboardManager;
    private WindowsMailManager? _mailManager;
    private ModuleSettingsWindow? _moduleSettingsWindow;
    private MailAccountWindow? _mailAccountWindow;
    private PermissionCenterWindow? _permissionWindow;
    private bool _keyboardEngaged;
    private IntPtr _previousForeground;
    private bool _userVisible = true;
    private bool _systemAvailable = true;

    public MainWindow()
    {
        QiyuDebugLog.Install();
        WindowsLaunchRecovery.Begin();
        InitializeComponent();
        _dock = Island.Dock;
        Island.SetPalette(_activeTheme.Palette);
        Loaded += OnLoaded;
        Island.SettingsRequested += OpenSettings;
        Island.MouseEnter += OnIslandMouseEnter;
        Island.MouseMove += OnIslandMouseMove;
        Island.MouseLeave += OnIslandMouseLeave;
        Island.MouseLeftButtonDown += OnIslandMouseDown;
        Island.MouseLeftButtonUp += OnIslandMouseUp;
        Island.LostMouseCapture += OnLostMouseCapture;
        Island.MouseWheel += OnIslandMouseWheel;
        Island.MouseRightButtonUp += OnIslandRightClick;
        PreviewKeyDown += OnPreviewKeyDown;
        Deactivated += OnDeactivated;
        _mediaManager = new WindowsMediaSessionManager();
        _mediaManager.Changed += (session, artwork) =>
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                Island.ApplyMediaSession(session);
                Island.SetMediaArtwork(artwork);
            }));
        };
        Island.MediaCommandRequested += command => _ = _mediaManager.SendAsync(command);
        Island.MediaMuteRequested += () => _mediaManager?.ToggleSystemMute();
        _mediaManager.Start();
        _notificationManager = new WindowsNotificationManager();
        _notificationManager.Changed += snapshot =>
        {
            Dispatcher.BeginInvoke(new Action(() => Island.ApplyNotificationSnapshot(snapshot)));
        };
        Island.NotificationOpenRequested += () => _notificationManager?.OpenLatest();
        Island.NotificationDismissRequested += () => _notificationManager?.DismissLatest();
        _ = _notificationManager.StartAsync(requestAccess: false);
        _bluetoothManager = new WindowsBluetoothManager();
        _bluetoothManager.Changed += snapshot =>
        {
            Dispatcher.BeginInvoke(new Action(() => Island.ApplyWirelessSnapshot(snapshot)));
        };
        Island.ApplyWirelessSnapshot(new QiyuWirelessSnapshot(
            new List<QiyuWirelessDevice>(),
            true));
        _bluetoothManager.Start();
        _telemetryManager = new WindowsSystemTelemetryManager();
        _telemetryManager.Changed += snapshot =>
        {
            Dispatcher.BeginInvoke(new Action(() => Island.ApplyTelemetrySnapshot(snapshot)));
        };
        _telemetryManager.Start();
        _dailyManager = new WindowsDailyBriefingManager();
        _dailyManager.Changed += snapshot =>
        {
            Dispatcher.BeginInvoke(new Action(() => Island.ApplyDailySnapshot(snapshot)));
        };
        _dailyManager.Start();
        _productivityManager = new WindowsProductivityManager();
        _productivityManager.Changed += snapshot =>
        {
            Dispatcher.BeginInvoke(new Action(() => Island.ApplyProductivitySnapshot(snapshot)));
        };
        _productivityManager.Reminder += (title, body) =>
        {
            Dispatcher.BeginInvoke(new Action(() => _tray?.ShowNotification(title, body)));
        };
        Island.AddTaskRequested += OpenTaskEntry;
        Island.ToggleTaskRequested += id => _productivityManager?.ToggleTask(id);
        Island.DeleteTaskRequested += id => _productivityManager?.DeleteTask(id);
        Island.FocusToggleRequested += () => _productivityManager?.ToggleFocus();
        Island.FocusResetRequested += () => _productivityManager?.ResetFocus();
        Island.ApplyProductivitySnapshot(_productivityManager.Snapshot());

        Island.ApplyModulePreferences(QiyuSettingsStore.ModulePreferences);
        _clipboardManager = new WindowsClipboardHistoryManager();
        _clipboardManager.Changed += snapshot =>
        {
            Dispatcher.BeginInvoke(new Action(() => Island.ApplyShelfSnapshot(snapshot)));
        };
        Island.CopyShelfItemRequested += id => _clipboardManager?.CopyItem(id);
        Island.ToggleShelfPinRequested += id => _clipboardManager?.TogglePin(id);
        Island.DeleteShelfItemRequested += id => _clipboardManager?.DeleteItem(id);
        Island.ClearShelfRequested += () => _clipboardManager?.ClearUnpinned();
        Island.ApplyShelfSnapshot(_clipboardManager.Snapshot());

        _mailManager = new WindowsMailManager();
        _mailManager.Changed += snapshot =>
        {
            Dispatcher.BeginInvoke(new Action(() => Island.ApplyMailSnapshot(snapshot)));
        };
        _mailManager.Reminder += (title, body) =>
        {
            Dispatcher.BeginInvoke(new Action(() => _tray?.ShowNotification(title, body)));
        };
        Island.RefreshMailRequested += () => _mailManager?.Refresh(true);
        Island.CopyMailCodeRequested += CopyMailCode;
        Island.ApplyMailSnapshot(QiyuMailSnapshot.Disabled);
        _sessionMonitor = new WindowsSessionMonitor();
        _sessionMonitor.AvailabilityChanged += available =>
            Dispatcher.BeginInvoke(new Action(() => SetSystemAvailable(available)));
        SystemParameters.StaticPropertyChanged += OnSystemParametersChanged;
        Closed += OnClosed;
        _monitorTimer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(500)
        };
        _monitorTimer.Tick += (_, _) =>
        {
            if (_dragArmed) return;
            RefreshMonitorIfNeeded();
            RefreshOled();
            Island.RefreshClock();
        };
        _monitorTimer.Start();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        PlaceOnCurrentMonitor();
        _tray ??= new TrayController(
            () => SetIslandVisible(!_userVisible),
            OpenSettings,
            OpenThemeEditor,
            () => OpenAbout(true),
            () => OpenAbout(),
            () => Application.Current.Shutdown());
        _tray.UpdateVisibility(_userVisible);
        _sessionMonitor?.Start();
        _productivityManager?.Start();
        _clipboardManager?.SetMonitoringEnabled(
            QiyuSettingsStore.ModulePreferences.IsEnabled(QiyuModule.Shelf));
        _mailManager?.SetModuleEnabled(
            QiyuSettingsStore.ModulePreferences.IsEnabled(QiyuModule.Mail));
        if (!QiyuSettingsStore.OnboardingCompleted)
        {
            Dispatcher.BeginInvoke(new Action(ShowOnboarding));
        }
        if (Environment.GetEnvironmentVariable("QIYU_SMOKE") == "1")
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                var monitor = _handle == IntPtr.Zero
                    ? default
                    : MonitorService.Current(_handle);
                var lParam = new IntPtr((100 << 16) | 100);
                var ok = _handle != IntPtr.Zero
                    && NativeWindow.HasNonActivatingStyle(_handle)
                    && WindowsSessionMonitor.SmokeTest()
                    && monitor.Work.Width > 0
                    && monitor.Dpi >= 96
                    && NativeWindow.HitTestScreenPoint(lParam, (_, _) => true)
                        == NativeWindow.HtClient
                    && NativeWindow.HitTestScreenPoint(lParam, (_, _) => false)
                        == NativeWindow.HtTransparent
                    && Island.Dock == DockSelection.Value
                    && Island.CurrentIslandRect.Width > 0
                    && Island.VisibleModules.Count > 0;
                var path = System.IO.Path.Combine(
                    System.IO.Path.GetTempPath(),
                    "qiyu-windows-smoke.txt");
                try
                {
                    System.IO.File.WriteAllText(
                        path,
                        ok ? "QIYU_WINDOWS_SMOKE_OK" : "QIYU_WINDOWS_SMOKE_FAIL");
                }
                catch
                {
                    // The exit code remains the authoritative smoke result.
                }
                Application.Current.Shutdown();
            }));
        }
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _handle = new WindowInteropHelper(this).Handle;
        NativeWindow.ApplyNonActivatingStyle(_handle);
        NativeWindow.ApplyBackdrop(_handle);
        _source = HwndSource.FromHwnd(_handle);
        _source?.AddHook(WndProc);
        PlaceOnCurrentMonitor();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeWindow.WmNcHitTest)
        {
            var point = PointFromScreen(new Point(
                unchecked((short)(lParam.ToInt64() & 0xffff)),
                unchecked((short)((lParam.ToInt64() >> 16) & 0xffff))));
            handled = true;
            return new IntPtr(_dragging || Island.ContainsPoint(point)
                ? NativeWindow.HtClient
                : NativeWindow.HtTransparent);
        }

        if (msg == NativeWindow.WmDisplayChange || msg == NativeWindow.WmDpiChanged)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!_dragArmed && !_freePlacement) PlaceOnCurrentMonitor();
            }));
        }
        else if (msg == NativeWindow.WmSettingChange)
        {
            Dispatcher.BeginInvoke(new Action(Island.RefreshMotionPreference));
        }
        return IntPtr.Zero;
    }

    private void OnIslandMouseMove(object sender, MouseEventArgs e)
    {
        if (_mediaSeeking)
        {
            Island.UpdateMediaSeek(e.GetPosition(Island));
            return;
        }
        if (_dragArmed)
        {
            MovePress(MonitorService.CursorPixels());
            return;
        }

        Island.UpdateHover(e.GetPosition(Island));
        Island.RequestExpanded(Island.MainIslandContainsPoint(e.GetPosition(Island)));
    }

    private void MovePress((int X, int Y) cursor)
    {
        if (!_dragging)
        {
            var dx = (double)cursor.X - _dragCursor.X;
            var dy = (double)cursor.Y - _dragCursor.Y;
            if (dx * dx + dy * dy <= _dragThreshold * _dragThreshold) return;
            _dragging = true;
            Island.BeginCompactDrag();
            ReleaseKeyboardFocus(collapse: false);
            if (!_dragArmed) return;
        }
        var monitor = MonitorService.Current(_handle);
        var dpi = monitor.Dpi / 96.0;
        var work = monitor.Work;
        var compact = Island.CompactRect;
        var clamped = PanelBridge.ClampWindow(
            cursor.X - _grabOffset.X * dpi, cursor.Y - _grabOffset.Y * dpi,
            compact.Width * dpi, compact.Height * dpi, work.Left, work.Top, work.Width, work.Height);
        NativeWindow.MoveInPixels(_handle, clamped.X - compact.X * dpi, clamped.Y - compact.Y * dpi);
    }

    private void OnLostMouseCapture(object sender, MouseEventArgs e)
    {
        if (_mediaSeeking)
        {
            _mediaSeeking = false;
            Island.CommitMediaSeek(); // Discard the preview without sending a command.
        }
        if (!_dragArmed) return;
        _dragArmed = false;
        if (_dragging)
        {
            _dragging = false;
            if (IsVisible && _handle != IntPtr.Zero) PlaceFloating(MonitorService.Current(_handle));
            Island.FinishCompactDrag(Island.MainIslandContainsPoint(e.GetPosition(Island)));
        }
        else Island.SetExpanded(_keyboardEngaged);
    }

    private void OnIslandMouseEnter(object sender, MouseEventArgs e)
    {
        if (!_dragArmed && !_dragging && Island.MainIslandContainsPoint(e.GetPosition(Island)))
        {
            Island.RequestExpanded(true);
        }
    }

    private void OnIslandMouseLeave(object sender, MouseEventArgs e)
    {
        Island.UpdateHover(null);
        if (!_dragArmed && !_dragging && !_mediaSeeking)
        {
            Island.RequestExpanded(false);
        }
    }

    private void OnIslandMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (Island.ShowingOverview || Island.CurrentModule != QiyuModule.Music || e.Delta == 0) return;
        _mediaManager?.AdjustSystemVolume(e.Delta > 0 ? 0.04 : -0.04);
        e.Handled = true;
    }

    private void OnIslandMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!Island.ContainsPoint(e.GetPosition(Island))) return;
        if (Island.IsNotificationAction(e.GetPosition(Island)))
        {
            Island.HandleNotificationClick(e.GetPosition(Island));
            e.Handled = true;
            return;
        }
        var point = e.GetPosition(Island);
        if (!Island.CaptureMouse()) return;
        if (Island.TryBeginMediaSeek(point))
        {
            _mediaSeeking = true;
            EngageKeyboardFocus();
            return;
        }
        _pressedExpanded = Island.ArmPress();
        _dragArmed = true;
        _dragging = false;
        _dragCursor = MonitorService.CursorPixels();
        _dragThreshold = 4 * MonitorService.Current(_handle).Dpi / 96.0;
        var capsule = Island.CompactRect;
        _grabOffset = capsule.Contains(point)
            ? new Point(point.X - capsule.X, point.Y - capsule.Y)
            : new Point(capsule.Width / 2, capsule.Height / 2);
    }

    private void EngageKeyboardFocus()
    {
        if (_handle == IntPtr.Zero) return;
        if (_keyboardEngaged)
        {
            Focus();
            Keyboard.Focus(Island);
            return;
        }
        _previousForeground = NativeWindow.ForegroundWindow();
        _keyboardEngaged = true;
        NativeWindow.ApplyKeyboardFocusStyle(_handle);
        Activate();
        Focus();
        Keyboard.Focus(Island);
    }

    private void ReleaseKeyboardFocus(bool collapse = true)
    {
        if (!_keyboardEngaged) return;
        _keyboardEngaged = false;
        if (collapse) Island.SetExpanded(false);
        if (_handle != IntPtr.Zero) NativeWindow.ApplyNonActivatingStyle(_handle);
        Keyboard.ClearFocus();
        if (_previousForeground != _handle)
        {
            NativeWindow.RestoreForegroundWindow(_previousForeground);
        }
        _previousForeground = IntPtr.Zero;
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!_keyboardEngaged) return;
        var handled = true;
        switch (e.Key)
        {
            case Key.Escape:
                ReleaseKeyboardFocus();
                break;
            case Key.D0:
            case Key.NumPad0:
                Island.ToggleOverview();
                break;
            case Key.Space:
                Island.TogglePrimaryAction();
                break;
            case Key.Tab:
                Island.CycleModule((Keyboard.Modifiers & ModifierKeys.Shift) == 0);
                break;
            case Key.Left:
                if (!Island.ShowingOverview) _ = _mediaManager?.SendAsync(QiyuMediaCommand.Previous);
                break;
            case Key.Right:
                if (!Island.ShowingOverview) _ = _mediaManager?.SendAsync(QiyuMediaCommand.Next);
                break;
            case Key.D1:
            case Key.NumPad1:
                SelectVisibleModule(0);
                break;
            case Key.D2:
            case Key.NumPad2:
                SelectVisibleModule(1);
                break;
            case Key.D3:
            case Key.NumPad3:
                SelectVisibleModule(2);
                break;
            case Key.D4:
            case Key.NumPad4:
                SelectVisibleModule(3);
                break;
            case Key.D5:
            case Key.NumPad5:
                SelectVisibleModule(4);
                break;
            case Key.D6:
            case Key.NumPad6:
                SelectVisibleModule(5);
                break;
            default:
                handled = false;
                break;
        }
        if (handled) e.Handled = true;
    }

    private void OnDeactivated(object? sender, EventArgs e)
    {
        if (_keyboardEngaged) ReleaseKeyboardFocus();
    }

    private void OnIslandMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_mediaSeeking)
        {
            _mediaSeeking = false;
            Island.ReleaseMouseCapture();
            var position = Island.CommitMediaSeek();
            if (position is double milliseconds)
            {
                _ = _mediaManager?.SendAsync(QiyuMediaCommand.Seek, milliseconds);
            }
            if (!Island.MascotPinned)
            {
                Island.SetMascotExpression(QiyuMascotExpression.Happy);
            }
            _dragArmed = false;
            _dragging = false;
            return;
        }
        if (!_dragArmed) return;
        var cursor = MonitorService.CursorPixels();
        MovePress(cursor);
        if (!_dragArmed) return;
        var dragged = _dragging;
        _dragArmed = false;
        _dragging = false;
        Island.ReleaseMouseCapture();
        if (dragged)
        {
            var monitor = MonitorService.Current(_handle);
            var scale = monitor.Dpi / 96.0;
            var work = monitor.Work.ToDip(scale);
            var nearest = PanelBridge.NearestDock(
                work.X,
                work.Y,
                work.Width,
                work.Height,
                cursor.X / scale,
                cursor.Y / scale);
            if (nearest is uint dock)
            {
                _freePlacement = false;
                _dock = dock;
                QiyuSettingsStore.Dock = dock switch
                {
                    1 => "bottom",
                    2 => "left",
                    3 => "right",
                    _ => "top"
                };
                Island.SetDock(dock);
                PlaceOnCurrentMonitor();
            }
            else
            {
                PlaceFloating(monitor);
            }
            Island.FinishCompactDrag(Island.MainIslandContainsPoint(e.GetPosition(Island)));
        }
        else
        {
            var local = e.GetPosition(Island);
            EngageKeyboardFocus();
            Island.SetExpanded(true);
            if (_pressedExpanded) Island.HandleNonDragClick(local);
        }
        if (!Island.MascotPinned)
        {
            Island.SetMascotExpression(QiyuMascotExpression.Curious);
        }
    }

    private void OnIslandRightClick(object sender, MouseButtonEventArgs e)
    {
        if (!Island.ContainsPoint(e.GetPosition(Island))) return;
        e.Handled = true;
        OpenThemeEditor();
    }

    private void OpenThemeEditor()
    {
        if (_themeEditor is not null)
        {
            _themeEditor.Activate();
            return;
        }
        var editor = new ThemeEditorWindow(
            _activeTheme,
            theme =>
            {
                _activeTheme = theme;
                Island.SetPalette(theme.Palette);
            },
            theme =>
            {
                _activeTheme = theme;
                Island.SetPalette(theme.Palette);
            },
            theme =>
            {
                _activeTheme = theme;
                Island.SetPalette(theme.Palette);
            });
        editor.Closed += (_, _) => _themeEditor = null;
        _themeEditor = editor;
        editor.Show();
    }

    private void OpenTaskEntry()
    {
        var dialog = new TaskEntryWindow(this);
        if (dialog.ShowDialog() != true || dialog.Result is not { } result) return;
        _productivityManager?.AddTask(result.Title, result.DueAt);
    }

    private void SelectVisibleModule(int index)
    {
        var visible = Island.VisibleModules;
        if (index >= 0 && index < visible.Count) Island.SelectModule(visible[index]);
    }

    private void OpenModuleSettings()
    {
        if (_moduleSettingsWindow is not null)
        {
            _moduleSettingsWindow.Activate();
            return;
        }
        var preferences = QiyuSettingsStore.ModulePreferences;
        var window = new ModuleSettingsWindow(preferences, ApplyModulePreferences);
        window.Closed += (_, _) => _moduleSettingsWindow = null;
        _moduleSettingsWindow = window;
        window.Show();
    }

    private void ApplyModulePreferences(QiyuModulePreferences preferences)
    {
        QiyuSettingsStore.ModulePreferences = preferences;
        var value = QiyuSettingsStore.ModulePreferences;
        Island.ApplyModulePreferences(value);
        _clipboardManager?.SetMonitoringEnabled(value.IsEnabled(QiyuModule.Shelf));
        _mailManager?.SetModuleEnabled(value.IsEnabled(QiyuModule.Mail));
    }

    private void OpenMailAccount()
    {
        if (_mailAccountWindow is not null)
        {
            _mailAccountWindow.Activate();
            return;
        }
        var settings = QiyuSettingsStore.MailAccount;
        var hasPassword = !string.IsNullOrEmpty(
            WindowsMailCredentialStore.LoadPassword(settings.CredentialAccount));
        var window = new MailAccountWindow(
            settings,
            hasPassword,
            (value, password) =>
            {
                QiyuSettingsStore.MailAccount = value;
                if (!string.IsNullOrEmpty(password))
                {
                    WindowsMailCredentialStore.SavePassword(password, value.CredentialAccount);
                }
                _mailManager?.SettingsChanged();
                _permissionWindow?.RefreshAsync();
            },
            () =>
            {
                WindowsMailCredentialStore.DeletePassword(settings.CredentialAccount);
                QiyuSettingsStore.MailAccount = QiyuMailAccountSettings.Empty;
                _mailManager?.SettingsChanged();
                _permissionWindow?.RefreshAsync();
            },
            (value, password) => _mailManager?.TestConnectionAsync(value, password)
                ?? Task.FromResult<string?>("Mail manager unavailable."));
        window.Closed += (_, _) => _mailAccountWindow = null;
        _mailAccountWindow = window;
        window.Show();
    }

    private void CopyMailCode()
    {
        if (string.IsNullOrEmpty(_mailManager?.CurrentCode)) return;
        Clipboard.SetText(_mailManager.CurrentCode);
    }

    private void OpenSettings()
    {
        if (_settingsWindow is not null)
        {
            _settingsWindow.Activate();
            return;
        }
        var settings = new SettingsWindow(
            _activeTheme,
            _dock,
            QiyuSettingsStore.Scale,
            QiyuSettingsStore.ReduceMotionMode,
            QiyuSettingsStore.Mascot,
            QiyuSettingsStore.Language,
            QiyuSettingsStore.NotificationSettings,
            QiyuSettingsStore.WeatherCity,
            QiyuSettingsStore.CalendarEnabled,
            QiyuSettingsStore.WaterRemindersEnabled,
            QiyuSettingsStore.StandRemindersEnabled,
            _userVisible,
            theme =>
            {
                _activeTheme = theme;
                Island.SetPalette(theme.Palette);
            },
            dock =>
            {
                _freePlacement = false;
                _dock = dock;
                Island.SetDock(dock);
                PlaceOnCurrentMonitor();
            },
            _ => { },
            _ => Island.RefreshMotionPreference(),
            preference => Island.ApplyMascotPreference(preference),
            _ => { },
            _ =>
            {
                _notificationManager?.PublishSettingsChanged(userInitiated: true);
                _permissionWindow?.RefreshAsync();
            },
            ApplyDailySettingsChanged,
            () =>
            {
                _productivityManager?.SettingsChanged();
                _permissionWindow?.RefreshAsync();
            },
            OpenModuleSettings,
            OpenMailAccount,
            OpenPermissions,
            SetIslandVisible,
            OpenThemeEditor,
            () => OpenAbout());
        settings.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow = settings;
        settings.Show();
    }

    private void OpenPermissions()
    {
        if (_permissionWindow is not null)
        {
            _permissionWindow.Activate();
            _ = _permissionWindow.RefreshAsync();
            return;
        }
        var window = new PermissionCenterWindow(
            onOpenMailAccount: OpenMailAccount,
            onPermissionChanged: kind =>
            {
                switch (kind)
                {
                    case QiyuPermissionKind.Calendar:
                        _dailyManager?.SettingsChanged();
                        break;
                    case QiyuPermissionKind.ChatNotifications:
                        _notificationManager?.PublishSettingsChanged(userInitiated: false);
                        break;
                }
            });
        window.Closed += (_, _) => _permissionWindow = null;
        _permissionWindow = window;
        window.Show();
    }

    private async void ApplyDailySettingsChanged(bool calendarChanged)
    {
        if (calendarChanged && QiyuSettingsStore.CalendarEnabled)
        {
            await QiyuPermissionCenter.Shared.RequestIfNeededAsync(
                QiyuPermissionKind.Calendar);
        }
        _dailyManager?.SettingsChanged();
        if (_permissionWindow is { } permissionWindow)
        {
            await permissionWindow.RefreshAsync();
        }
    }

    private void OpenAbout(bool checkForUpdates = false)
    {
        if (_aboutWindow is not null)
        {
            _aboutWindow.Activate();
            if (checkForUpdates) _ = _aboutWindow.CheckForUpdatesAsync();
            return;
        }
        var about = new AboutWindow(DiagnosticsReport, DiagnosticBundle, RestartApplication);
        about.Closed += (_, _) => _aboutWindow = null;
        _aboutWindow = about;
        about.Show();
        if (checkForUpdates) _ = about.CheckForUpdatesAsync();
    }

    private string DiagnosticsReport() =>
        QiyuDiagnosticsService.Report(DiagnosticSnapshot());

    private byte[]? DiagnosticBundle() =>
        QiyuDiagnosticsService.Bundle(DiagnosticSnapshot());

    private QiyuDiagnosticSnapshot DiagnosticSnapshot()
    {
        return new QiyuDiagnosticSnapshot(
            _activeTheme.IsCustom ? "custom" : _activeTheme.Id,
            _dock switch
            {
                1 => "bottom",
                2 => "left",
                3 => "right",
                _ => "top"
            },
            QiyuSettingsStore.Scale,
            QiyuSettingsStore.ReduceMotionMode,
            QiyuSettingsStore.Mascot,
            QiyuSettingsStore.Language,
            _userVisible,
            string.Join(",", QiyuSettingsStore.ModulePreferences.VisibleModules.Select(module => module.Key())),
            QiyuSettingsStore.ModulePreferences.IsEnabled(QiyuModule.Shelf),
            QiyuSettingsStore.MailAccount.IsConfigured);
    }

    private void RestartApplication()
    {
        var executable = Environment.ProcessPath;
        if (executable is null) return;
        System.Diagnostics.Process.Start(executable);
        Application.Current.Shutdown();
    }

    private void SetIslandVisible(bool visible)
    {
        _userVisible = visible;
        _tray?.UpdateVisibility(visible);
        UpdateEffectiveVisibility();
    }

    private void SetSystemAvailable(bool available)
    {
        _systemAvailable = available;
        UpdateEffectiveVisibility();
    }

    private void UpdateEffectiveVisibility()
    {
        var visible = _userVisible && _systemAvailable;
        if (visible)
        {
            Show();
            Island.ResumeMascotAnimation();
            if (!_freePlacement) PlaceOnCurrentMonitor();
        }
        else
        {
            ReleaseKeyboardFocus();
            Island.SuspendMascotAnimation();
            Hide();
        }
    }

    private void ShowOnboarding()
    {
        if (_onboardingWindow is not null)
        {
            _onboardingWindow.Activate();
            return;
        }
        var onboarding = new OnboardingWindow(
            () => QiyuSettingsStore.OnboardingCompleted = true,
            OpenSettings,
            OpenPermissions);
        onboarding.Closed += (_, _) => _onboardingWindow = null;
        _onboardingWindow = onboarding;
        onboarding.Show();
    }

    private void RefreshOled()
    {
        if (Environment.GetEnvironmentVariable("QIYU_OLED_SHIFT") == "0")
        {
            Island.SetOledOffset(new QiyuOffset(0, 0));
            return;
        }
        var seconds = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
        Island.SetOledOffset(PanelBridge.OledOffset(seconds));
    }

    private void OnSystemParametersChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (string.IsNullOrEmpty(e.PropertyName) ||
            e.PropertyName == nameof(SystemParameters.ClientAreaAnimation))
        {
            Island.RefreshMotionPreference();
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        WindowsLaunchRecovery.Complete();
        SystemParameters.StaticPropertyChanged -= OnSystemParametersChanged;
        _monitorTimer?.Stop();
        _monitorTimer = null;
        _source?.RemoveHook(WndProc);
        _source = null;
        _keyboardEngaged = false;
        _themeEditor?.Close();
        _themeEditor = null;
        _settingsWindow?.Close();
        _settingsWindow = null;
        _onboardingWindow?.Close();
        _onboardingWindow = null;
        _aboutWindow?.Close();
        _aboutWindow = null;
        _moduleSettingsWindow?.Close();
        _moduleSettingsWindow = null;
        _mailAccountWindow?.Close();
        _mailAccountWindow = null;
        _permissionWindow?.Close();
        _permissionWindow = null;
        _tray?.Dispose();
        _tray = null;
        _mediaManager?.Dispose();
        _mediaManager = null;
        _notificationManager?.Dispose();
        _notificationManager = null;
        _bluetoothManager?.Dispose();
        _bluetoothManager = null;
        _telemetryManager?.Dispose();
        _telemetryManager = null;
        _dailyManager?.Dispose();
        _dailyManager = null;
        _sessionMonitor?.Dispose();
        _sessionMonitor = null;
        _productivityManager?.Dispose();
        _productivityManager = null;
        _clipboardManager?.Dispose();
        _clipboardManager = null;
        _mailManager?.Dispose();
        _mailManager = null;
    }

    private void RefreshMonitorIfNeeded()
    {
        if (_handle == IntPtr.Zero || _dragging || _dragArmed || _freePlacement) return;
        var monitor = MonitorService.Current(_handle).Monitor;
        if (_lastMonitor != monitor)
        {
            PlaceOnCurrentMonitor();
        }
    }

    private void PlaceFloating(MonitorSnapshot monitor)
    {
        var dpi = monitor.Dpi / 96.0;
        var work = monitor.Work.ToDip(dpi);
        var anchor = Island.PointToScreen(Island.CompactRect.TopLeft);
        var fit = PanelBridge.Floating(work, anchor.X / dpi, anchor.Y / dpi, _dock, _scale);
        _freePlacement = true;
        _dock = fit.Dock switch { "bottom" => 1u, "left" => 2u, "right" => 3u, _ => 0u };
        Island.SetDock(_dock);
        Island.SetFloatingShift(fit.ShiftX, fit.ShiftY);
        NativeWindow.MoveInPixels(_handle, fit.Window.X * dpi, fit.Window.Y * dpi);
    }

    private void PlaceOnCurrentMonitor()
    {
        if (_handle == IntPtr.Zero) return;
        var monitor = MonitorService.Current(_handle);
        _lastMonitor = monitor.Monitor;
        Island.SetFloatingShift(0, 0);
        var scale = monitor.Dpi / 96.0;
        var work = monitor.Work.ToDip(scale);
        var placement = PanelBridge.Load(work.X, work.Y, work.Width, work.Height, _dock, 0, _scale);
        Width = QiyuTokens.CanvasWidth * _scale;
        Height = QiyuTokens.CanvasHeight * _scale;
        NativeWindow.MoveInPixels(_handle, placement.Window.X * scale, placement.Window.Y * scale);
    }
}

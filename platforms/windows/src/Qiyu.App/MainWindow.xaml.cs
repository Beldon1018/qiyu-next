using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

namespace Qiyu.Next;

public partial class MainWindow : Window
{
    private HwndSource? _source;
    private IntPtr _handle;
    private System.Windows.Threading.DispatcherTimer? _monitorTimer;
    private IslandPosition _position = QiyuSettingsStore.Position;
    private double _scale = QiyuScale.Value;
    private uint _dock = DockSelection.Value;
    private bool _dragArmed;
    private bool _dragging;
    private bool _mediaSeeking;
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
        if (Environment.GetEnvironmentVariable("QIYU_DOCK") != null)
            _position = _position with { Floating = false };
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
        Island.OverviewVisibilityChanged += _telemetryManager.SetOverviewVisible;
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
            if (_dragArmed || !IsVisible) return;
            RefreshOled();
            Island.RefreshClock();
        };
        _monitorTimer.Start();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        RestorePlacement();
        _tray ??= new TrayController(
            () => Dispatcher.BeginInvoke(new Action(() => SetIslandVisible(!_userVisible))),
            () => Dispatcher.BeginInvoke(new Action(OpenSettings)),
            () => Dispatcher.BeginInvoke(new Action(OpenThemeEditor)),
            () => Dispatcher.BeginInvoke(new Action(() => OpenAbout(true))),
            () => Dispatcher.BeginInvoke(new Action(() => OpenAbout())),
            () => Dispatcher.BeginInvoke(new Action(() => Application.Current.Shutdown())));
        _tray.UpdateVisibility(_userVisible);
        _sessionMonitor?.Start();
        _productivityManager?.Start();
        _clipboardManager?.SetMonitoringEnabled(
            QiyuSettingsStore.ModulePreferences.IsEnabled(QiyuModule.Shelf));
        _mailManager?.SetModuleEnabled(
            QiyuSettingsStore.ModulePreferences.IsEnabled(QiyuModule.Mail));
        if (!QiyuSettingsStore.OnboardingCompleted && Environment.GetEnvironmentVariable("QIYU_SMOKE") != "1")
        {
            Dispatcher.BeginInvoke(new Action(ShowOnboarding));
        }
        if (Environment.GetEnvironmentVariable("QIYU_SMOKE") == "1")
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                var monitor = _handle == IntPtr.Zero
                    ? default
                    : MonitorService.Selected(_handle, _position.Display);
                var bounds = Island.CurrentIslandRect;
                var center = new Point(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2);
                var ok = _handle != IntPtr.Zero
                    && NativeWindow.HasNonActivatingStyle(_handle)
                    && AllowsTransparency && _source?.CompositionTarget?.BackgroundColor.A == 0
                    && NativeWindow.HasNoSystemBackdrop(_handle)
                    && WindowsSessionMonitor.SmokeTest()
                    && monitor.Work.Width > 0
                    && monitor.Dpi >= 96
                    && HitTestIsland(center) == NativeWindow.HtClient
                    && HitTestIsland(new Point(1, 1)) == NativeWindow.HtTransparent
                    && Island.Dock == _dock
                    && Island.CurrentIslandRect.Width > 0
                    && Island.VisibleModules.Count > 0
                    && SmokeSettings();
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
                Application.Current.Shutdown(ok ? 0 : 1);
            }));
        }
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _handle = new WindowInteropHelper(this).Handle;
        NativeWindow.ApplyNonActivatingStyle(_handle);
        NativeWindow.SetHideFromCapture(_handle, IslandUiPrefsStore.HideFromCapture);
        // The HWND covers the entire animation canvas. Only IslandCanvas paints its surface;
        // a system backdrop would fill the transparent area around the capsule as well.
        _source = HwndSource.FromHwnd(_handle);
        _source?.AddHook(WndProc);
        RestorePlacement();
    }

    private int HitTestIsland(Point point) => _dragging || Island.ContainsPoint(point)
        ? NativeWindow.HtClient : NativeWindow.HtTransparent;

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeWindow.WmNcHitTest)
        {
            var point = PointFromScreen(new Point(
                unchecked((short)(lParam.ToInt64() & 0xffff)),
                unchecked((short)((lParam.ToInt64() >> 16) & 0xffff))));
            handled = true;
            return new IntPtr(HitTestIsland(point));
        }

        if (msg == NativeWindow.WmDisplayChange || msg == NativeWindow.WmDpiChanged ||
            (msg == NativeWindow.WmSettingChange && wParam.ToInt32() == 47)) // SPI_SETWORKAREA
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!_dragArmed && IsVisible) RestorePlacement();
                if (msg == NativeWindow.WmDisplayChange) _settingsWindow?.RefreshDisplays();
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
        var monitor = MonitorService.At(_handle, cursor);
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
            Island.FinishCompactDrag(Island.MainIslandContainsPoint(e.GetPosition(Island)));
            if (IsVisible && _handle != IntPtr.Zero) RestorePlacement();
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
        if (e.Delta == 0) return;
        if (!Island.ShowingOverview && Island.CurrentModule == QiyuModule.Music)
        {
            _mediaManager?.AdjustSystemVolume(e.Delta > 0 ? 0.04 : -0.04);
        }
        else
        {
            Island.CycleModule(e.Delta < 0);
        }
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
        _dragThreshold = 4 * MonitorService.At(_handle, _dragCursor).Dpi / 96.0;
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

    private void ReleaseKeyboardFocus(bool collapse = true, bool restoreForeground = true)
    {
        if (!_keyboardEngaged) return;
        _keyboardEngaged = false;
        if (collapse) Island.SetExpanded(false);
        if (_handle != IntPtr.Zero) NativeWindow.ApplyNonActivatingStyle(_handle);
        NativeWindow.SetHideFromCapture(_handle, IslandUiPrefsStore.HideFromCapture);
        Keyboard.ClearFocus();
        if (restoreForeground && _previousForeground != _handle)
        {
            NativeWindow.RestoreForegroundWindow(_previousForeground);
        }
        _previousForeground = IntPtr.Zero;
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!_keyboardEngaged) return;
        if (e.Key == Key.OemComma && Keyboard.Modifiers == ModifierKeys.Control)
        {
            e.Handled = true;
            OpenSettings();
            return;
        }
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
        // The newly activated window (including Settings) already owns the foreground.
        if (_keyboardEngaged) ReleaseKeyboardFocus(restoreForeground: false);
    }

    private void OnIslandMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_mediaSeeking)
        {
            _mediaSeeking = false;
            Island.UpdateMediaSeek(e.GetPosition(Island));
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
            DropIsland(cursor);
            Island.FinishCompactDrag(Island.MainIslandContainsPoint(e.GetPosition(Island)));
        }
        else
        {
            var local = e.GetPosition(Island);
            if (_pressedExpanded && Island.SettingsContainsPoint(local))
            {
                OpenSettings();
                return;
            }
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
        OpenSettings();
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
                _settingsWindow?.SyncTheme(theme);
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

    private bool SmokeSettings()
    {
        OpenSettings();
        var settings = _settingsWindow;
        if (settings is not { IsVisible: true }) return false;
        settings.WindowState = WindowState.Minimized;
        OpenSettings();
        return _settingsWindow == settings && settings.WindowState == WindowState.Normal && settings.SmokeTest();
    }

    private void OpenSettings()
    {
        ReleaseKeyboardFocus(restoreForeground: false);
        if (_settingsWindow is null)
        {
            var settings = CreateSettingsWindow();
            if (Environment.GetEnvironmentVariable("QIYU_SMOKE") == "1")
            {
                settings.ShowActivated = false;
                settings.ShowInTaskbar = false;
                settings.Opacity = 0;
            }
            settings.Closed += (_, _) => _settingsWindow = null;
            _settingsWindow = settings;
        }
        var window = _settingsWindow;
        if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
        if (!window.IsVisible) window.Show();
        if (window.WindowState == WindowState.Normal) CenterSettings(window);
        if (window.ShowActivated)
        {
            NativeWindow.BringToFront(window);
        }
    }

    private SettingsWindow CreateSettingsWindow()
    {
        return new SettingsWindow(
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
            PositionChanged,
            ApplyScale,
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
            () => OpenAbout(),
            Island.SetFrameRateLimit,
            shape =>
            {
                Island.SetShape(shape);
                RestorePlacement();
            },
            skin => Island.SetSkin(skin),
            lyrics =>
            {
                Island.SetIslandLyrics(lyrics);
                RestorePlacement();
            });
    }

    private void ApplyScale(double scale)
    {
        _scale = scale;
        Island.SetScale(scale);
        RestorePlacement();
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
        if (_systemAvailable == available) return;
        _systemAvailable = available;
        UpdateEffectiveVisibility();
    }

    private void UpdateEffectiveVisibility()
    {
        var visible = _userVisible && _systemAvailable;
        if (visible)
        {
            Show();
            Island.RefreshClock();
            RefreshOled();
            Island.ResumeMascotAnimation();
            RestorePlacement();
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
        if (Environment.GetEnvironmentVariable("QIYU_OLED_SHIFT") != "1")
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
        if (_telemetryManager != null) Island.OverviewVisibilityChanged -= _telemetryManager.SetOverviewVisible;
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


}

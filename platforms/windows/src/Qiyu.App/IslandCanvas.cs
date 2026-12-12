using System.Globalization;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Media;

namespace Qiyu.Next;

public sealed class IslandCanvas : FrameworkElement
{
    private readonly double _scale = QiyuScale.Value;
    private QiyuPalette _palette = ThemeStore.Current.Palette;
    private QiyuOffset _oledOffset = new(0, 0);
    private uint _dock;
    private QiyuScene _collapsed = null!;
    private QiyuScene _expanded = null!;
    private QiyuScene _mascot = null!;
    private ImageSource? _mediaArtwork;
    private ImageSource? _notificationArtwork;
    private QiyuMediaSession? _mediaSession;
    private double? _mediaSeekPreviewMs;
    private QiyuNotificationSnapshot? _notificationSnapshot;
    private QiyuScene? _notificationScene;
    private QiyuWirelessSnapshot? _wirelessSnapshot;
    private QiyuScene? _wirelessScene;
    private QiyuTelemetrySnapshot? _telemetrySnapshot;
    private QiyuScene? _telemetryScene;
    private QiyuScene? _temporalScene;
    private QiyuDailySnapshot? _dailySnapshot;
    private QiyuScene? _todayScene;
    private QiyuProductivitySnapshot? _productivitySnapshot;
    private QiyuScene? _tasksScene;
    private QiyuScene? _focusScene;
    private QiyuShelfSnapshot? _shelfSnapshot;
    private QiyuScene? _shelfScene;
    private QiyuMailSnapshot? _mailSnapshot;
    private QiyuScene? _mailScene;
    private QiyuModulePreferences _modulePreferences = QiyuModulePreferences.Standard;
    private QiyuScene? _outgoingModule;
    private QiyuScene? _outgoingDetail;
    private QiyuModule _module = ModuleSelection.Value;
    private readonly Dictionary<QiyuModule, bool> _primaryState =
        Enum.GetValues<QiyuModule>().ToDictionary(module => module, _ => false);
    private QiyuMascotExpression _mascotExpression = MascotSelection.Value;
    private bool _mascotPinned = MascotSelection.IsPinned;
    private QiyuPanelPlacement _collapsedPlacement = null!;
    private QiyuPanelPlacement _expandedPlacement = null!;
    private double _progress;
    private double _target;
    private DateTime _animationStarted;
    private System.Windows.Threading.DispatcherTimer? _timer;
    private System.Windows.Threading.DispatcherTimer? _mascotTimer;
    private System.Windows.Threading.DispatcherTimer? _moduleTimer;
    private DateTime _moduleStarted;
    private double _moduleProgress = 1;
    private DateTime _mascotEpoch = DateTime.UtcNow;
    private bool _mascotPaused;
    private bool _reduceMotion = MotionPreferences.ReduceMotion;
    private System.Windows.Threading.DispatcherTimer? _hoverTimer;
    internal event Action<QiyuMediaCommand>? MediaCommandRequested;
    internal event Action? MediaMuteRequested;
    internal event Action? NotificationOpenRequested;
    internal event Action? NotificationDismissRequested;
    internal event Action? AddTaskRequested;
    internal event Action<string>? ToggleTaskRequested;
    internal event Action<string>? DeleteTaskRequested;
    internal event Action? FocusToggleRequested;
    internal event Action? FocusResetRequested;
    internal event Action<string>? CopyShelfItemRequested;
    internal event Action<string>? ToggleShelfPinRequested;
    internal event Action<string>? DeleteShelfItemRequested;
    internal event Action? ClearShelfRequested;
    internal event Action? RefreshMailRequested;
    internal event Action? CopyMailCodeRequested;

    public IslandCanvas()
    {
        _dock = DockSelection.Value;
        _modulePreferences = QiyuSettingsStore.ModulePreferences;
        _module = _modulePreferences.SelectedModule(ModuleSelection.Value);
        LoadDock(_dock);
        IsHitTestVisible = true;
        Focusable = true;
    }

    public uint Dock => _dock;
    internal QiyuModule CurrentModule => _module;
    internal IReadOnlyList<QiyuModule> VisibleModules => _modulePreferences.VisibleModules;
    internal bool IsModuleAnimating => _moduleTimer is not null;
    internal bool MascotPinned => _mascotPinned;

    public Rect CurrentIslandRect
    {
        get
        {
            var collapsed = ToRect(_collapsedPlacement.Island);
            var expanded = ToRect(_expandedPlacement.Island);
            return new Rect(
                Lerp(collapsed.X, expanded.X, _progress) + _oledOffset.X * _scale,
                Lerp(collapsed.Y, expanded.Y, _progress) + _oledOffset.Y * _scale,
                Lerp(collapsed.Width, expanded.Width, _progress),
                Lerp(collapsed.Height, expanded.Height, _progress));
        }
    }

    public bool ContainsPoint(Point point) =>
        MainIslandContainsPoint(point) ||
        (_progress < 0.2 && NotificationRect.Contains(point));

    internal bool MainIslandContainsPoint(Point point) => CurrentIslandRect.Contains(point);

    internal void SetPalette(QiyuPalette palette)
    {
        _palette = palette;
        InvalidateVisual();
    }

    internal void SetMediaArtwork(ImageSource? image)
    {
        _mediaArtwork = image;
        InvalidateVisual();
    }

    internal void ApplyNotificationSnapshot(QiyuNotificationSnapshot? snapshot)
    {
        _notificationSnapshot = snapshot;
        _notificationScene = snapshot is null
            ? null
            : SceneBridge.LoadNotification(_dock, snapshot);
        InvalidateVisual();
    }

    internal void SetNotificationArtwork(ImageSource? image)
    {
        _notificationArtwork = image;
        InvalidateVisual();
    }

    internal void ApplyWirelessSnapshot(QiyuWirelessSnapshot? snapshot)
    {
        _wirelessSnapshot = snapshot;
        _wirelessScene = snapshot is null
            ? null
            : SceneBridge.LoadWireless(_dock, snapshot);
        InvalidateVisual();
    }

    internal void ApplyTelemetrySnapshot(QiyuTelemetrySnapshot? snapshot)
    {
        _telemetrySnapshot = snapshot;
        _telemetryScene = snapshot is null
            ? null
            : SceneBridge.LoadTelemetry(_dock, snapshot);
        _temporalScene = snapshot is null
            ? null
            : SceneBridge.LoadTemporal(_dock, snapshot);
        InvalidateVisual();
    }

    internal void ApplyDailySnapshot(QiyuDailySnapshot? snapshot)
    {
        _dailySnapshot = snapshot;
        _todayScene = snapshot is null
            ? null
            : SceneBridge.LoadToday(_dock, snapshot);
        InvalidateVisual();
    }

    internal void ApplyProductivitySnapshot(QiyuProductivitySnapshot? snapshot)
    {
        _productivitySnapshot = snapshot;
        _tasksScene = snapshot is null ? null : SceneBridge.LoadTasks(_dock, snapshot);
        _focusScene = snapshot is null ? null : SceneBridge.LoadFocus(_dock, snapshot);
        InvalidateVisual();
    }

    internal void ApplyShelfSnapshot(QiyuShelfSnapshot? snapshot)
    {
        _shelfSnapshot = snapshot;
        _shelfScene = snapshot is null ? null : SceneBridge.LoadShelf(_dock, snapshot);
        InvalidateVisual();
    }

    internal void ApplyMailSnapshot(QiyuMailSnapshot? snapshot)
    {
        _mailSnapshot = snapshot;
        _mailScene = snapshot is null ? null : SceneBridge.LoadMail(_dock, snapshot);
        InvalidateVisual();
    }

    internal void ApplyModulePreferences(QiyuModulePreferences preferences)
    {
        _modulePreferences = preferences.Normalized();
        StopModuleTimer();
        _outgoingModule = null;
        _outgoingDetail = null;
        _moduleProgress = 1;
        _module = _modulePreferences.SelectedModule(_module);
        _expanded = SceneForModule(_module);
        InvalidateVisual();
    }

    internal void SetOledOffset(QiyuOffset offset)
    {
        if (Math.Abs(offset.X - _oledOffset.X) < 0.0001 &&
            Math.Abs(offset.Y - _oledOffset.Y) < 0.0001)
        {
            return;
        }
        _oledOffset = offset;
        InvalidateVisual();
    }

    public void SetDock(uint dock)
    {
        if (_dock == dock) return;
        _dock = dock;
        StopModuleTimer();
        _outgoingModule = null;
        _outgoingDetail = null;
        _moduleProgress = 1;
        LoadDock(dock);
        InvalidateVisual();
    }

    public void CollapseNow()
    {
        CancelHoverIntent();
        _timer?.Stop();
        _timer = null;
        StopModuleTimer();
        _outgoingModule = null;
        _outgoingDetail = null;
        _moduleProgress = 1;
        StopMascotTimer();
        _target = 0;
        _progress = 0;
        InvalidateVisual();
    }

    public void SetExpanded(bool expanded)
    {
        CancelHoverIntent();
        var target = expanded ? 1.0 : 0.0;
        if (Math.Abs(target - _target) < 0.0001)
        {
            return;
        }

        _target = target;
        _timer?.Stop();
        _timer = null;
        if (expanded)
        {
            if (!_mascotPinned)
            {
                SetMascotExpression(QiyuMascotExpression.Curious);
            }
        }
        else if (!_mascotPinned)
        {
            SetMascotExpression(QiyuMascotExpression.Idle);
        }

        if (_reduceMotion)
        {
            _progress = target;
            if (expanded)
            {
                RefreshMascot(0);
            }
            else
            {
                StopMascotTimer();
            }
            InvalidateVisual();
            return;
        }

        var start = _progress;
        _animationStarted = DateTime.UtcNow;
        var baseDuration = expanded ? QiyuTokens.ExpandMs : QiyuTokens.CollapseMs;
        var duration = MotionBridge.RetargetDuration(baseDuration, start, target);
        var easing = expanded ? QiyuTokens.ExpandEasing : QiyuTokens.CollapseEasing;
        if (expanded)
        {
            StartMascotTimer();
        }
        _timer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(QiyuTokens.FrameIntervalMs)
        };
        _timer.Tick += (_, _) =>
        {
            var elapsed = (DateTime.UtcNow - _animationStarted).TotalMilliseconds;
            _progress = MotionBridge.Value(start, target, _animationStarted, duration, easing, false);
            InvalidateVisual();
            if (elapsed >= duration)
            {
                _progress = target;
                _timer?.Stop();
                _timer = null;
                if (_target == 0)
                {
                    StopMascotTimer();
                }
            }
        };
        _timer.Start();
    }

    internal void RequestExpanded(bool expanded)
    {
        if (!expanded)
        {
            CancelHoverIntent();
            SetExpanded(false);
            return;
        }
        if (Math.Abs(_target - 1) < 0.0001)
        {
            CancelHoverIntent();
            return;
        }
        if (_progress > 0.001 || _reduceMotion)
        {
            CancelHoverIntent();
            SetExpanded(true);
            return;
        }
        if (_hoverTimer is not null) return;
        _hoverTimer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(QiyuTokens.HoverIntentMs)
        };
        _hoverTimer.Tick += (_, _) =>
        {
            CancelHoverIntent();
            SetExpanded(true);
        };
        _hoverTimer.Start();
    }

    internal void SelectModule(QiyuModule module, bool animated = true)
    {
        if (_module == module) return;
        var outgoing = _expanded;
        var outgoingDetail = DetailScene(_module);
        _module = module;
        var incoming = SceneForModule(_module);
        if (animated && !_reduceMotion && _progress > 0.9)
        {
            _outgoingModule = outgoing;
            _outgoingDetail = outgoingDetail;
            _expanded = incoming;
            _moduleProgress = 0;
            StartModuleTimer();
        }
        else
        {
            StopModuleTimer();
            _outgoingModule = null;
            _outgoingDetail = null;
            _moduleProgress = 1;
            _expanded = incoming;
        }
        InvalidateVisual();
    }

    internal void CycleModule(bool forward = true)
    {
        SelectModule(_module.Next(_modulePreferences.VisibleModules, forward));
    }

    internal void TogglePrimaryAction()
    {
        if (_module == QiyuModule.Music && _mediaSession is not null)
        {
            MediaCommandRequested?.Invoke(QiyuMediaCommand.Toggle);
            return;
        }
        if (_module == QiyuModule.Focus && _productivitySnapshot is not null)
        {
            FocusToggleRequested?.Invoke();
            return;
        }
        if (_module == QiyuModule.Tasks && _productivitySnapshot is not null)
        {
            AddTaskRequested?.Invoke();
            return;
        }
        if (_module == QiyuModule.Shelf &&
            _shelfSnapshot?.Items.FirstOrDefault() is { } shelfItem)
        {
            CopyShelfItemRequested?.Invoke(shelfItem.Id);
            return;
        }
        if (_module == QiyuModule.Mail)
        {
            if (_mailSnapshot?.VerificationCode is not null)
            {
                CopyMailCodeRequested?.Invoke();
            }
            else
            {
                RefreshMailRequested?.Invoke();
            }
            return;
        }
        var updated = !_primaryState.GetValueOrDefault(_module);
        _primaryState[_module] = updated;
        var outgoing = _expanded;
        _expanded = SceneForModule(_module);
        if (!_reduceMotion && _progress > 0.9)
        {
            _outgoingModule = outgoing;
            _moduleProgress = 0;
            StartModuleTimer();
        }
        InvalidateVisual();
    }

    internal bool PrimaryActive(QiyuModule module) =>
        module == QiyuModule.Music && _mediaSession is not null
            ? _mediaSession.State == "playing"
            : module == QiyuModule.Focus && _productivitySnapshot is not null
                ? _productivitySnapshot.Focus.Phase is "focus" or "break"
                : _primaryState.GetValueOrDefault(module);

    internal void ApplyMediaSession(QiyuMediaSession? session)
    {
        var previous = _mediaSession;
        _mediaSession = session;
        if (_module != QiyuModule.Music) return;
        if (_mediaSeekPreviewMs is not null) return;
        var outgoing = _expanded;
        var incoming = SceneForModule(QiyuModule.Music);
        var metadataChanged = previous?.Id != session?.Id ||
            previous?.Title != session?.Title ||
            previous?.Artist != session?.Artist;
        if (metadataChanged && !_reduceMotion && _progress > 0.9)
        {
            _outgoingModule = outgoing;
            _expanded = incoming;
            _moduleProgress = 0;
            StartModuleTimer();
        }
        else
        {
            _expanded = incoming;
        }
        InvalidateVisual();
    }

    internal bool TryBeginMediaSeek(Point point)
    {
        if (MediaSeekPosition(point, true) is not { } position) return false;
        _mediaSeekPreviewMs = position;
        _expanded = SceneForModule(QiyuModule.Music);
        InvalidateVisual();
        return true;
    }

    internal void UpdateMediaSeek(Point point)
    {
        if (_mediaSeekPreviewMs is null ||
            MediaSeekPosition(point, false) is not { } position)
        {
            return;
        }
        _mediaSeekPreviewMs = position;
        _expanded = SceneForModule(QiyuModule.Music);
        InvalidateVisual();
    }

    internal double? CommitMediaSeek()
    {
        var position = _mediaSeekPreviewMs;
        _mediaSeekPreviewMs = null;
        _expanded = SceneForModule(QiyuModule.Music);
        InvalidateVisual();
        return position;
    }

    internal void HandleNonDragClick(Point point)
    {
        foreach (var module in _modulePreferences.VisibleModules)
        {
            if (ElementContains(module.Key(), point, 24))
            {
                SelectModule(module);
                return;
            }
        }
        if (_module == QiyuModule.Tasks && _productivitySnapshot is not null)
        {
            if (ElementContains("task-add-hit", point, 30))
            {
                AddTaskRequested?.Invoke();
                return;
            }
            for (var index = 0; index < Math.Min(5, _productivitySnapshot.Tasks.Count); index++)
            {
                var task = _productivitySnapshot.Tasks[index];
                if (ElementContains($"task-delete-{index}", point, 28))
                {
                    DeleteTaskRequested?.Invoke(task.Id);
                    return;
                }
                if (ElementContains($"task-toggle-{index}", point, 32))
                {
                    ToggleTaskRequested?.Invoke(task.Id);
                    return;
                }
            }
        }
        if (_module == QiyuModule.Focus && _productivitySnapshot is not null)
        {
            if (ElementContains("focus-toggle-hit", point, 38) ||
                ElementContains("focus-toggle", point, 38))
            {
                FocusToggleRequested?.Invoke();
                return;
            }
            if (ElementContains("focus-reset-hit", point, 32))
            {
                FocusResetRequested?.Invoke();
                return;
            }
        }
        if (_module == QiyuModule.Shelf && _shelfSnapshot is not null)
        {
            if (ElementContains("shelf-clear-hit", point, 28))
            {
                ClearShelfRequested?.Invoke();
                return;
            }
            for (var index = 0; index < Math.Min(5, _shelfSnapshot.Items.Count); index++)
            {
                var item = _shelfSnapshot.Items[index];
                if (ElementContains($"shelf-pin-{index}", point, 28))
                {
                    ToggleShelfPinRequested?.Invoke(item.Id);
                    return;
                }
                if (ElementContains($"shelf-delete-{index}", point, 28))
                {
                    DeleteShelfItemRequested?.Invoke(item.Id);
                    return;
                }
                if (ElementContains($"shelf-copy-{index}", point, 32))
                {
                    CopyShelfItemRequested?.Invoke(item.Id);
                    return;
                }
            }
        }
        if (_module == QiyuModule.Mail && _mailSnapshot is not null)
        {
            if (ElementContains("mail-refresh-hit", point, 28))
            {
                RefreshMailRequested?.Invoke();
                return;
            }
            if (ElementContains("mail-copy-code-hit", point, 30))
            {
                CopyMailCodeRequested?.Invoke();
                return;
            }
        }
        if (_module != QiyuModule.Music || _mediaSession is null) return;
        if (ElementContains("media-toggle", point, 34) ||
            ElementContains("media-toggle-right", point, 34))
        {
            MediaCommandRequested?.Invoke(QiyuMediaCommand.Toggle);
        }
        else if (ElementContains("media-volume", point, 28))
        {
            MediaMuteRequested?.Invoke();
        }
        else if (ElementContains("media-previous", point, 28))
        {
            MediaCommandRequested?.Invoke(QiyuMediaCommand.Previous);
        }
        else if (ElementContains("media-next", point, 28))
        {
            MediaCommandRequested?.Invoke(QiyuMediaCommand.Next);
        }
    }

    internal bool IsNotificationAction(Point point) =>
        _progress < 0.2 && NotificationRect.Contains(point);

    internal void HandleNotificationClick(Point point)
    {
        if (_notificationScene?.Elements.FirstOrDefault(element =>
                element.Id == "notification-dismiss-hit") is { } dismiss &&
            ElementScreenRect(dismiss).Contains(point))
        {
            NotificationDismissRequested?.Invoke();
            return;
        }
        if (_notificationScene?.Elements.Any(element =>
                element.Id == "notification-surface") == true)
        {
            NotificationOpenRequested?.Invoke();
        }
    }

    internal IReadOnlyList<IslandAccessibilityActionInfo> AccessibilityActionInfos()
    {
        var actions = new List<IslandAccessibilityActionInfo>();
        if (_progress < 0.35) return actions;
        foreach (var module in _modulePreferences.VisibleModules)
        {
            if (AccessibilityRect(module.Key(), 0) is not { } bounds) continue;
            actions.Add(new IslandAccessibilityActionInfo(
                module.Title(),
                _module == module ? L10n.T("Selected") : null,
                bounds,
                () => SelectModule(module)));
        }
        if (AccessibilityRect("main-title", 34) is { } primaryBounds)
        {
            actions.Add(new IslandAccessibilityActionInfo(
                L10n.T("Primary action"),
                _module.Title(),
                primaryBounds,
                TogglePrimaryAction));
        }
        return actions;
    }

    protected override AutomationPeer OnCreateAutomationPeer() =>
        new IslandCanvasAutomationPeer(this);

    private Rect? AccessibilityRect(string id, double minimumHeight)
    {
        var candidates = (DetailScene(_module)?.Elements ?? new List<QiyuElement>())
            .Concat(_expanded.Elements);
        var element = candidates.FirstOrDefault(candidate => candidate.Id == id);
        if (element is null) return null;
        var origin = PointToScreen(new Point(
            element.X * _scale + _oledOffset.X * _scale,
            element.Y * _scale + _oledOffset.Y * _scale));
        var extent = PointToScreen(new Point(
            (element.X + Math.Max(1, element.Width)) * _scale + _oledOffset.X * _scale,
            (element.Y + Math.Max(minimumHeight, element.Height)) * _scale +
            _oledOffset.Y * _scale));
        return new Rect(origin, extent);
    }

    internal void RefreshMotionPreference()
    {
        var updated = MotionPreferences.ReduceMotion;
        if (updated == _reduceMotion) return;
        _reduceMotion = updated;
        if (updated)
        {
            CancelHoverIntent();
            _timer?.Stop();
            _timer = null;
            _progress = _target;
            StopModuleTimer();
            _outgoingModule = null;
            _outgoingDetail = null;
            _moduleProgress = 1;
            StopMascotTimer();
            RefreshMascot(0);
        }
        else if (_progress > 0.001)
        {
            StartMascotTimer();
        }
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        drawingContext.PushTransform(new ScaleTransform(_scale, _scale));
        drawingContext.PushTransform(new TranslateTransform(_oledOffset.X, _oledOffset.Y));
        if (_progress < 0.999)
        {
            DrawScene(
                drawingContext,
                _collapsed,
                1 - _progress,
                _palette,
                _mediaArtwork,
                _notificationArtwork);
            if (_notificationScene is not null && _progress < 0.2)
            {
                DrawScene(
                    drawingContext,
                    _notificationScene,
                    1 - _progress / 0.2,
                    _palette,
                    _mediaArtwork,
                    _notificationArtwork);
            }
        }
        if (_progress > 0.001)
        {
            if (_outgoingModule is not null && _moduleProgress < 0.999)
            {
                DrawScene(
                    drawingContext,
                    _outgoingModule,
                    _progress * (1 - _moduleProgress),
                    _palette,
                    _mediaArtwork,
                    _notificationArtwork);
                if (_outgoingDetail is not null)
                {
                    DrawScene(
                        drawingContext,
                        _outgoingDetail,
                        _progress * (1 - _moduleProgress),
                        _palette,
                        _mediaArtwork,
                        _notificationArtwork);
                }
                DrawScene(
                    drawingContext,
                    _expanded,
                    _progress * _moduleProgress,
                    _palette,
                    _mediaArtwork,
                    _notificationArtwork);
                if (DetailScene(_module) is { } detail)
                {
                    DrawScene(
                        drawingContext,
                        detail,
                        _progress * _moduleProgress,
                        _palette,
                        _mediaArtwork,
                        _notificationArtwork);
                }
            }
            else
            {
                DrawScene(
                    drawingContext,
                    _expanded,
                    _progress,
                    _palette,
                    _mediaArtwork,
                    _notificationArtwork);
                if (DetailScene(_module) is { } detail)
                {
                    DrawScene(
                        drawingContext,
                        detail,
                        _progress,
                        _palette,
                        _mediaArtwork,
                        _notificationArtwork);
                }
            }
            var railScene = _wirelessSnapshot?.Devices.Any(device => device.Connected) == true
                ? _wirelessScene
                : _telemetryScene;
            if (railScene is not null)
            {
                DrawScene(
                    drawingContext,
                    railScene,
                    _progress,
                    _palette,
                    _mediaArtwork,
                    _notificationArtwork);
            }
            if (_module == QiyuModule.Today && _todayScene is not null)
            {
                DrawScene(
                    drawingContext,
                    _todayScene,
                    _progress,
                    _palette,
                    _mediaArtwork,
                    _notificationArtwork);
            }
            if (_temporalScene is not null)
            {
                DrawScene(
                    drawingContext,
                    _temporalScene,
                    _progress,
                    _palette,
                    _mediaArtwork,
                    _notificationArtwork);
            }
            DrawScene(
                drawingContext,
                _mascot,
                _progress,
                _palette,
                _mediaArtwork,
                _notificationArtwork);
        }
        drawingContext.Pop();
        drawingContext.Pop();
    }

    private void LoadDock(uint dock)
    {
        _collapsed = SceneBridge.Load(false, dock);
        _expanded = SceneForModule(_module);
        _notificationScene = _notificationSnapshot is null
            ? null
            : SceneBridge.LoadNotification(dock, _notificationSnapshot);
        _wirelessScene = _wirelessSnapshot is null
            ? null
            : SceneBridge.LoadWireless(dock, _wirelessSnapshot);
        _telemetryScene = _telemetrySnapshot is null
            ? null
            : SceneBridge.LoadTelemetry(dock, _telemetrySnapshot);
        _temporalScene = _telemetrySnapshot is null
            ? null
            : SceneBridge.LoadTemporal(dock, _telemetrySnapshot);
        _todayScene = _dailySnapshot is null
            ? null
            : SceneBridge.LoadToday(dock, _dailySnapshot);
        _tasksScene = _productivitySnapshot is null
            ? null
            : SceneBridge.LoadTasks(dock, _productivitySnapshot);
        _focusScene = _productivitySnapshot is null
            ? null
            : SceneBridge.LoadFocus(dock, _productivitySnapshot);
        _shelfScene = _shelfSnapshot is null
            ? null
            : SceneBridge.LoadShelf(dock, _shelfSnapshot);
        _mailScene = _mailSnapshot is null
            ? null
            : SceneBridge.LoadMail(dock, _mailSnapshot);
        RefreshMascot(0);
        _collapsedPlacement = PanelBridge.Load(0, 0, QiyuTokens.CanvasWidth * _scale, QiyuTokens.CanvasHeight * _scale, dock, 0, _scale);
        _expandedPlacement = PanelBridge.Load(0, 0, QiyuTokens.CanvasWidth * _scale, QiyuTokens.CanvasHeight * _scale, dock, 1, _scale);
    }

    internal void SetMascotExpression(QiyuMascotExpression expression)
    {
        if (_mascotPinned) return;
        if (_mascotExpression == expression) return;
        _mascotExpression = expression;
        _mascotEpoch = DateTime.UtcNow;
        RefreshMascot(0);
        InvalidateVisual();
    }

    internal void ApplyMascotPreference(QiyuMascotPreference preference)
    {
        if (MascotSelection.EnvironmentPinned) return;
        _mascotPinned = preference != QiyuMascotPreference.Adaptive;
        _mascotExpression = MascotSelection.ExpressionFor(preference) ?? QiyuMascotExpression.Idle;
        _mascotEpoch = DateTime.UtcNow;
        RefreshMascot(0);
        InvalidateVisual();
    }

    public void SuspendMascotAnimation()
    {
        _mascotPaused = true;
        StopMascotTimer();
    }

    public void ResumeMascotAnimation()
    {
        _mascotPaused = false;
        if (_progress > 0.001)
        {
            StartMascotTimer();
        }
    }

    private void StartMascotTimer()
    {
        if (_reduceMotion || _mascotPaused || _mascotTimer is not null) return;
        _mascotEpoch = DateTime.UtcNow;
        _mascotTimer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(QiyuTokens.FrameIntervalMs)
        };
        _mascotTimer.Tick += (_, _) =>
        {
            if (_progress <= 0.001 && _target <= 0.001)
            {
                StopMascotTimer();
                return;
            }
            RefreshMascot((DateTime.UtcNow - _mascotEpoch).TotalSeconds);
            InvalidateVisual();
        };
        _mascotTimer.Start();
    }

    private void StartModuleTimer()
    {
        StopModuleTimer();
        _moduleStarted = DateTime.UtcNow;
        var duration = QiyuTokens.ModuleSwitchMs;
        var easing = QiyuTokens.ModuleEasing;
        _moduleTimer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(QiyuTokens.FrameIntervalMs)
        };
        _moduleTimer.Tick += (_, _) =>
        {
            _moduleProgress = MotionBridge.Value(0, 1, _moduleStarted, duration, easing, false);
            InvalidateVisual();
            if ((DateTime.UtcNow - _moduleStarted).TotalMilliseconds >= duration)
            {
                _moduleProgress = 1;
                _outgoingModule = null;
                _outgoingDetail = null;
                StopModuleTimer();
            }
        };
        _moduleTimer.Start();
    }

    private void StopModuleTimer()
    {
        _moduleTimer?.Stop();
        _moduleTimer = null;
    }

    private void StopMascotTimer()
    {
        _mascotTimer?.Stop();
        _mascotTimer = null;
    }

    private void CancelHoverIntent()
    {
        _hoverTimer?.Stop();
        _hoverTimer = null;
    }

    private void RefreshMascot(double seconds)
    {
        _mascot = SceneBridge.LoadMascot(_dock, _mascotExpression, seconds);
    }

    private QiyuScene? DetailScene(QiyuModule module) => module switch
    {
        QiyuModule.Tasks => _tasksScene,
        QiyuModule.Focus => _focusScene,
        QiyuModule.Shelf => _shelfScene,
        QiyuModule.Mail => _mailScene,
        _ => null
    };

    private QiyuScene SceneForModule(QiyuModule module)
    {
        if (module == QiyuModule.Music && _mediaSession is { } media)
        {
            var displayed = _mediaSeekPreviewMs is { } position
                ? media with { PositionMs = position }
                : media;
            if (SceneBridge.LoadMedia(_dock, displayed, _modulePreferences) is { } mediaScene)
            {
                return mediaScene;
            }
        }
        return SceneBridge.Load(
            true,
            _dock,
            module,
            _primaryState.GetValueOrDefault(module),
            _modulePreferences);
    }

    private double? MediaSeekPosition(Point point, bool requiresHit)
    {
        if (_module != QiyuModule.Music ||
            _mediaSession is not { DurationMs: > 0 } session)
        {
            return null;
        }
        var track = _expanded.Elements.FirstOrDefault(element =>
            element.Id == "media-progress-track");
        if (track is null) return null;
        var x = track.X * _scale + _oledOffset.X * _scale;
        var y = track.Y * _scale + _oledOffset.Y * _scale;
        var width = Math.Max(1, track.Width * _scale);
        var height = Math.Max(24, track.Height) * _scale;
        if (requiresHit && !new Rect(x - 8, y - 10, width + 16, height + 20).Contains(point))
        {
            return null;
        }
        var ratio = Math.Clamp((point.X - x) / width, 0, 1);
        return ratio * session.DurationMs;
    }

    private bool ElementContains(string id, Point point, double minimumSize)
    {
        var candidates = (DetailScene(_module)?.Elements ?? new List<QiyuElement>())
            .Concat(_expanded.Elements);
        var element = candidates.FirstOrDefault(candidate => candidate.Id == id);
        if (element is null) return false;
        var width = Math.Max(minimumSize, element.Width) * _scale;
        var height = Math.Max(minimumSize, element.Height) * _scale;
        var x = element.X * _scale + _oledOffset.X * _scale -
            (width - element.Width * _scale) / 2;
        var y = element.Y * _scale + _oledOffset.Y * _scale -
            (height - element.Height * _scale) / 2;
        return new Rect(x, y, width, height).Contains(point);
    }

    private Rect NotificationRect
    {
        get
        {
            var element = _notificationScene?.Elements.FirstOrDefault(candidate =>
                candidate.Id == "notification-surface");
            return element is null ? Rect.Empty : ElementScreenRect(element);
        }
    }

    private Rect ElementScreenRect(QiyuElement element) => new(
        element.X * _scale + _oledOffset.X * _scale,
        element.Y * _scale + _oledOffset.Y * _scale,
        element.Width * _scale,
        element.Height * _scale);

    private static void DrawScene(
        DrawingContext dc,
        QiyuScene scene,
        double alpha,
        QiyuPalette palette,
        ImageSource? artwork,
        ImageSource? notificationArtwork)
    {
        foreach (var element in scene.Elements)
        {
            var color = RoleColor(element.Role, palette);
            color.A = (byte)Math.Clamp(element.Opacity * alpha * 255, 0, 255);
            var brush = new SolidColorBrush(color);
            switch (element.Kind)
            {
                case "rect":
                {
                    var rect = new Rect(element.X, element.Y, element.Width, element.Height);
                    if (element.Shadow)
                    {
                        var shadow = color;
                        shadow.A = (byte)Math.Clamp(color.A * 0.28, 0, 255);
                        var shadowRect = rect;
                        shadowRect.Inflate(5, 5);
                        dc.DrawRoundedRectangle(
                            new SolidColorBrush(shadow),
                            null,
                            shadowRect,
                            element.Radius + 5,
                            element.Radius + 5);
                    }
                    dc.DrawRoundedRectangle(brush, element.StrokeWidth > 0
                        ? new Pen(brush, element.StrokeWidth)
                        : null, rect, element.Radius, element.Radius);
                    break;
                }
                case "circle":
                    dc.DrawEllipse(brush, null,
                        new Point(element.X + element.Width / 2, element.Y + element.Height / 2),
                        element.Width / 2, element.Height / 2);
                    break;
                case "line":
                    dc.DrawRectangle(brush, null,
                        new Rect(element.X, element.Y, element.Width, Math.Max(element.Height, element.StrokeWidth)));
                    break;
                case "path":
                    if (element.Points is { Count: > 0 } points)
                    {
                        var geometry = new StreamGeometry();
                        using (var context = geometry.Open())
                        {
                            context.BeginFigure(
                                new Point(element.X + points[0][0], element.Y + points[0][1]),
                                element.StrokeWidth <= 0,
                                element.Closed);
                            for (var i = 1; i < points.Count; i++)
                            {
                                context.LineTo(
                                    new Point(element.X + points[i][0], element.Y + points[i][1]),
                                    true,
                                    false);
                            }
                        }
                        var pen = element.StrokeWidth > 0
                            ? new Pen(brush, element.StrokeWidth)
                            {
                                StartLineCap = PenLineCap.Round,
                                EndLineCap = PenLineCap.Round,
                                LineJoin = PenLineJoin.Round
                            }
                            : null;
                        dc.DrawGeometry(element.StrokeWidth <= 0 ? brush : null, pen, geometry);
                    }
                    break;
                case "image":
                    var image = element.ImageRef == "notification-icon"
                        ? notificationArtwork
                        : artwork;
                    if (image is null) break;
                    var imageRect = new Rect(
                        element.X,
                        element.Y,
                        element.Width,
                        element.Height);
                    dc.PushClip(new RectangleGeometry(
                        imageRect,
                        element.Radius,
                        element.Radius));
                    dc.PushOpacity(element.Opacity * alpha);
                    dc.DrawImage(image, imageRect);
                    dc.Pop();
                    dc.Pop();
                    break;
                case "text":
                    DrawText(dc, element, brush);
                    break;
            }
        }
    }

    private static void DrawText(DrawingContext dc, QiyuElement element, Brush brush)
    {
        if (string.IsNullOrEmpty(element.Text)) return;

        var formatted = new FormattedText(
            element.Text,
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            QiyuFonts.Typeface,
            element.FontSize,
            brush,
            VisualTreeHelper.GetDpi(new DrawingVisual()).PixelsPerDip)
        {
            MaxTextWidth = Math.Max(1, element.Width),
            MaxTextHeight = Math.Max(1, element.Height),
            TextAlignment = element.Align == "center"
                ? TextAlignment.Center
                : element.Align == "right" ? TextAlignment.Right : TextAlignment.Left
        };
        dc.DrawText(formatted, new Point(element.X, element.Y));
    }

    private static Rect ToRect(QiyuRect rect) => new(rect.X, rect.Y, rect.Width, rect.Height);

    private static double Lerp(double a, double b, double t) => a + (b - a) * t;

    private static Color RoleColor(string role, QiyuPalette palette) => role switch
    {
        "surface" => palette.Surface,
        "surface.raised" => palette.SurfaceRaised,
        "rim" => palette.Rim,
        "text.primary" => palette.TextPrimary,
        "text.secondary" => palette.TextSecondary,
        "accent" => palette.Accent,
        "success" => palette.Success,
        "warning" => palette.Warning,
        "danger" => palette.Danger,
        _ => palette.TextSecondary
    };
}

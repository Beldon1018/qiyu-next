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
    private string? _hoveredControl;
    private QiyuGlance? _glance;
    private bool _compactPlaying;
    private QiyuScene? _previousGlance;
    private DateTime _activityStart;
    private double _activityProgress = 1;
    private QiyuWirelessDevice? _headsetNotice;
    private readonly System.Windows.Threading.DispatcherTimer _headsetExpiry = new()
    {
        Interval = TimeSpan.FromMilliseconds(QiyuTokens.HeadsetNoticeMs)
    };
    private ImageSource? _dragArtwork;
    private bool _dragging;
    private bool _awaitingPointerExit;

    internal Rect CompactRect
    {
        get
        {
            var rect = ToRect(_collapsedPlacement.Island);
            rect.Offset(_oledOffset.X * _scale, _oledOffset.Y * _scale);
            return rect;
        }
    }

    internal bool ArmPress()
    {
        CancelHoverIntent();
        _awaitingPointerExit = false;
        _timer?.Stop();
        _timer = null;
        _target = _progress;
        return _progress > 0.8;
    }

    internal void BeginCompactDrag()
    {
        _dragging = true;
        _dragArtwork = _mediaArtwork;
        UpdateHover(null);
        SuspendMascotAnimation();
        CollapseNow();
    }

    internal void FinishCompactDrag(bool underPointer)
    {
        _awaitingPointerExit = underPointer;
        _dragging = false;
        _dragArtwork = null;
        RefreshGlance();
        ResumeMascotAnimation();
        InvalidateVisual();
    }
    private bool _outgoingOverview;
    internal bool ShowingOverview { get; private set; }
    private double? _barSeconds;
    private string _clockText = DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture);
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
    private QiyuModule _module;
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
    private QiyuPageInsets _resizeStart;
    private QiyuPageInsets TargetInsets => ShowingOverview ? default :
        (DetailScene(_module) ?? _expanded).PageInsets ?? default;
    private QiyuPageInsets PageInsets => _resizeStart.Interpolate(TargetInsets, _moduleProgress);
    private Vector _floatingShift;
    private double PageOriginX => _oledOffset.X + _floatingShift.X;
    private double NoticeOriginY => _oledOffset.Y + _floatingShift.Y;
    private double PageTranslationY
    {
        get
        {
            var inset = PageInsets;
            var shift = _floatingShift.Y;
            return inset.Top + Math.Max(0, shift - inset.Top) + Math.Min(0, shift + inset.Bottom);
        }
    }
    private double PageOriginY => _oledOffset.Y + PageTranslationY;

    internal void SetFloatingShift(double x, double y)
    {
        _floatingShift = new Vector(x, y);
        InvalidateVisual();
    }
    private DateTime _mascotEpoch = DateTime.UtcNow;
    private bool _mascotPaused;
    private bool _reduceMotion = MotionPreferences.ReduceMotion;
    private System.Windows.Threading.DispatcherTimer? _hoverTimer;
    internal event Action<QiyuMediaCommand>? MediaCommandRequested;
    internal event Action? SettingsRequested;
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
        _headsetExpiry.Tick += (_, _) =>
        {
            _headsetExpiry.Stop();
            _headsetNotice = null;
            RefreshGlance();
        };
        _dock = DockSelection.Value;
        _modulePreferences = QiyuSettingsStore.ModulePreferences;
        _module = _modulePreferences.SelectedModule(ModuleSelection.Override ?? VisibleModules[0]);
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
            var insets = PageInsets;
            expanded.X += _floatingShift.X * _scale;
            expanded.Y += PageTranslationY * _scale;
            expanded.Height -= (insets.Top + insets.Bottom) * _scale;
            return new Rect(
                Lerp(collapsed.X, expanded.X, _progress) + _oledOffset.X * _scale,
                Lerp(collapsed.Y, expanded.Y, _progress) + _oledOffset.Y * _scale,
                Lerp(collapsed.Width, expanded.Width, _progress),
                Lerp(collapsed.Height, expanded.Height, _progress));
        }
    }

    public bool ContainsPoint(Point point) =>
        MainIslandContainsPoint(point) || IsNotificationAction(point);

    private double CornerRadius => Lerp(QiyuTokens.CollapsedRadius, QiyuTokens.ExpandedRadius, _progress) * _scale;

    internal bool MainIslandContainsPoint(Point point) =>
        RoundedContains(CurrentIslandRect, CornerRadius, point);

    private static bool RoundedContains(Rect rect, double cornerRadius, Point point)
    {
        if (!rect.Contains(point)) return false;
        var radius = Math.Min(cornerRadius, Math.Min(rect.Width, rect.Height) / 2);
        var offsetX = Math.Max(0, Math.Abs(point.X - rect.X - rect.Width / 2) - (rect.Width / 2 - radius));
        var offsetY = Math.Max(0, Math.Abs(point.Y - rect.Y - rect.Height / 2) - (rect.Height / 2 - radius));
        return offsetX * offsetX + offsetY * offsetY <= radius * radius;
    }

    internal void RefreshClock()
    {
        var time = DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture);
        if (time == _clockText) return;
        _clockText = time;
        RefreshGlance();
    }

    private void RefreshGlance()
    {
        if (_dragging) return;
        var media = _modulePreferences.IsEnabled(QiyuModule.Music) ? _mediaSession : null;
        var focus = _productivitySnapshot?.Focus;
        var remaining = _modulePreferences.IsEnabled(QiyuModule.Focus) && focus?.Phase is "focus" or "break" or "paused"
            ? $"{focus.RemainingSeconds / 60:00}:{focus.RemainingSeconds % 60:00}" : "";
        var weather = _modulePreferences.IsEnabled(QiyuModule.Today) ? _dailySnapshot?.Weather : null;
        var app = _notificationScene?.Elements.FirstOrDefault(e => e.Id == "notification-app")?.Text ?? "";
        var count = _notificationScene?.Elements.FirstOrDefault(e => e.Id == "notification-count")?.Text;
        var elapsed = remaining.Length > 0 && focus is { TotalSeconds: > 0 }
            ? 1 - (double)focus.RemainingSeconds / focus.TotalSeconds : 0;
        var value = new QiyuGlance(_clockText, _telemetrySnapshot?.DateLabel ?? "", media?.Title ?? "",
            media?.State == "playing", media?.ArtworkRef is not null, remaining,
            weather is null ? "" : $"{weather.TemperatureC:0}°",
            remaining.Length > 0 ? focus!.Phase : "", elapsed,
            _headsetNotice?.Name ?? "", _headsetNotice?.BatteryParts is { } parts ? parts : Array.Empty<QiyuBatteryPart>(),
            app, app.Length == 0 ? 0 : int.TryParse(count, out var unread) ? unread : 1);
        if (_glance == value) return;
        var incoming = SceneBridge.LoadGlance(_dock, value);
        if (_glance is not null && !_reduceMotion && !_mascotPaused && !IsMouseCaptured && _progress == 0 && _target == 0 &&
            (incoming.Activity != _collapsed.Activity || (incoming.Activity is "playing" or "paused" && _glance.Title != value.Title)))
        {
            _previousGlance = _collapsed;
            _activityProgress = 0;
            _activityStart = DateTime.UtcNow;
        }
        _glance = value;
        _collapsed = incoming;
        _compactPlaying = _collapsed.Elements.Any(element => element.MusicBar.HasValue);
        if (_previousGlance is not null || (_compactPlaying && _progress < 1)) StartMascotTimer();
        else if (_target == 0 && _progress == 0) StopMascotTimer();
        InvalidateVisual();
    }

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
        RefreshGlance();
        InvalidateVisual();
    }

    internal void SetNotificationArtwork(ImageSource? image)
    {
        _notificationArtwork = image;
        InvalidateVisual();
    }

    internal void ApplyWirelessSnapshot(QiyuWirelessSnapshot? snapshot)
    {
        var audio = snapshot?.Devices.Where(device => device.Connected &&
            device.Kind is QiyuWirelessKind.Earbuds or QiyuWirelessKind.Headphones).ToList() ?? new();
        var added = audio.FirstOrDefault(device =>
            _wirelessSnapshot?.Devices.Any(previous => previous.Connected && previous.Id == device.Id) != true);
        _wirelessSnapshot = snapshot;
        if (added is not null)
        {
            _headsetNotice = added;
            _headsetExpiry.Stop();
            _headsetExpiry.Start();
        }
        else if (_headsetNotice is { } current)
        {
            _headsetNotice = audio.FirstOrDefault(device => device.Id == current.Id);
            if (_headsetNotice is null) _headsetExpiry.Stop();
        }
        RefreshGlance();
        if (!ShowingOverview) return;
        RefreshWireless();
        InvalidateVisual();
    }

    internal void ApplyTelemetrySnapshot(QiyuTelemetrySnapshot? snapshot)
    {
        _telemetrySnapshot = snapshot;
        RefreshGlance();
        if (!ShowingOverview) return;
        RefreshTelemetry();
        InvalidateVisual();
    }

    private void RefreshWireless() => _wirelessScene = SceneBridge.LoadWireless(_dock,
        _wirelessSnapshot ?? new QiyuWirelessSnapshot(new(), false));

    private void RefreshTelemetry()
    {
        var value = _telemetrySnapshot ?? new QiyuTelemetrySnapshot(null, null, 0, 0, 0, 0, null, "", "", "");
        _telemetryScene = SceneBridge.LoadTelemetry(_dock, value);
        _temporalScene = SceneBridge.LoadTemporal(_dock, value);
    }

    // Reuse the module timer for live row changes, retargeting from the current outline.
    private void UpdateDetail(Action update)
    {
        var old = DetailScene(_module);
        var oldTarget = TargetInsets;
        var start = PageInsets;
        update();
        if (oldTarget != TargetInsets && _progress > 0.9 && !_reduceMotion)
        {
            UpdateHover(null);
            _resizeStart = start;
            _outgoingOverview = false;
            _outgoingModule = _expanded;
            _outgoingDetail = old;
            _moduleProgress = 0;
            StartModuleTimer();
        }
        InvalidateVisual();
    }

    internal void ApplyDailySnapshot(QiyuDailySnapshot? snapshot)
    {
        UpdateDetail(() =>
        {
            _dailySnapshot = snapshot;
            RefreshGlance();
            _todayScene = snapshot is null
                ? null
                : SceneBridge.LoadToday(_dock, snapshot);
        });
    }

    internal void ApplyProductivitySnapshot(QiyuProductivitySnapshot? snapshot)
    {
        UpdateDetail(() =>
        {
            _productivitySnapshot = snapshot;
            RefreshGlance();
            _tasksScene = snapshot is null ? null : SceneBridge.LoadTasks(_dock, snapshot);
            _focusScene = snapshot is null ? null : SceneBridge.LoadFocus(_dock, snapshot);
        });
    }

    internal void ApplyShelfSnapshot(QiyuShelfSnapshot? snapshot)
    {
        UpdateDetail(() =>
        {
            _shelfSnapshot = snapshot;
            _shelfScene = snapshot is null ? null : SceneBridge.LoadShelf(_dock, snapshot);
        });
    }

    internal void ApplyMailSnapshot(QiyuMailSnapshot? snapshot)
    {
        UpdateDetail(() =>
        {
            _mailSnapshot = snapshot;
            _mailScene = snapshot is null ? null : SceneBridge.LoadMail(_dock, snapshot);
        });
    }

    internal void ApplyModulePreferences(QiyuModulePreferences preferences)
    {
        _modulePreferences = preferences.Normalized();
        RefreshGlance();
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
        ShowingOverview = false;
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
        FinishGlanceTransition();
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
            if (!expanded) ShowingOverview = false;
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
        if (expanded || _compactPlaying)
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
                if (_target == 0) ShowingOverview = false;
                if (_target == 0 && !_compactPlaying)
                {
                    StopMascotTimer();
                }
            }
        };
        _timer.Start();
    }

    internal void RequestExpanded(bool expanded)
    {
        if (_dragging) return;
        if (_awaitingPointerExit)
        {
            if (expanded) return;
            _awaitingPointerExit = false;
        }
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
        if (_progress > 0.001)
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

    internal void SelectModule(QiyuModule module, bool animated = true) => ShowPage(module, false, animated);

    internal void ToggleOverview() => ShowPage(_module, !ShowingOverview, true);

    private void ShowPage(QiyuModule module, bool overview, bool animated)
    {
        if ((_module == module && overview == ShowingOverview) || !_modulePreferences.IsEnabled(module)) return;
        _resizeStart = PageInsets;
        _outgoingOverview = ShowingOverview;
        ShowingOverview = overview;
        if (overview)
        {
            RefreshWireless();
            RefreshTelemetry();
        }
        if (overview || (module == QiyuModule.Music && _mediaSession?.State == "playing")) StartMascotTimer();
        UpdateHover(null);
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
        if (ShowingOverview) return;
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
        if (_module != QiyuModule.Focus) return;
        var updated = !_primaryState.GetValueOrDefault(_module);
        _primaryState[_module] = updated;
        var outgoing = _expanded;
        _resizeStart = PageInsets;
        _expanded = SceneForModule(_module);
        if (!_reduceMotion && _progress > 0.9)
        {
            _outgoingOverview = false;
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
        RefreshGlance();
        if (_module != QiyuModule.Music) return;
        if (_progress > 0.001 && session?.State == "playing") StartMascotTimer();
        if (_mediaSeekPreviewMs is not null) return;
        var outgoing = _expanded;
        var incoming = SceneForModule(QiyuModule.Music);
        var metadataChanged = previous?.Id != session?.Id ||
            previous?.Title != session?.Title ||
            previous?.Artist != session?.Artist;
        if (!ShowingOverview && (metadataChanged || outgoing.PageInsets != incoming.PageInsets)
            && !_reduceMotion && _progress > 0.9)
        {
            _resizeStart = PageInsets;
            UpdateHover(null);
            _outgoingOverview = false;
            _outgoingModule = outgoing;
            _outgoingDetail = null;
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

    internal void UpdateHover(Point? point)
    {
        string? hovered = null;
        if (_progress > 0.9 && point is { } position)
        {
            var controls = (DetailScene(_module)?.Elements ?? Enumerable.Empty<QiyuElement>()).Concat(_expanded.Elements);
            hovered = controls.FirstOrDefault(item =>
                item.Id != "main-card" && (!ShowingOverview || item.Id.StartsWith("nav-hit-", StringComparison.Ordinal)
                    || item.Id is "overview-hit" or "settings-hit") &&
                (item.Opacity == 0 || item.Id.EndsWith("-hit", StringComparison.Ordinal) || item.Id == "media-toggle") &&
                ElementScreenRect(item, PageOriginY).Contains(position))?.Id;
        }
        if (hovered == _hoveredControl) return;
        _hoveredControl = hovered;
        ToolTip = hovered switch
        {
            "overview-hit" => L10n.T("System & devices") + "  (0)",
            "settings-hit" => L10n.T("Qiyu Settings"),
            _ => VisibleModules.Where(module => "nav-hit-" + module.Key() == hovered)
                .Select(module => module.Title()).FirstOrDefault()
        };
        InvalidateVisual();
    }

    internal void HandleNonDragClick(Point point)
    {
        if (_progress <= 0.8) return;
        if (ElementContains("overview-hit", point, 32))
        {
            ToggleOverview();
            return;
        }
        if (ElementContains("settings-hit", point, 32))
        {
            SettingsRequested?.Invoke();
            return;
        }
        foreach (var module in _modulePreferences.VisibleModules)
        {
            if (ElementContains("nav-hit-" + module.Key(), point, 24))
            {
                SelectModule(module);
                return;
            }
        }
        if (ShowingOverview) return;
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
        if (ElementContains("media-toggle", point, 34))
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
        !_dragging && _progress < 0.2 && _notificationScene?.Elements.FirstOrDefault(element =>
            element.Id == "notification-surface") is { } surface &&
        RoundedContains(ElementScreenRect(surface), surface.Radius * _scale, point);

    internal void HandleNotificationClick(Point point)
    {
        if (!IsNotificationAction(point)) return;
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
            if (AccessibilityRect("nav-hit-" + module.Key(), 0) is not { } bounds) continue;
            actions.Add(new IslandAccessibilityActionInfo(
                module.Title(),
                !ShowingOverview && _module == module ? L10n.T("Selected") : null,
                bounds,
                () => SelectModule(module)));
        }
        if (AccessibilityRect("overview-hit", 0) is { } overviewBounds)
        {
            actions.Add(new IslandAccessibilityActionInfo(L10n.T("System & devices"),
                ShowingOverview ? L10n.T("Selected") : null, overviewBounds, ToggleOverview));
        }
        if (AccessibilityRect("settings-hit", 0) is { } settingsBounds)
        {
            actions.Add(new IslandAccessibilityActionInfo(L10n.T("Qiyu Settings"), null,
                settingsBounds, () => SettingsRequested?.Invoke()));
        }
        if (ShowingOverview) return actions;
        string[] primary = ["media-toggle", "focus-toggle-hit", "task-add-hit", "shelf-copy-0", "mail-copy-code-hit", "mail-refresh-hit"];
        if (primary.Select(id => AccessibilityRect(id, 0)).FirstOrDefault(rect => rect.HasValue) is { } primaryBounds)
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
            element.X * _scale + PageOriginX * _scale,
            element.Y * _scale + PageOriginY * _scale));
        var extent = PointToScreen(new Point(
            (element.X + Math.Max(1, element.Width)) * _scale + PageOriginX * _scale,
            (element.Y + Math.Max(minimumHeight, element.Height)) * _scale +
            PageOriginY * _scale));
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
        else if (_progress > 0.001 || _compactPlaying)
        {
            StartMascotTimer();
        }
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        var outline = new RectangleGeometry(CurrentIslandRect, CornerRadius, CornerRadius);
        var surface = _palette.Surface;
        surface.A = _dragging ? (byte)255 : (byte)247;
        dc.DrawGeometry(new SolidColorBrush(surface), null, outline);
        dc.PushClip(outline);
        dc.PushTransform(new ScaleTransform(_scale, _scale));
        dc.PushTransform(new TranslateTransform(_oledOffset.X, _oledOffset.Y));
        var compact = Math.Max(0, 1 - _progress / QiyuTokens.CompactFadeEnd);
        var expanded = Math.Max(0, (_progress - QiyuTokens.ContentFadeStart) / (1 - QiyuTokens.ContentFadeStart));
        if (compact > 0)
        {
            if (_previousGlance is not null) DrawScene(dc, _previousGlance, compact * (1 - _activityProgress));
            DrawScene(dc, _collapsed, compact * _activityProgress);
        }
        if (expanded > 0)
        {
            dc.PushTransform(new TranslateTransform(_floatingShift.X, PageTranslationY));
            if (_outgoingModule is not null && _moduleProgress < 1)
            {
                DrawModule(dc, _outgoingModule, _outgoingDetail, _outgoingOverview, expanded * (1 - _moduleProgress));
            }
            DrawModule(dc, _expanded, DetailScene(_module), ShowingOverview, expanded * _moduleProgress);
            dc.Pop();
        }
        dc.Pop();
        dc.Pop();
        dc.Pop();
        if (!_dragging && _notificationScene is not null && _progress < 0.2)
        {
            dc.PushTransform(new ScaleTransform(_scale, _scale));
            dc.PushTransform(new TranslateTransform(PageOriginX, NoticeOriginY));
            DrawScene(dc, _notificationScene, 1 - _progress / 0.2);
            dc.Pop();
            dc.Pop();
        }
    }

    private void DrawModule(DrawingContext dc, QiyuScene scene, QiyuScene? detail, bool overview, double alpha)
    {
        DrawScene(dc, scene, alpha, overview || detail is not null, overview);
        if (overview)
        {
            if (_telemetryScene is not null) DrawScene(dc, _telemetryScene, alpha);
            if (_wirelessScene is not null) DrawScene(dc, _wirelessScene, alpha);
            if (_temporalScene is not null) DrawScene(dc, _temporalScene, alpha);
            DrawScene(dc, _mascot, alpha);
        }
        else if (detail is not null) DrawScene(dc, detail, alpha);
    }

    private void LoadDock(uint dock)
    {
        FinishGlanceTransition();
        _glance = null;
        RefreshGlance();
        _expanded = SceneForModule(_module);
        _notificationScene = _notificationSnapshot is null
            ? null
            : SceneBridge.LoadNotification(dock, _notificationSnapshot);
        if (ShowingOverview)
        {
            RefreshWireless();
            RefreshTelemetry();
        }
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
        if (_progress > 0.001 || _compactPlaying)
        {
            StartMascotTimer();
        }
    }

    private bool NeedsWaveAnimation => (_progress < 1 && _compactPlaying) ||
        (_progress > 0 && _module == QiyuModule.Music && _mediaSession?.State == "playing");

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
            if (_previousGlance is not null)
            {
                _activityProgress = MotionBridge.Value(0, 1, _activityStart, QiyuTokens.ActivitySwitchMs,
                    QiyuTokens.ModuleEasing, false);
                if (_activityProgress >= 1)
                {
                    FinishGlanceTransition();
                    InvalidateVisual();
                }
            }
            if (ShowingOverview)
            {
                RefreshMascot((DateTime.UtcNow - _mascotEpoch).TotalSeconds);
            }
            else if (!NeedsWaveAnimation && _previousGlance is null)
            {
                StopMascotTimer();
                return;
            }
            _barSeconds = System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency;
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

    private void FinishGlanceTransition()
    {
        _previousGlance = null;
        _activityProgress = 1;
    }

    private void StopMascotTimer()
    {
        FinishGlanceTransition();
        _mascotTimer?.Stop();
        _mascotTimer = null;
        _barSeconds = null;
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
        QiyuModule.Today => _todayScene,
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
        if (ShowingOverview || _progress <= 0.8 || _module != QiyuModule.Music ||
            _mediaSession is not { DurationMs: > 0 } session)
        {
            return null;
        }
        var track = _expanded.Elements.FirstOrDefault(element =>
            element.Id == "media-progress-track");
        if (track is null) return null;
        var x = track.X * _scale + PageOriginX * _scale;
        var y = track.Y * _scale + PageOriginY * _scale;
        var width = Math.Max(1, track.Width * _scale);
        var height = Math.Max(24, track.Height + 20) * _scale;
        if (requiresHit && !new Rect(x - 8 * _scale, y - 10 * _scale, width + 16 * _scale, height).Contains(point))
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
        var x = element.X * _scale + PageOriginX * _scale -
            (width - element.Width * _scale) / 2;
        var y = element.Y * _scale + PageOriginY * _scale -
            (height - element.Height * _scale) / 2;
        return new Rect(x, y, width, height).Contains(point);
    }

    private Rect ElementScreenRect(QiyuElement element, double? originY = null) => new(
        (element.X + PageOriginX) * _scale,
        (element.Y + (originY ?? NoticeOriginY)) * _scale,
        element.Width * _scale,
        element.Height * _scale);

    private void DrawScene(DrawingContext dc, QiyuScene scene, double alpha, bool chromeOnly = false, bool overview = false)
    {
        if (alpha <= 0) return;
        foreach (var element in scene.Elements)
        {
            if (chromeOnly && element.Id == "main-card") break;
            if (element.Id == "surface" || (overview && element.Id == "nav-selection")) continue;
            if (element.Id == _hoveredControl && _progress > 0.9)
            {
                var hover = _palette.TextPrimary;
                hover.A = (byte)(alpha * (element.Opacity == 0 ? 26 : 41));
                dc.DrawRoundedRectangle(new SolidColorBrush(hover), null,
                    new Rect(element.X, element.Y, element.Width, element.Height), element.Radius, element.Radius);
            }
            if (element.Opacity == 0) continue;
            var role = overview && element.Role == "accent" ? "text.secondary" : element.Role;
            var color = RoleColor(overview && element.Id == "clock" ? "accent" : role, _palette);
            var opacity = element.Id == _hoveredControl && _progress > 0.9 ? element.Opacity * 0.84 : element.Opacity;
            color.A = (byte)Math.Clamp(opacity * alpha * 255, 0, 255);
            var brush = new SolidColorBrush(color);
            switch (element.Kind)
            {
                case "rect":
                {
                    var rect = new Rect(element.X, element.Y, element.Width, element.Height);
                    if (element.MusicBar is { } index && _barSeconds is { } seconds)
                    {
                        var height = MotionBridge.BarHeight(index, seconds);
                        rect.Y += (rect.Height - height) / 2;
                        rect.Height = height;
                    }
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
                    dc.DrawRoundedRectangle(element.StrokeWidth > 0 ? null : brush, element.StrokeWidth > 0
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
                        if (overview && element.Id == "clock-chevron")
                        {
                            var bounds = geometry.Bounds;
                            geometry.Transform = new ScaleTransform(1, -1, 0, bounds.Y + bounds.Height / 2);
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
                        ? _notificationArtwork
                        : _dragging ? _dragArtwork : _mediaArtwork;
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

    private void DrawText(DrawingContext dc, QiyuElement element, Brush brush)
    {
        if (string.IsNullOrEmpty(element.Text)) return;

        var formatted = new FormattedText(
            element.Id == "clock" ? _clockText : element.Text.Replace('\n', ' '),
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            element.Semibold ? QiyuFonts.Semibold : QiyuFonts.Typeface,
            element.FontSize,
            brush,
            VisualTreeHelper.GetDpi(this).PixelsPerDip)
        {
            MaxLineCount = 1,
            Trimming = TextTrimming.CharacterEllipsis,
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

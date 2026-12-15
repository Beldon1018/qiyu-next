using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Media;
using System.Windows.Threading;

namespace Qiyu.Next;

public sealed partial class IslandCanvas : FrameworkElement
{
    private const double CanvasW = QiyuTokens.CanvasWidth;
    private const double CanvasH = QiyuTokens.CanvasHeight;
    private const double ExpandedW = 472.0;
    private const double ExpandedH = 216.0;
    private const double TopBarH = 34.0;
    private const double BottomDotsH = 18.0;

    private readonly DispatcherTimer _hoverTimer;
    private readonly Dictionary<string, Rect> _hitRegions = new(StringComparer.Ordinal);
    private readonly List<IslandAccessibilityActionInfo> _a11yActions = new();

    private QiyuPalette _palette = ThemeStore.Current.Palette;
    private IslandSkin _skin = IslandUiPrefsStore.Skin;
    private bool _islandLyrics = IslandUiPrefsStore.IslandLyrics;
    private IslandShape _shape = QiyuSettingsStore.Shape;
    private uint _dock = DockSelection.Value;
    private double _scale = QiyuScale.Value;
    private bool _floating = QiyuSettingsStore.Position.Floating;
    private Vector _floatingShift;
    private Vector _oledDrift;

    private QiyuModulePreferences _modulePreferences = QiyuSettingsStore.ModulePreferences;
    private QiyuModule _module = QiyuSettingsStore.ModulePreferences.VisibleModules.FirstOrDefault();
    private bool _showingOverview;

    // Motion & animation state
    private double _progress;       // 0 = compact, 1 = expanded
    private double _target;
    private bool _animatingSize;
    private bool _hoverWanted;
    private bool _awaitingPointerExit;
    private bool _dragging;
    private bool _rendering;
    private bool _reduceMotion = MotionPreferences.ReduceMotion;
    private int _frameRateLimit = QiyuSettingsStore.FrameRateLimit;
    private long _lastFrameTick;
    private long _lastRenderTick;
    private readonly long _epochTick = Stopwatch.GetTimestamp();
    private double _animSeconds;

    // Mascot state
    private QiyuMascotExpression _mascotExpression = MascotSelection.Value;
    private bool _mascotPinned = MascotSelection.IsPinned;
    private bool _mascotHidden = !MascotSelection.EnvironmentPinned && QiyuSettingsStore.Mascot == QiyuMascotPreference.Hidden;
    private bool _mascotPaused;
    private bool _pointerHovered;
    private bool _keepExpanded;
    private Point _pointerUv = new(0.28, 0.35);
    private string? _hoveredControl;

    // Live data snapshots
    private string _clockText = DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture);
    private QiyuMediaSession? _mediaSession;
    private ImageSource? _mediaArtwork;
    private Color _cloudPrimary = Color.FromRgb(0x58, 0xB8, 0xF5);
    private Color _cloudSecondary = Color.FromRgb(0xB0, 0x76, 0xF2);
    private double? _mediaSeekPreviewMs;
    private Rect _seekTrackRect;

    private QiyuProductivitySnapshot? _productivitySnapshot;
    private QiyuDailySnapshot? _dailySnapshot;
    private QiyuShelfSnapshot? _shelfSnapshot;
    private QiyuMailSnapshot? _mailSnapshot;
    private QiyuNotificationSnapshot? _notificationSnapshot;
    private QiyuWirelessSnapshot? _wirelessSnapshot;
    private QiyuTelemetrySnapshot? _telemetrySnapshot;

    // Events consumed by MainWindow
    internal event Action<QiyuMediaCommand>? MediaCommandRequested;
    internal event Action? MediaMuteRequested;
    internal event Action? NotificationOpenRequested;
    internal event Action? NotificationDismissRequested;
    internal event Action<bool>? OverviewVisibilityChanged;
    internal event Action? AddTaskRequested;
    internal event Action<string>? ToggleTaskRequested;
    internal event Action<string>? DeleteTaskRequested;
    internal event Action? FocusToggleRequested;
    internal event Action? FocusResetRequested;
    internal event Action<string>? CopyShelfItemRequested;
    internal event Action<string>? ToggleShelfPinRequested;
    internal event Action<string>? DeleteShelfItemRequested;
    internal event Action? ClearShelfRequested;
    internal event Action? CopyMailCodeRequested;
    internal event Action? RefreshMailRequested;
    internal event Action? SettingsRequested;

    public IslandCanvas()
    {
        Focusable = true;
        SnapsToDevicePixels = false;
        UseLayoutRounding = false;
        _hoverTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(95) };
        _hoverTimer.Tick += (_, _) =>
        {
            _hoverTimer.Stop();
            SetExpanded(_hoverWanted);
        };
        IsVisibleChanged += (_, _) => UpdateFrameSubscription();
        UpdateFrameSubscription();
    }

    internal uint Dock => _dock;
    internal IslandSkin Skin => _skin;
    internal IslandShape Shape => _shape;
    internal bool IslandLyrics => _islandLyrics;
    internal QiyuModule CurrentModule => _module;
    internal IReadOnlyList<QiyuModule> VisibleModules => _modulePreferences.VisibleModules;
    internal bool MascotPinned => _mascotPinned;
    internal bool ShowingOverview
    {
        get => _showingOverview;
        private set
        {
            if (_showingOverview == value) return;
            _showingOverview = value;
            OverviewVisibilityChanged?.Invoke(value && IsVisible);
        }
    }

    internal bool IsAttached => _shape != IslandShape.Capsule && !_floating && !_dragging;
    private bool IsVertical => _dock >= 2;
    private bool IsPlayingMusic => _mediaSession is { State: "playing" };

    // Single-source compact rect in logical canvas coordinates (before _scale).
    private Rect CompactLogicalRect()
    {
        var hasLyric = _islandLyrics && IsPlayingMusic && !string.IsNullOrWhiteSpace(_mediaSession?.LyricLine);
        var hasTrack = IsPlayingMusic && !string.IsNullOrWhiteSpace(_mediaSession?.Title);

        double w, h;
        if (IsVertical)
        {
            if (_shape == IslandShape.Minimal) { w = 34; h = 112; }
            else { w = 44; h = 188; }
        }
        else if (_shape == IslandShape.Minimal)
        {
            w = hasLyric ? 228 : hasTrack ? 168 : 138;
            h = 32;
        }
        else
        {
            w = hasLyric ? 356 : hasTrack ? 286 : 254;
            h = 40;
        }

        var margin = IsAttached ? 0.0 : 12.0;
        var x = _dock switch
        {
            2 => margin,
            3 => CanvasW - w - margin,
            _ => (CanvasW - w) / 2.0
        };
        var y = _dock switch
        {
            0 => margin,
            1 => CanvasH - h - margin,
            _ => (CanvasH - h) / 2.0
        };
        return new Rect(x + _oledDrift.X, y + _oledDrift.Y, w, h);
    }

    // Single-source expanded rect in logical canvas coordinates (before _scale).
    private Rect ExpandedLogicalRect()
    {
        var margin = IsAttached ? 0.0 : 12.0;
        var x = _dock switch
        {
            2 => margin,
            3 => CanvasW - ExpandedW - margin,
            _ => (CanvasW - ExpandedW) / 2.0
        };
        var y = _dock switch
        {
            0 => margin,
            1 => CanvasH - ExpandedH - margin,
            _ => (CanvasH - ExpandedH) / 2.0
        };
        return new Rect(x + _floatingShift.X + _oledDrift.X, y + _floatingShift.Y + _oledDrift.Y, ExpandedW, ExpandedH);
    }

    private Rect CurrentLogicalRect()
    {
        var c = CompactLogicalRect();
        var e = ExpandedLogicalRect();
        var t = Math.Clamp(_progress, 0, 1);
        var x = Lerp(c.X, e.X, t);
        var y = Lerp(c.Y, e.Y, t);
        var w = Lerp(c.Width, e.Width, t);
        var h = Lerp(c.Height, e.Height, t);
        return new Rect(x, y, w, h);
    }

    internal Rect CompactRect
    {
        get
        {
            var r = CompactLogicalRect();
            return new Rect(r.X * _scale, r.Y * _scale, r.Width * _scale, r.Height * _scale);
        }
    }

    internal Rect CurrentIslandRect
    {
        get
        {
            var r = CurrentLogicalRect();
            return new Rect(r.X * _scale, r.Y * _scale, r.Width * _scale, r.Height * _scale);
        }
    }

    private double CurrentCornerRadius()
    {
        var compactR = _shape == IslandShape.Minimal ? 15.0 : 19.0;
        var expandedR = 26.0;
        return Lerp(compactR, expandedR, Math.Clamp(_progress, 0, 1));
    }

    internal bool ContainsPoint(Point point)
    {
        if (MainIslandContainsPoint(point)) return true;
        return IsNotificationAction(point);
    }

    internal bool MainIslandContainsPoint(Point point)
    {
        var rect = CurrentIslandRect;
        var pad = IsAttached ? 10 * _scale : 2 * _scale;
        var hit = new Rect(rect.X - pad, rect.Y - pad, rect.Width + pad * 2, rect.Height + pad * 2);
        return hit.Contains(point);
    }

    // --- Public State & Settings Mutators ---

    internal void SetDock(uint dock)
    {
        _dock = dock > 3 ? 0 : dock;
        InvalidateVisual();
    }

    internal void SetFloatingShift(double x, double y, bool floating = true)
    {
        _floating = floating;
        _floatingShift = new Vector(x, y);
        InvalidateVisual();
    }

    internal void SetOledOffset(QiyuOffset offset)
    {
        _oledDrift = new Vector(offset.X, offset.Y);
        InvalidateVisual();
    }

    internal void SetPalette(QiyuPalette palette)
    {
        _palette = palette;
        InvalidateVisual();
    }

    internal void SetSkin(IslandSkin skin)
    {
        _skin = skin;
        InvalidateVisual();
    }

    internal void SetIslandLyrics(bool enabled)
    {
        _islandLyrics = enabled;
        InvalidateVisual();
    }

    internal void SetShape(IslandShape shape)
    {
        _shape = shape;
        InvalidateVisual();
    }

    internal void SetScale(double scale)
    {
        _scale = Math.Clamp(scale, 0.8, 1.4);
        InvalidateVisual();
    }

    internal void SetFrameRateLimit(int limit)
    {
        _frameRateLimit = limit == 0 ? 0 : Math.Clamp(limit, 15, 240);
        UpdateFrameSubscription();
    }

    internal void RefreshMotionPreference()
    {
        _reduceMotion = MotionPreferences.ReduceMotion;
        if (_reduceMotion)
        {
            _progress = _target;
            _animatingSize = false;
        }
        UpdateFrameSubscription();
        InvalidateVisual();
    }

    internal void RefreshClock()
    {
        var now = DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture);
        if (now == _clockText) return;
        _clockText = now;
        InvalidateVisual();
    }

    internal void ApplyMascotPreference(QiyuMascotPreference preference)
    {
        if (MascotSelection.EnvironmentPinned) return;
        _mascotHidden = preference == QiyuMascotPreference.Hidden;
        _mascotPinned = preference != QiyuMascotPreference.Adaptive;
        _mascotExpression = MascotSelection.ExpressionFor(preference) ?? QiyuMascotExpression.Idle;
        UpdateFrameSubscription();
        InvalidateVisual();
    }

    internal void SetMascotExpression(QiyuMascotExpression expression)
    {
        if (_mascotPinned) return;
        _mascotExpression = expression;
        InvalidateVisual();
    }

    internal void SuspendMascotAnimation()
    {
        _mascotPaused = true;
        UpdateFrameSubscription();
    }

    internal void ResumeMascotAnimation()
    {
        _mascotPaused = false;
        UpdateFrameSubscription();
    }

    internal void ApplyModulePreferences(QiyuModulePreferences preferences)
    {
        _modulePreferences = preferences.Normalized();
        if (!_modulePreferences.IsEnabled(_module))
        {
            _module = _modulePreferences.VisibleModules.FirstOrDefault();
        }
        InvalidateVisual();
    }

    internal void SelectModule(QiyuModule module, bool animate = true)
    {
        if (!_modulePreferences.IsEnabled(module)) return;
        _keepExpanded = false;
        ShowingOverview = false;
        _module = module;
        InvalidateVisual();
    }

    internal void CycleModule(bool forward)
    {
        var visible = _modulePreferences.VisibleModules;
        if (visible.Count == 0) return;
        if (ShowingOverview)
        {
            _keepExpanded = false;
        ShowingOverview = false;
            InvalidateVisual();
            return;
        }
        var idx = -1;
        for (var i = 0; i < visible.Count; i++)
        {
            if (visible[i] == _module) { idx = i; break; }
        }
        var next = (idx + (forward ? 1 : visible.Count - 1)) % visible.Count;
        _module = visible[next];
        InvalidateVisual();
    }

    internal void ToggleOverview()
    {
        ShowingOverview = !ShowingOverview;
        InvalidateVisual();
    }

    // --- Snapshots ---

    internal void ApplyMediaSession(QiyuMediaSession? session)
    {
        _mediaSession = session;
        if (session == null)
        {
            _mediaArtwork = null;
            _cloudPrimary = Color.FromRgb(0x58, 0xB8, 0xF5);
            _cloudSecondary = Color.FromRgb(0xB0, 0x76, 0xF2);
        }
        UpdateFrameSubscription();
        InvalidateVisual();
    }

    internal void SetMediaArtwork(ImageSource? artwork)
    {
        _mediaArtwork = artwork;
        (_cloudPrimary, _cloudSecondary) = IslandSkinCatalog.ExtractArtworkColors(artwork);
        InvalidateVisual();
    }

    internal void ApplyProductivitySnapshot(QiyuProductivitySnapshot? snapshot)
    {
        _productivitySnapshot = snapshot;
        UpdateFrameSubscription();
        InvalidateVisual();
    }

    internal void ApplyDailySnapshot(QiyuDailySnapshot? snapshot)
    {
        _dailySnapshot = snapshot;
        InvalidateVisual();
    }

    internal void ApplyShelfSnapshot(QiyuShelfSnapshot? snapshot)
    {
        _shelfSnapshot = snapshot;
        InvalidateVisual();
    }

    internal void ApplyMailSnapshot(QiyuMailSnapshot? snapshot)
    {
        _mailSnapshot = snapshot;
        InvalidateVisual();
    }

    internal void ApplyNotificationSnapshot(QiyuNotificationSnapshot? snapshot, ImageSource? icon = null)
    {
        _notificationSnapshot = snapshot;
        InvalidateVisual();
    }

    internal void ApplyWirelessSnapshot(QiyuWirelessSnapshot? snapshot)
    {
        _wirelessSnapshot = snapshot;
        InvalidateVisual();
    }

    internal void ApplyTelemetrySnapshot(QiyuTelemetrySnapshot? snapshot)
    {
        _telemetrySnapshot = snapshot;
        InvalidateVisual();
    }

    // --- Expansion & Interaction ---

    internal void RequestExpanded(bool expand)
    {
        _pointerHovered = expand;
        if (_dragging) return;
        if (!expand && _keepExpanded) return;
        if (_awaitingPointerExit)
        {
            if (!expand) _awaitingPointerExit = false;
            return;
        }
        _hoverWanted = expand;
        _hoverTimer.Interval = TimeSpan.FromMilliseconds(expand ? 85 : 140);
        _hoverTimer.Stop();
        _hoverTimer.Start();
    }

    internal void SetExpanded(bool expand)
    {
        _hoverTimer.Stop();
        _target = expand ? 1.0 : 0.0;
        if (_reduceMotion)
        {
            _progress = _target;
            _animatingSize = false;
        }
        else
        {
            _animatingSize = Math.Abs(_progress - _target) > 0.001;
            _lastFrameTick = Stopwatch.GetTimestamp();
        }
        UpdateFrameSubscription();
        InvalidateVisual();
    }

    internal void CollapseNow()
    {
        _hoverTimer.Stop();
        _target = 0;
        _progress = 0;
        _animatingSize = false;
        _keepExpanded = false;
        ShowingOverview = false;
        UpdateFrameSubscription();
        InvalidateVisual();
    }

    internal bool ArmPress()
    {
        _hoverTimer.Stop();
        _awaitingPointerExit = false;
        return _progress > 0.72;
    }

    internal void BeginCompactDrag()
    {
        _dragging = true;
        _hoverTimer.Stop();
        _target = 0;
        _progress = 0;
        _animatingSize = false;
        _keepExpanded = false;
        ShowingOverview = false;
        UpdateFrameSubscription();
        InvalidateVisual();
    }

    internal void FinishCompactDrag(bool pointerInside)
    {
        _dragging = false;
        _awaitingPointerExit = pointerInside;
        UpdateFrameSubscription();
        InvalidateVisual();
    }

    internal void UpdateHover(Point? point)
    {
        var uvChanged = false;
        if (point is { } pt && _skin == IslandSkin.FloatingCloud)
        {
            var r = CurrentIslandRect;
            if (r.Width > 1 && r.Height > 1)
            {
                var nextUv = new Point(Math.Clamp((pt.X - r.X) / r.Width, 0, 1), Math.Clamp((pt.Y - r.Y) / r.Height, 0, 1));
                if (Math.Abs(nextUv.X - _pointerUv.X) > 0.015 || Math.Abs(nextUv.Y - _pointerUv.Y) > 0.015)
                {
                    _pointerUv = nextUv;
                    uvChanged = true;
                }
            }
        }
        string? hit = null;
        if (point is { } p && _progress > 0.72)
        {
            foreach (var kv in _hitRegions)
            {
                if (kv.Value.Contains(p))
                {
                    hit = kv.Key;
                    break;
                }
            }
        }
        if (hit == _hoveredControl && !uvChanged) return;
        _hoveredControl = hit;
        InvalidateVisual();
    }

    internal bool SettingsContainsPoint(Point point)
    {
        if (_progress <= 0.72) return false;
        if (_hitRegions.TryGetValue("settings", out var rect))
        {
            var generous = rect;
            generous.Inflate(6 * _scale, 6 * _scale);
            return generous.Contains(point);
        }
        return false;
    }

    internal void HandleNonDragClick(Point point)
    {
        if (_progress <= 0.72) return;
        if (SettingsContainsPoint(point))
        {
            SettingsRequested?.Invoke();
            return;
        }
        foreach (var (id, rect) in _hitRegions)
        {
            if (!rect.Contains(point)) continue;
            if (HandleHitAction(id)) return;
        }
    }

    private bool HandleHitAction(string id)
    {
        switch (id)
        {
            case "keep-expanded":
                _keepExpanded = !_keepExpanded;
                InvalidateVisual();
                return true;
            case "settings":
                SettingsRequested?.Invoke();
                return true;
            case "overview":
                ToggleOverview();
                return true;
            case "nav-prev":
                CycleModule(false);
                return true;
            case "nav-next":
                CycleModule(true);
                return true;
            case "media-prev":
                MediaCommandRequested?.Invoke(QiyuMediaCommand.Previous);
                return true;
            case "media-toggle":
                MediaCommandRequested?.Invoke(QiyuMediaCommand.Toggle);
                return true;
            case "media-next":
                MediaCommandRequested?.Invoke(QiyuMediaCommand.Next);
                return true;
            case "media-mute":
                MediaMuteRequested?.Invoke();
                return true;
            case "media-lyrics-toggle":
                _islandLyrics = !_islandLyrics;
                IslandUiPrefsStore.IslandLyrics = _islandLyrics;
                InvalidateVisual();
                return true;
            case "focus-toggle":
                FocusToggleRequested?.Invoke();
                return true;
            case "focus-reset":
                FocusResetRequested?.Invoke();
                return true;
            case "task-add":
                AddTaskRequested?.Invoke();
                return true;
            case "shelf-clear":
                ClearShelfRequested?.Invoke();
                return true;
            case "mail-copy-code":
                CopyMailCodeRequested?.Invoke();
                return true;
            case "mail-refresh":
                RefreshMailRequested?.Invoke();
                return true;
        }

        if (id.StartsWith("dot-", StringComparison.Ordinal))
        {
            if (int.TryParse(id[4..], out var idx) && idx >= 0 && idx < VisibleModules.Count)
            {
                SelectModule(VisibleModules[idx]);
                return true;
            }
        }
        if (id.StartsWith("task-toggle-", StringComparison.Ordinal))
        {
            ToggleTaskRequested?.Invoke(id[12..]);
            return true;
        }
        if (id.StartsWith("task-delete-", StringComparison.Ordinal))
        {
            DeleteTaskRequested?.Invoke(id[12..]);
            return true;
        }
        if (id.StartsWith("shelf-copy-", StringComparison.Ordinal))
        {
            CopyShelfItemRequested?.Invoke(id[11..]);
            return true;
        }
        if (id.StartsWith("shelf-pin-", StringComparison.Ordinal))
        {
            ToggleShelfPinRequested?.Invoke(id[10..]);
            return true;
        }
        if (id.StartsWith("shelf-del-", StringComparison.Ordinal))
        {
            DeleteShelfItemRequested?.Invoke(id[10..]);
            return true;
        }
        return false;
    }

    internal void TogglePrimaryAction()
    {
        if (ShowingOverview) return;
        switch (_module)
        {
            case QiyuModule.Music:
                MediaCommandRequested?.Invoke(QiyuMediaCommand.Toggle);
                break;
            case QiyuModule.Focus:
                FocusToggleRequested?.Invoke();
                break;
            case QiyuModule.Tasks:
                AddTaskRequested?.Invoke();
                break;
            case QiyuModule.Shelf:
                var first = _shelfSnapshot?.Items.FirstOrDefault();
                if (first != null) CopyShelfItemRequested?.Invoke(first.Id);
                break;
            case QiyuModule.Mail:
                if (!string.IsNullOrEmpty(_mailSnapshot?.VerificationCode)) CopyMailCodeRequested?.Invoke();
                else RefreshMailRequested?.Invoke();
                break;
        }
    }

    internal bool TryBeginMediaSeek(Point point)
    {
        if (ShowingOverview || _progress <= 0.72 || _module != QiyuModule.Music) return false;
        if (_mediaSession is not { DurationMs: > 0 }) return false;
        var hit = _seekTrackRect;
        hit.Inflate(8 * _scale, 10 * _scale);
        if (!hit.Contains(point)) return false;
        UpdateMediaSeek(point);
        return true;
    }

    internal void UpdateMediaSeek(Point point)
    {
        if (_mediaSession is not { DurationMs: > 0 } session || _seekTrackRect.Width <= 1) return;
        var ratio = Math.Clamp((point.X - _seekTrackRect.X) / _seekTrackRect.Width, 0, 1);
        _mediaSeekPreviewMs = ratio * session.DurationMs;
        InvalidateVisual();
    }

    internal double? CommitMediaSeek()
    {
        var value = _mediaSeekPreviewMs;
        _mediaSeekPreviewMs = null;
        InvalidateVisual();
        return value;
    }

    internal bool IsNotificationAction(Point point)
    {
        if (_dragging || _progress > 0.25) return false;
        if (_notificationSnapshot is not { Items.Count: > 0, DoNotDisturb: false }) return false;
        return _hitRegions.TryGetValue("notice-surface", out var rect) && rect.Contains(point);
    }

    internal void HandleNotificationClick(Point point)
    {
        if (!IsNotificationAction(point)) return;
        if (_hitRegions.TryGetValue("notice-dismiss", out var dismiss) && dismiss.Contains(point))
        {
            NotificationDismissRequested?.Invoke();
            return;
        }
        NotificationOpenRequested?.Invoke();
    }

    // --- Frame Loop ---

    private bool NeedsAnimationFrame()
    {
        if (!IsVisible) return false;
        if (_animatingSize) return true;
        if (_reduceMotion) return false;
        if (IsPlayingMusic) return true;
        if (!_mascotHidden && !_mascotPaused) return true;
        return false;
    }

    private void UpdateFrameSubscription()
    {
        var want = NeedsAnimationFrame();
        if (want == _rendering) return;
        _rendering = want;
        if (want)
        {
            _lastFrameTick = Stopwatch.GetTimestamp();
            _lastRenderTick = 0;
            CompositionTarget.Rendering += OnCompositionFrame;
        }
        else
        {
            CompositionTarget.Rendering -= OnCompositionFrame;
        }
    }

    private void OnCompositionFrame(object? sender, EventArgs e)
    {
        var now = Stopwatch.GetTimestamp();
        if (!NeedsAnimationFrame())
        {
            UpdateFrameSubscription();
            return;
        }

        // Respect frame rate cap (e.g. 30 / 60 / 90 / 120 / 144 / 240 FPS; 0 = native display).
        var fps = _animatingSize ? (_frameRateLimit == 0 ? 0 : Math.Max(_frameRateLimit, 60)) : (_frameRateLimit == 0 ? 30 : Math.Min(_frameRateLimit, 30));
        if (fps > 0 && _lastRenderTick > 0)
        {
            var elapsedMs = Stopwatch.GetElapsedTime(_lastRenderTick, now).TotalMilliseconds;
            if (elapsedMs < 1000.0 / fps - 0.5) return;
        }

        var dt = Math.Clamp(Stopwatch.GetElapsedTime(_lastFrameTick, now).TotalSeconds, 0.001, 0.05);
        _lastFrameTick = now;
        _lastRenderTick = now;
        _animSeconds = Stopwatch.GetElapsedTime(_epochTick, now).TotalSeconds;

        if (_animatingSize)
        {
            // Critically-damped smooth ease towards target.
            var speed = _target > _progress ? 14.5 : 16.0;
            _progress += (_target - _progress) * (1.0 - Math.Exp(-speed * dt));
            if (Math.Abs(_target - _progress) < 0.002)
            {
                _progress = _target;
                _animatingSize = false;
            }
        }

        InvalidateVisual();
    }

    // --- Accessibility ---

    protected override AutomationPeer OnCreateAutomationPeer() => new IslandCanvasAutomationPeer(this);

    internal List<IslandAccessibilityActionInfo> AccessibilityActionInfos() => _a11yActions;

    private static double Lerp(double a, double b, double t) => a + (b - a) * t;
}

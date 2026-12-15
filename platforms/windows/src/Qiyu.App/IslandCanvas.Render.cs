using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Qiyu.Next;

public sealed partial class IslandCanvas
{
    private static readonly Typeface UiFont = new(new FontFamily("Segoe UI Variable Text, Segoe UI, Microsoft YaHei UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private static readonly Typeface UiFontMedium = new(new FontFamily("Segoe UI Variable Text, Segoe UI, Microsoft YaHei UI"), FontStyles.Normal, FontWeights.Medium, FontStretches.Normal);
    private static readonly Typeface UiFontSemiBold = new(new FontFamily("Segoe UI Variable Text, Segoe UI, Microsoft YaHei UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    private static readonly Typeface UiFontBold = new(new FontFamily("Segoe UI Variable Text, Segoe UI, Microsoft YaHei UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);

    private double DpiScale => VisualTreeHelper.GetDpi(this).PixelsPerDip;

    private SkinVisuals ActiveVisuals() => IslandSkinCatalog.Resolve(_skin, _palette, _skin == IslandSkin.FloatingCloud ? _cloudPrimary : null);

    private bool HasNotification => _notificationSnapshot is { Items.Count: > 0, DoNotDisturb: false };

    private QiyuMascotExpression EffectiveMascotMood()
    {
        if (_mascotPinned) return _mascotExpression;
        if (HasNotification) return QiyuMascotExpression.Alert;
        if (IsPlayingMusic) return QiyuMascotExpression.Happy;
        if (_productivitySnapshot?.Focus is { Phase: "focus" }) return QiyuMascotExpression.Focus;
        if (_productivitySnapshot?.Focus is { Phase: "break" }) return QiyuMascotExpression.Happy;
        if (_pointerHovered) return QiyuMascotExpression.Curious;
        return _mascotExpression;
    }

    private double PetSlot()
    {
        if (_mascotHidden || IsVertical) return 0;
        return (_shape == IslandShape.Minimal ? 42.0 : 50.0);
    }

    private void RegisterHit(string id, Rect logicalRect)
    {
        _hitRegions[id] = new Rect(
            logicalRect.X * _scale,
            logicalRect.Y * _scale,
            logicalRect.Width * _scale,
            logicalRect.Height * _scale);
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        _hitRegions.Clear();
        _a11yActions.Clear();
        _seekTrackRect = Rect.Empty;

        var visuals = ActiveVisuals();
        var logicalRect = CurrentLogicalRect();
        var corner = CurrentCornerRadius();
        uint? attachedEdge = IsAttached ? _dock : null;
        var earRadius = IsAttached ? (_shape == IslandShape.Minimal ? 10.0 : 13.0) : 0.0;

        dc.PushTransform(new ScaleTransform(_scale, _scale));

        var outline = IslandGeometry.BuildOutline(logicalRect, corner, attachedEdge, earRadius);
        IslandGeometry.DrawSurface(dc, outline, logicalRect, _skin, visuals, IsAttached, _cloudPrimary, _cloudSecondary, _pointerUv);

        dc.PushClip(outline);

        var compactAlpha = Math.Clamp(1.0 - _progress / 0.38, 0.0, 1.0);
        var expandedAlpha = Math.Clamp((_progress - 0.32) / 0.68, 0.0, 1.0);

        if (compactAlpha > 0.01)
        {
            if (compactAlpha < 0.99) dc.PushOpacity(compactAlpha);
            DrawCompactContent(dc, logicalRect, visuals);
            if (compactAlpha < 0.99) dc.Pop();
        }

        if (expandedAlpha > 0.01)
        {
            if (expandedAlpha < 0.99) dc.PushOpacity(expandedAlpha);
            DrawExpandedContent(dc, logicalRect, visuals);
            if (expandedAlpha < 0.99) dc.Pop();
        }

        dc.Pop();

        // Living pet on top of the compact bar, drawn unclipped so its ears
        // can peek slightly over the island edge.
        DrawPeekingPet(dc, logicalRect, visuals, compactAlpha);

        if (!_dragging && _progress < 0.2 && HasNotification)
        {
            DrawNotificationPill(dc, logicalRect, _notificationSnapshot!, visuals);
        }

        dc.Pop();
    }

    // --- Living pet ---

    private void DrawPeekingPet(DrawingContext dc, Rect r, SkinVisuals visuals, double compactAlpha)
    {
        if (_mascotHidden || compactAlpha < 0.32) return;
        var size = r.Height + 10;
        Rect bounds;
        if (IsVertical)
        {
            bounds = _dock == 2
                ? new Rect(r.Right - size * 0.55, r.Y + 4, size, size)
                : new Rect(r.X - size * 0.45, r.Y + 4, size, size);
        }
        else
        {
            bounds = new Rect(r.X + 7, r.Y - 6, size, size);
        }
        var mood = EffectiveMascotMood();
        dc.PushOpacity(compactAlpha);
        LivingMascot.Draw(dc, bounds, mood, visuals, _animSeconds, _pointerHovered, IsPlayingMusic, _reduceMotion, HasNotification);
        dc.Pop();
    }

    // --- Compact content ---

    private void DrawCompactContent(DrawingContext dc, Rect r, SkinVisuals visuals)
    {
        var playing = IsPlayingMusic;
        var slot = PetSlot();

        if (IsVertical)
        {
            DrawVerticalCompact(dc, r, visuals, playing);
            return;
        }

        var cy = r.Y + r.Height / 2.0;
        var contentX = r.X + slot + 12;
        var contentRight = r.Right - 12;

        if (_shape == IslandShape.Minimal)
        {
            var hasLyric = _islandLyrics && playing && !string.IsNullOrWhiteSpace(_mediaSession?.LyricLine);
            if (hasLyric)
            {
                var lyricW = Math.Max(40, contentRight - contentX - 24);
                DrawText(dc, _mediaSession!.LyricLine!, contentX, cy - 8, lyricW, 12, visuals.TextPrimary, UiFontMedium, TextAlignment.Left);
                DrawWaveform(dc, contentRight - 16, cy, 4, 10, visuals.TextPrimary, true);
            }
            else if (playing)
            {
                DrawText(dc, _clockText, contentX, cy - 9, 50, 13.5, visuals.TextPrimary, UiFontBold, TextAlignment.Left);
                DrawWaveform(dc, contentRight - 16, cy, 4, 11, visuals.TextPrimary, true);
            }
            else
            {
                DrawText(dc, _clockText, contentX, cy - 9.5, Math.Max(40, contentRight - contentX), 14.5, visuals.TextPrimary, UiFontBold, TextAlignment.Left);
            }
            return;
        }

        if (playing)
        {
            var artRect = new Rect(contentX, cy - 11, 22, 22);
            DrawMiniArtwork(dc, artRect, visuals);
            var lineX = artRect.Right + 8;
            var line = _islandLyrics && !string.IsNullOrWhiteSpace(_mediaSession?.LyricLine)
                ? _mediaSession!.LyricLine!
                : _mediaSession?.Title ?? L10n.T("Music");
            var waveX = contentRight - 18;
            DrawText(dc, line, lineX, cy - 8.5, Math.Max(40, waveX - lineX - 8), 12.5, visuals.TextPrimary, UiFontMedium, TextAlignment.Left);
            DrawWaveform(dc, waveX, cy, 4, 12, visuals.TextPrimary, true);
        }
        else if (_productivitySnapshot?.Focus is { Phase: "focus" or "break" } focus)
        {
            var label = focus.Phase == "break" ? L10n.T("Break") : L10n.T("Focus");
            DrawText(dc, label, contentX, cy - 8, 56, 12, visuals.Accent, UiFontSemiBold, TextAlignment.Left);
            DrawText(dc, FormatCountdown(focus.RemainingSeconds), contentRight - 68, cy - 9.5, 68, 15, visuals.TextPrimary, UiFontBold, TextAlignment.Right);
        }
        else
        {
            DrawText(dc, _clockText, contentX, cy - 10, 56, 16, visuals.TextPrimary, UiFontBold, TextAlignment.Left);
            var divBrush = new SolidColorBrush(Color.FromArgb(60, visuals.TextSecondary.R, visuals.TextSecondary.G, visuals.TextSecondary.B));
            divBrush.Freeze();
            dc.DrawRectangle(divBrush, null, new Rect(contentX + 56, cy - 6.5, 1, 13));

            var dateText = DateTime.Now.ToString(
                QiyuLocalization.Current == QiyuLocale.SimplifiedChinese ? "M月d日 ddd" : "MMM d",
                CultureInfo.GetCultureInfo(QiyuLocalization.Current == QiyuLocale.SimplifiedChinese ? "zh-CN" : "en-US"));
            var temp = _dailySnapshot?.Weather is { } w ? $"{Math.Round(w.TemperatureC):0}°" : "";
            var rightW = temp.Length > 0 ? 34.0 : 0.0;
            DrawText(dc, dateText, contentX + 64, cy - 8, Math.Max(30, contentRight - (contentX + 64) - rightW - 6), 12, visuals.TextSecondary, UiFontMedium, TextAlignment.Left);
            if (temp.Length > 0)
            {
                DrawText(dc, temp, contentRight - 30, cy - 8.5, 30, 12.5, visuals.TextPrimary, UiFontSemiBold, TextAlignment.Right);
            }
        }
    }

    private void DrawVerticalCompact(DrawingContext dc, Rect r, SkinVisuals visuals, bool playing)
    {
        var cx = r.X + r.Width / 2.0;
        var y = r.Y + 10;
        var parts = _clockText.Split(':');
        var hh = parts.Length >= 2 ? parts[0] : _clockText;
        var mm = parts.Length >= 2 ? parts[1] : "";
        DrawText(dc, hh, r.X, y, r.Width, 14, visuals.TextPrimary, UiFontBold, TextAlignment.Center);
        DrawText(dc, mm, r.X, y + 18, r.Width, 14, visuals.TextPrimary, UiFontBold, TextAlignment.Center);
        if (playing)
        {
            DrawWaveform(dc, cx - 8, r.Bottom - 16, 4, 10, visuals.TextPrimary, true);
        }
    }

    // --- Expanded page shell ---

    private void DrawExpandedContent(DrawingContext dc, Rect r, SkinVisuals visuals)
    {
        var barY = r.Y + 8;

        if (!ShowingOverview && _module == QiyuModule.Focus)
        {
            DrawText(dc, L10n.T("PomodoroPrefix"), r.X + 20, barY + 2, 34, 13.5, visuals.TextPrimary, UiFontBold, TextAlignment.Left);
            DrawText(dc, L10n.T("Focus"), r.X + 49, barY + 2, 42, 13.5, visuals.Accent, UiFontBold, TextAlignment.Left);
            var quickSet = new Rect(r.X + 94, barY, 36, 22);
            RegisterHit("settings", quickSet);
            DrawText(dc, L10n.T("SettingsShort"), quickSet.X, quickSet.Y + 3, quickSet.Width, 11.5, visuals.TextSecondary, UiFontMedium, TextAlignment.Left);
        }
        else if (ShowingOverview)
        {
            DrawText(dc, L10n.T("System & devices"), r.X + 20, barY + 3, 120, 12.5, visuals.TextSecondary, UiFontSemiBold, TextAlignment.Left);
        }
        else if (_module != QiyuModule.Music)
        {
            DrawText(dc, _module.Title(), r.X + 20, barY + 3, 110, 13, visuals.TextPrimary, UiFontSemiBold, TextAlignment.Left);
        }

        var dateLabel = DateTime.Now.ToString(
            QiyuLocalization.Current == QiyuLocale.SimplifiedChinese ? "M月d日 ddd" : "MMM d, ddd",
            CultureInfo.GetCultureInfo(QiyuLocalization.Current == QiyuLocale.SimplifiedChinese ? "zh-CN" : "en-US"));
        var clockChip = new Rect(r.X + r.Width / 2.0 - 74, barY, 148, 24);
        RegisterHit("overview", clockChip);
        if (_hoveredControl == "overview")
        {
            var hoverFill = new SolidColorBrush(Color.FromArgb(24, visuals.TextPrimary.R, visuals.TextPrimary.G, visuals.TextPrimary.B));
            hoverFill.Freeze();
            dc.DrawRoundedRectangle(hoverFill, null, clockChip, 12, 12);
        }
        DrawText(dc, dateLabel, clockChip.X + 4, clockChip.Y + 4, 82, 12, visuals.TextSecondary, UiFontMedium, TextAlignment.Right);
        DrawText(dc, _clockText, clockChip.X + 92, clockChip.Y + 3, 52, 13, ShowingOverview ? visuals.Accent : visuals.TextPrimary, UiFontBold, TextAlignment.Left);

        if (IsPlayingMusic)
        {
            DrawWaveform(dc, r.Right - 96, barY + 12, 4, 12, visuals.TextPrimary, true);
        }

        var pinRect = new Rect(r.Right - 68, barY - 2, 26, 26);
        RegisterHit("keep-expanded", pinRect);
        if (_hoveredControl == "keep-expanded" || _keepExpanded)
        {
            var pinBg = new SolidColorBrush(_keepExpanded ? visuals.AccentSoft : Color.FromArgb(28, visuals.TextPrimary.R, visuals.TextPrimary.G, visuals.TextPrimary.B));
            pinBg.Freeze();
            dc.DrawEllipse(pinBg, null, new Point(pinRect.X + 13, pinRect.Y + 13), 12, 12);
        }
        DrawIcon(dc, pinRect, IconKind.Pin, _keepExpanded || _hoveredControl == "keep-expanded" ? visuals.TextPrimary : visuals.TextSecondary);

        var settingsRect = new Rect(r.Right - 38, barY - 2, 26, 26);
        RegisterHit("settings", settingsRect);
        if (_hoveredControl == "settings")
        {
            var hoverBrush = new SolidColorBrush(Color.FromArgb(28, visuals.TextPrimary.R, visuals.TextPrimary.G, visuals.TextPrimary.B));
            hoverBrush.Freeze();
            dc.DrawEllipse(hoverBrush, null, new Point(settingsRect.X + 13, settingsRect.Y + 13), 12, 12);
        }
        DrawIcon(dc, settingsRect, IconKind.Gear, _hoveredControl == "settings" ? visuals.TextPrimary : visuals.TextSecondary);

        var contentY = r.Y + TopBarH + 2;
        var contentH = r.Height - TopBarH - BottomDotsH - 6;
        var midY = contentY + contentH / 2.0 - 8;

        if (VisibleModules.Count > 1)
        {
            var prevRect = new Rect(r.X + 10, midY - 11, 22, 22);
            var nextRect = new Rect(r.Right - 32, midY - 11, 22, 22);
            RegisterHit("nav-prev", prevRect);
            RegisterHit("nav-next", nextRect);
            DrawChevronButton(dc, prevRect, IconKind.ChevronLeft, _hoveredControl == "nav-prev", visuals);
            DrawChevronButton(dc, nextRect, IconKind.ChevronRight, _hoveredControl == "nav-next", visuals);
        }

        var bodyRect = new Rect(r.X + 38, contentY, r.Width - 76, contentH);
        if (ShowingOverview)
        {
            DrawOverviewPage(dc, bodyRect, visuals);
        }
        else
        {
            switch (_module)
            {
                case QiyuModule.Music: DrawMusicPage(dc, bodyRect, visuals); break;
                case QiyuModule.Focus: DrawFocusPage(dc, bodyRect, visuals); break;
                case QiyuModule.Tasks: DrawTasksPage(dc, bodyRect, visuals); break;
                case QiyuModule.Today: DrawTodayPage(dc, bodyRect, visuals); break;
                case QiyuModule.Shelf: DrawShelfPage(dc, bodyRect, visuals); break;
                case QiyuModule.Mail: DrawMailPage(dc, bodyRect, visuals); break;
            }
        }

        DrawBottomDots(dc, r, visuals);
    }

    private void DrawBottomDots(DrawingContext dc, Rect r, SkinVisuals visuals)
    {
        var modules = VisibleModules;
        if (modules.Count <= 1) return;
        const double gap = 5.0;
        const double dotSize = 4.2;
        const double activeW = 15.0;
        var totalW = (modules.Count - 1) * (dotSize + gap) + activeW;
        var x = r.X + (r.Width - totalW) / 2.0;
        var y = r.Bottom - 10.5;

        for (var i = 0; i < modules.Count; i++)
        {
            var active = !ShowingOverview && modules[i] == _module;
            var w = active ? activeW : dotSize;
            var dotRect = new Rect(x, y, w, dotSize);
            var hitRect = new Rect(x - 3, y - 5, w + 6, dotSize + 10);
            RegisterHit($"dot-{i}", hitRect);
            var color = active ? visuals.TextPrimary : Color.FromArgb(95, visuals.TextSecondary.R, visuals.TextSecondary.G, visuals.TextSecondary.B);
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            dc.DrawRoundedRectangle(brush, null, dotRect, dotSize / 2, dotSize / 2);
            x += w + gap;
        }
    }

    private void DrawNotificationPill(DrawingContext dc, Rect islandRect, QiyuNotificationSnapshot snapshot, SkinVisuals visuals)
    {
        var item = snapshot.Items[0];
        var pillW = 286.0;
        var pillH = 46.0;
        var x = Math.Clamp(islandRect.X + (islandRect.Width - pillW) / 2.0, 12, CanvasW - pillW - 12);
        var y = _dock == 1 ? islandRect.Top - pillH - 10 : islandRect.Bottom + 10;
        var rect = new Rect(x, y, pillW, pillH);
        RegisterHit("notice-surface", rect);

        var outline = IslandGeometry.BuildOutline(rect, 20, null, 0);
        IslandGeometry.DrawSurface(dc, outline, rect, _skin, visuals, false, _cloudPrimary, _cloudSecondary, _pointerUv);

        var title = snapshot.PreviewMode == QiyuNotificationPreviewMode.Hidden ? item.AppName : item.Title;
        var body = snapshot.PreviewMode == QiyuNotificationPreviewMode.Full ? item.Body : item.AppName;

        DrawText(dc, title, rect.X + 16, rect.Y + 6, rect.Width - 52, 13, visuals.TextPrimary, UiFontSemiBold, TextAlignment.Left);
        DrawText(dc, body, rect.X + 16, rect.Y + 24, rect.Width - 52, 11.5, visuals.TextSecondary, UiFont, TextAlignment.Left);

        var dismissRect = new Rect(rect.Right - 30, rect.Y + 11, 22, 22);
        RegisterHit("notice-dismiss", dismissRect);
        DrawIcon(dc, dismissRect, IconKind.Close, visuals.TextSecondary);
    }

    // --- Shared buttons ---

    private void DrawChevronButton(DrawingContext dc, Rect rect, IconKind kind, bool hovered, SkinVisuals visuals)
    {
        var bgAlpha = hovered ? (byte)75 : (byte)42;
        var bg = new SolidColorBrush(Color.FromArgb(bgAlpha, visuals.TextSecondary.R, visuals.TextSecondary.G, visuals.TextSecondary.B));
        bg.Freeze();
        dc.DrawEllipse(bg, null, new Point(rect.X + rect.Width / 2, rect.Y + rect.Height / 2), 10.5, 10.5);
        DrawIcon(dc, rect, kind, hovered ? visuals.TextPrimary : visuals.TextSecondary, 0.9);
    }

    private enum IconKind
    {
        Play, Pause, Prev, Next, Speaker, SpeakerMuted, Gear, Pin,
        ChevronLeft, ChevronRight, Reset, Close, MusicNote
    }

    private static void DrawIcon(DrawingContext dc, Rect rect, IconKind kind, Color color, double scale = 1.0)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        var pen = new Pen(brush, 1.6)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };
        pen.Freeze();

        var cx = rect.X + rect.Width / 2;
        var cy = rect.Y + rect.Height / 2;
        var s = Math.Min(rect.Width, rect.Height) / 2 * scale;

        void Triangle(Point a, Point b, Point c)
        {
            var geo = new StreamGeometry();
            using var ctx = geo.Open();
            ctx.BeginFigure(a, true, true);
            ctx.LineTo(b, true, false);
            ctx.LineTo(c, true, false);
            geo.Freeze();
            dc.DrawGeometry(brush, null, geo);
        }

        switch (kind)
        {
            case IconKind.Play:
                Triangle(new Point(cx - 0.38 * s, cy - 0.55 * s), new Point(cx + 0.56 * s, cy), new Point(cx - 0.38 * s, cy + 0.55 * s));
                break;

            case IconKind.Pause:
                dc.DrawRoundedRectangle(brush, null, new Rect(cx - 0.34 * s, cy - 0.55 * s, 0.26 * s, 1.1 * s), 1.4, 1.4);
                dc.DrawRoundedRectangle(brush, null, new Rect(cx + 0.08 * s, cy - 0.55 * s, 0.26 * s, 1.1 * s), 1.4, 1.4);
                break;

            case IconKind.Prev:
                dc.DrawRoundedRectangle(brush, null, new Rect(cx - 0.6 * s, cy - 0.55 * s, 0.2 * s, 1.1 * s), 1, 1);
                Triangle(new Point(cx + 0.5 * s, cy - 0.55 * s), new Point(cx - 0.26 * s, cy), new Point(cx + 0.5 * s, cy + 0.55 * s));
                break;

            case IconKind.Next:
                dc.DrawRoundedRectangle(brush, null, new Rect(cx + 0.4 * s, cy - 0.55 * s, 0.2 * s, 1.1 * s), 1, 1);
                Triangle(new Point(cx - 0.5 * s, cy - 0.55 * s), new Point(cx + 0.26 * s, cy), new Point(cx - 0.5 * s, cy + 0.55 * s));
                break;

            case IconKind.Speaker:
            case IconKind.SpeakerMuted:
            {
                var body = new StreamGeometry();
                using (var ctx = body.Open())
                {
                    ctx.BeginFigure(new Point(cx - 0.42 * s, cy - 0.22 * s), true, true);
                    ctx.LineTo(new Point(cx - 0.12 * s, cy - 0.22 * s), true, false);
                    ctx.LineTo(new Point(cx + 0.16 * s, cy - 0.5 * s), true, false);
                    ctx.LineTo(new Point(cx + 0.16 * s, cy + 0.5 * s), true, false);
                    ctx.LineTo(new Point(cx - 0.12 * s, cy + 0.22 * s), true, false);
                    ctx.LineTo(new Point(cx - 0.42 * s, cy + 0.22 * s), true, false);
                }
                body.Freeze();
                dc.DrawGeometry(brush, null, body);

                if (kind == IconKind.SpeakerMuted)
                {
                    dc.DrawLine(pen, new Point(cx + 0.1 * s, cy - 0.35 * s), new Point(cx + 0.62 * s, cy + 0.35 * s));
                }
                else
                {
                    var arc1 = new StreamGeometry();
                    using (var ctx = arc1.Open())
                    {
                        ctx.BeginFigure(new Point(cx + 0.26 * s, cy - 0.28 * s), false, false);
                        ctx.ArcTo(new Point(cx + 0.26 * s, cy + 0.28 * s), new Size(0.42 * s, 0.42 * s), 0, false, SweepDirection.Clockwise, true, false);
                    }
                    arc1.Freeze();
                    dc.DrawGeometry(null, pen, arc1);
                }
                break;
            }

            case IconKind.Gear:
            {
                var ring = new Pen(brush, 1.5);
                ring.Freeze();
                dc.DrawEllipse(null, ring, new Point(cx, cy), 0.42 * s, 0.42 * s);
                for (var k = 0; k < 8; k++)
                {
                    var a = k * Math.PI / 4;
                    var x1 = cx + Math.Cos(a) * 0.56 * s;
                    var y1 = cy + Math.Sin(a) * 0.56 * s;
                    var x2 = cx + Math.Cos(a) * 0.8 * s;
                    var y2 = cy + Math.Sin(a) * 0.8 * s;
                    dc.DrawLine(pen, new Point(x1, y1), new Point(x2, y2));
                }
                break;
            }

            case IconKind.Pin:
            {
                var head = new Pen(brush, 1.5);
                head.Freeze();
                dc.DrawEllipse(null, head, new Point(cx, cy - 0.18 * s), 0.34 * s, 0.34 * s);
                dc.DrawLine(head, new Point(cx, cy + 0.16 * s), new Point(cx, cy + 0.7 * s));
                break;
            }

            case IconKind.ChevronLeft:
            case IconKind.ChevronRight:
            {
                var dir = kind == IconKind.ChevronLeft ? -1 : 1;
                var geo = new StreamGeometry();
                using (var ctx = geo.Open())
                {
                    ctx.BeginFigure(new Point(cx - 0.2 * s * dir, cy - 0.4 * s), false, false);
                    ctx.LineTo(new Point(cx + 0.24 * s * dir, cy), true, false);
                    ctx.LineTo(new Point(cx - 0.2 * s * dir, cy + 0.4 * s), true, false);
                }
                geo.Freeze();
                dc.DrawGeometry(null, pen, geo);
                break;
            }

            case IconKind.Reset:
            {
                var geo = new StreamGeometry();
                using (var ctx = geo.Open())
                {
                    ctx.BeginFigure(new Point(cx + 0.34 * s, cy - 0.5 * s), false, false);
                    ctx.ArcTo(new Point(cx + 0.5 * s, cy + 0.12 * s), new Size(0.55 * s, 0.55 * s), 0, true, SweepDirection.Clockwise, true, false);
                    ctx.ArcTo(new Point(cx - 0.5 * s, cy + 0.12 * s), new Size(0.55 * s, 0.55 * s), 0, true, SweepDirection.Clockwise, true, false);
                }
                geo.Freeze();
                dc.DrawGeometry(null, pen, geo);
                var arrow = new StreamGeometry();
                using (var ctx = arrow.Open())
                {
                    ctx.BeginFigure(new Point(cx + 0.06 * s, cy - 0.62 * s), true, true);
                    ctx.LineTo(new Point(cx + 0.52 * s, cy - 0.52 * s), true, false);
                    ctx.LineTo(new Point(cx + 0.16 * s, cy - 0.2 * s), true, false);
                }
                arrow.Freeze();
                dc.DrawGeometry(brush, null, arrow);
                break;
            }

            case IconKind.Close:
            {
                dc.DrawLine(pen, new Point(cx - 0.32 * s, cy - 0.32 * s), new Point(cx + 0.32 * s, cy + 0.32 * s));
                dc.DrawLine(pen, new Point(cx + 0.32 * s, cy - 0.32 * s), new Point(cx - 0.32 * s, cy + 0.32 * s));
                break;
            }

            case IconKind.MusicNote:
            {
                var head = new Pen(brush, 1.6);
                head.Freeze();
                dc.DrawEllipse(brush, null, new Point(cx - 0.28 * s, cy + 0.34 * s), 0.24 * s, 0.19 * s);
                dc.DrawEllipse(brush, null, new Point(cx + 0.34 * s, cy + 0.2 * s), 0.24 * s, 0.19 * s);
                dc.DrawLine(head, new Point(cx - 0.06 * s, cy + 0.3 * s), new Point(cx - 0.06 * s, cy - 0.5 * s));
                dc.DrawLine(head, new Point(cx + 0.56 * s, cy + 0.16 * s), new Point(cx + 0.56 * s, cy - 0.64 * s));
                dc.DrawLine(head, new Point(cx - 0.06 * s, cy - 0.5 * s), new Point(cx + 0.56 * s, cy - 0.64 * s));
                break;
            }
        }
    }

    private void DrawMiniArtwork(DrawingContext dc, Rect rect, SkinVisuals visuals)
    {
        var clip = new RectangleGeometry(rect, 7, 7);
        clip.Freeze();
        dc.PushClip(clip);
        if (_mediaArtwork != null)
        {
            dc.DrawImage(_mediaArtwork, rect);
        }
        else
        {
            var grad = new LinearGradientBrush(Color.FromRgb(0xB8, 0x45, 0xF5), Color.FromRgb(0xEC, 0x3D, 0x9B), 45);
            grad.Freeze();
            dc.DrawRectangle(grad, null, rect);
            DrawIcon(dc, rect, IconKind.MusicNote, Colors.White);
        }
        dc.Pop();
    }

    private void DrawWaveform(DrawingContext dc, double x, double cy, int count, double maxHeight, Color color, bool animated)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        for (var i = 0; i < count; i++)
        {
            var phase = animated && !_reduceMotion
                ? 0.3 + 0.7 * Math.Abs(Math.Sin(_animSeconds * 5.4 + i * 1.15))
                : 0.35 + (i % 2) * 0.25;
            var h = Math.Max(3.0, maxHeight * phase);
            dc.DrawRoundedRectangle(brush, null, new Rect(x + i * 4.5, cy - h / 2.0, 2.3, h), 1.15, 1.15);
        }
    }

    private void DrawText(DrawingContext dc, string text, double x, double y, double maxWidth, double size, Color color, Typeface typeface, TextAlignment alignment)
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 2) return;
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        var ft = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, typeface, size, brush, DpiScale)
        {
            MaxTextWidth = maxWidth,
            MaxLineCount = 1,
            Trimming = TextTrimming.CharacterEllipsis,
            TextAlignment = alignment
        };
        dc.DrawText(ft, new Point(x, y));
    }

    private void DrawMultiLineText(DrawingContext dc, string text, double x, double y, double maxWidth, double maxHeight, double size, Color color, Typeface typeface, int maxLines = 3)
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 2) return;
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        var ft = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, typeface, size, brush, DpiScale)
        {
            MaxTextWidth = maxWidth,
            MaxTextHeight = maxHeight,
            MaxLineCount = maxLines,
            Trimming = TextTrimming.CharacterEllipsis,
            LineHeight = size * 1.38
        };
        dc.DrawText(ft, new Point(x, y));
    }

    private static string FormatTimeMs(double ms)
    {
        var total = Math.Max(0, (int)(ms / 1000.0));
        return $"{total / 60:00}:{total % 60:00}";
    }

    private static string FormatCountdown(ulong seconds)
    {
        var mins = seconds / 60;
        var secs = seconds % 60;
        return $"{mins:00}:{secs:00}";
    }
}

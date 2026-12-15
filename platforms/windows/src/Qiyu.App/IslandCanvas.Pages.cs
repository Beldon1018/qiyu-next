using System.Windows;
using System.Windows.Media;

namespace Qiyu.Next;

public sealed partial class IslandCanvas
{
    private void DrawMusicPage(DrawingContext dc, Rect body, SkinVisuals visuals)
    {
        var session = _mediaSession;
        if (session == null)
        {
            var iconRect = new Rect(body.X + 8, body.Y + 18, 58, 58);
            var bg = new SolidColorBrush(visuals.CardFill);
            bg.Freeze();
            dc.DrawRoundedRectangle(bg, null, iconRect, 14, 14);
            DrawIcon(dc, new Rect(iconRect.X + 14, iconRect.Y + 14, 30, 30), IconKind.MusicNote, visuals.TextSecondary);
            DrawText(dc, L10n.T("No music playing"), body.X + 82, body.Y + 34, body.Width - 90, 16, visuals.TextPrimary, UiFontSemiBold, TextAlignment.Left);
            DrawText(dc, L10n.T("Play music in any desktop player to control it here."), body.X + 82, body.Y + 60, body.Width - 90, 12, visuals.TextSecondary, UiFont, TextAlignment.Left);
            return;
        }

        var leftW = body.Width * 0.56;
        var divX = body.X + leftW + 12;
        var rightX = divX + 12;
        var rightW = Math.Max(40, body.Right - rightX);

        var artRect = new Rect(body.X, body.Y + 4, 54, 54);
        var artClip = new RectangleGeometry(artRect, 14, 14);
        artClip.Freeze();
        dc.PushClip(artClip);
        if (_mediaArtwork != null)
        {
            dc.DrawImage(_mediaArtwork, artRect);
        }
        else
        {
            var grad = new LinearGradientBrush(Color.FromRgb(0xB8, 0x45, 0xF5), Color.FromRgb(0xEC, 0x3D, 0x9B), 45);
            grad.Freeze();
            dc.DrawRectangle(grad, null, artRect);
            DrawIcon(dc, new Rect(artRect.X + 13, artRect.Y + 13, 28, 28), IconKind.MusicNote, Colors.White);
        }
        dc.Pop();

        var infoX = artRect.Right + 12;
        var infoW = Math.Max(40, leftW - 66);
        DrawText(dc, session.Title, infoX, body.Y + 10, infoW, 14.5, visuals.TextPrimary, UiFontBold, TextAlignment.Left);
        var sub = string.IsNullOrWhiteSpace(session.Album)
            ? (string.IsNullOrWhiteSpace(session.Artist) ? session.Source : session.Artist)
            : $"{session.Artist} · {session.Album}";
        DrawText(dc, sub, infoX, body.Y + 32, infoW, 11.5, visuals.TextSecondary, UiFont, TextAlignment.Left);

        var posMs = _mediaSeekPreviewMs ?? session.PositionMs;
        var ratio = session.DurationMs > 0 ? Math.Clamp(posMs / session.DurationMs, 0, 1) : 0;
        var trackY = body.Y + 72;
        var trackRect = new Rect(body.X, trackY, leftW, 4.0);
        _seekTrackRect = new Rect(trackRect.X * _scale, trackRect.Y * _scale, trackRect.Width * _scale, trackRect.Height * _scale);

        var trackBg = new SolidColorBrush(Color.FromArgb(90, visuals.TextSecondary.R, visuals.TextSecondary.G, visuals.TextSecondary.B));
        trackBg.Freeze();
        var filledBrush = new SolidColorBrush(visuals.TextPrimary);
        filledBrush.Freeze();
        dc.DrawRoundedRectangle(trackBg, null, trackRect, 2.0, 2.0);
        if (ratio > 0)
        {
            dc.DrawRoundedRectangle(filledBrush, null, new Rect(trackRect.X, trackRect.Y, Math.Max(4, trackRect.Width * ratio), trackRect.Height), 2.0, 2.0);
        }

        DrawText(dc, FormatTimeMs(posMs), body.X, trackY + 9, 52, 11, visuals.TextPrimary, UiFont, TextAlignment.Left);
        var remaining = Math.Max(0, session.DurationMs - posMs);
        DrawText(dc, "-" + FormatTimeMs(remaining), body.X + leftW - 56, trackY + 9, 56, 11, visuals.TextPrimary, UiFont, TextAlignment.Right);

        var divBrush = new SolidColorBrush(Color.FromArgb(65, visuals.TextSecondary.R, visuals.TextSecondary.G, visuals.TextSecondary.B));
        divBrush.Freeze();
        dc.DrawRectangle(divBrush, null, new Rect(divX, body.Y + 8, 1.0, 92));

        if (!string.IsNullOrWhiteSpace(session.LyricLine))
        {
            DrawMultiLineText(dc, session.LyricLine!, rightX, body.Y + 26, rightW, 74, 13.5, visuals.TextPrimary, UiFontSemiBold, maxLines: 3);
        }
        else
        {
            DrawText(dc, L10n.T("No lyrics"), rightX, body.Y + 42, rightW, 12.5, visuals.TextSecondary, UiFont, TextAlignment.Left);
        }

        var ctrlY = body.Bottom - 36;
        var center = body.X + body.Width / 2.0;

        var ciRect = new Rect(body.X + 20, ctrlY + 2, 28, 28);
        RegisterHit("media-lyrics-toggle", ciRect);
        DrawText(dc, L10n.T("LyricChar"), ciRect.X, ciRect.Y + 4, ciRect.Width, 16,
            _islandLyrics ? visuals.TextPrimary : visuals.TextSecondary, UiFontBold, TextAlignment.Center);

        var prevRect = new Rect(center - 68, ctrlY, 32, 32);
        var playRect = new Rect(center - 18, ctrlY - 2, 36, 36);
        var nextRect = new Rect(center + 36, ctrlY, 32, 32);
        RegisterHit("media-prev", prevRect);
        RegisterHit("media-toggle", playRect);
        RegisterHit("media-next", nextRect);

        DrawHoverCircle(dc, prevRect, _hoveredControl == "media-prev", visuals);
        DrawHoverCircle(dc, playRect, _hoveredControl == "media-toggle", visuals);
        DrawHoverCircle(dc, nextRect, _hoveredControl == "media-next", visuals);
        DrawIcon(dc, prevRect, IconKind.Prev, visuals.TextPrimary, 1.05);
        DrawIcon(dc, playRect, session.State == "playing" ? IconKind.Pause : IconKind.Play, visuals.TextPrimary, 1.05);
        DrawIcon(dc, nextRect, IconKind.Next, visuals.TextPrimary, 1.05);

        var lyricPill = new Rect(body.Right - 118, ctrlY + 3, 76, 26);
        RegisterHit("media-lyrics-toggle", lyricPill);
        var pillBg = new SolidColorBrush(visuals.CardFill);
        pillBg.Freeze();
        dc.DrawRoundedRectangle(pillBg, null, lyricPill, 13, 13);
        DrawText(dc, L10n.T("Island lyrics"), lyricPill.X + 4, lyricPill.Y + 5, lyricPill.Width - 8, 11.5,
            _islandLyrics ? visuals.TextPrimary : visuals.TextSecondary, UiFontMedium, TextAlignment.Center);

        var muteRect = new Rect(body.Right - 32, ctrlY + 2, 28, 28);
        RegisterHit("media-mute", muteRect);
        DrawHoverCircle(dc, muteRect, _hoveredControl == "media-mute", visuals);
        DrawIcon(dc, muteRect, session.SystemMuted == true ? IconKind.SpeakerMuted : IconKind.Speaker, visuals.TextPrimary, 0.95);
    }

    private void DrawFocusPage(DrawingContext dc, Rect body, SkinVisuals visuals)
    {
        var focus = _productivitySnapshot?.Focus ?? new QiyuProductivityFocus("idle", 1500, 1500);
        var ratio = focus.TotalSeconds > 0 ? Math.Clamp(1.0 - focus.RemainingSeconds / (double)focus.TotalSeconds, 0, 1) : 0;

        var coralStart = Color.FromRgb(0xFF, 0x4D, 0x6D);
        var coralEnd = Color.FromRgb(0xE8, 0x17, 0x5D);

        var dialR = 40.0;
        var dialCx = body.X + 58;
        var dialCy = body.Y + body.Height / 2.0 - 4;

        var glowBrush = new RadialGradientBrush(
            Color.FromArgb(62, 0xFF, 0x3B, 0x6B),
            Color.FromArgb(0, 0xFF, 0x3B, 0x6B));
        glowBrush.Freeze();
        dc.DrawEllipse(glowBrush, null, new Point(dialCx, dialCy), dialR + 11, dialR + 11);

        var ringBrush = new LinearGradientBrush(coralStart, coralEnd, 45);
        ringBrush.Freeze();
        var ringPen = new Pen(ringBrush, 6.5);
        ringPen.Freeze();
        dc.DrawEllipse(null, ringPen, new Point(dialCx, dialCy), dialR, dialR);

        if (ratio > 0.005)
        {
            DrawArc(dc, dialCx, dialCy, dialR, -90, -90 + 360 * ratio, Colors.White, 6.5);
        }

        // Minimal stopwatch mark in the dial center.
        var watchPen = new Pen(new SolidColorBrush(visuals.TextPrimary), 1.8)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };
        watchPen.Freeze();
        dc.DrawEllipse(null, watchPen, new Point(dialCx, dialCy + 2), 13, 13);
        dc.DrawLine(watchPen, new Point(dialCx, dialCy + 2), new Point(dialCx, dialCy - 6));
        dc.DrawLine(watchPen, new Point(dialCx, dialCy - 11), new Point(dialCx, dialCy - 15));

        var rx = body.X + 126;
        var rw = body.Right - rx;
        var phaseLabel = focus.Phase switch
        {
            "focus" => L10n.T("Focusing"),
            "break" => L10n.T("On Break"),
            "paused" => L10n.T("Paused"),
            _ => L10n.T("Focus time")
        };

        var timeCenter = rx + rw / 2.0 - 8;
        DrawText(dc, FormatCountdown(focus.RemainingSeconds), timeCenter - 78, body.Y + 6, 156, 36, visuals.TextPrimary, UiFontBold, TextAlignment.Center);

        var resetRect = new Rect(timeCenter + 66, body.Y + 16, 26, 26);
        RegisterHit("focus-reset", resetRect);
        var resetBg = new SolidColorBrush(visuals.CardFill);
        resetBg.Freeze();
        dc.DrawEllipse(resetBg, null, new Point(resetRect.X + 13, resetRect.Y + 13), 12.5, 12.5);
        DrawIcon(dc, resetRect, IconKind.Reset, visuals.TextPrimary, 0.85);

        DrawText(dc, phaseLabel, rx, body.Y + 52, rw, 12, visuals.TextSecondary, UiFontMedium, TextAlignment.Center);

        var btnY = body.Bottom - 46;
        var playW = 46.0;
        var sideW = 86.0;
        var gap = 10.0;
        var totalBtnW = sideW * 2 + playW + gap * 2;
        var startX = rx + (rw - totalBtnW) / 2.0;

        var focusBtn = new Rect(startX, btnY, sideW, 32);
        var playBtn = new Rect(focusBtn.Right + gap, btnY, playW, 32);
        var breakBtn = new Rect(playBtn.Right + gap, btnY, sideW, 32);

        RegisterHit("focus-toggle", playBtn);
        RegisterHit("focus-reset", breakBtn);

        var roseFill = new SolidColorBrush(visuals.IsLight ? Color.FromRgb(0xF3, 0xDF, 0xDF) : Color.FromRgb(0x4A, 0x26, 0x2D));
        roseFill.Freeze();
        dc.DrawRoundedRectangle(roseFill, null, focusBtn, 16, 16);
        DrawText(dc, L10n.T("Focus"), focusBtn.X, focusBtn.Y + 8, focusBtn.Width, 12.5,
            visuals.IsLight ? Color.FromRgb(0xC8, 0x28, 0x45) : Color.FromRgb(0xFF, 0x9A, 0xA8), UiFontSemiBold, TextAlignment.Center);

        var playFill = new SolidColorBrush(Color.FromRgb(0xF2, 0x1F, 0x55));
        playFill.Freeze();
        dc.DrawRoundedRectangle(playFill, null, playBtn, 16, 16);
        DrawIcon(dc, playBtn, focus.Phase is "focus" or "break" ? IconKind.Pause : IconKind.Play, Colors.White, 0.8);

        var restFill = new SolidColorBrush(visuals.CardFill);
        restFill.Freeze();
        dc.DrawRoundedRectangle(restFill, null, breakBtn, 16, 16);
        DrawText(dc, L10n.T("Break"), breakBtn.X, breakBtn.Y + 8, breakBtn.Width, 12.5, visuals.TextPrimary, UiFontMedium, TextAlignment.Center);
    }

    private void DrawTasksPage(DrawingContext dc, Rect body, SkinVisuals visuals)
    {
        var tasks = _productivitySnapshot?.Tasks ?? new List<QiyuProductivityTask>();
        var addRect = new Rect(body.Right - 80, body.Y + 2, 80, 26);
        RegisterHit("task-add", addRect);
        var cardBrush = new SolidColorBrush(visuals.CardFill);
        cardBrush.Freeze();
        dc.DrawRoundedRectangle(cardBrush, null, addRect, 13, 13);
        DrawText(dc, "+ " + L10n.T("Add"), addRect.X, addRect.Y + 5, addRect.Width, 12, visuals.TextPrimary, UiFontSemiBold, TextAlignment.Center);

        if (tasks.Count == 0)
        {
            DrawText(dc, L10n.T("No tasks yet"), body.X, body.Y + 56, body.Width, 14, visuals.TextSecondary, UiFontMedium, TextAlignment.Center);
            return;
        }

        var y = body.Y + 34;
        foreach (var task in tasks.Take(4))
        {
            var row = new Rect(body.X, y, body.Width, 28);
            var toggleRect = new Rect(row.X, row.Y, row.Width - 28, row.Height);
            var delRect = new Rect(row.Right - 24, row.Y + 3, 22, 22);
            RegisterHit("task-toggle-" + task.Id, toggleRect);
            RegisterHit("task-delete-" + task.Id, delRect);

            var checkPen = new Pen(new SolidColorBrush(task.Completed ? visuals.Accent : visuals.TextSecondary), 1.6);
            checkPen.Freeze();
            dc.DrawEllipse(task.Completed ? new SolidColorBrush(visuals.Accent) : null, checkPen, new Point(row.X + 10, row.Y + 14), 7, 7);
            DrawText(dc, task.Title, row.X + 26, row.Y + 5, row.Width - 62, 13,
                task.Completed ? visuals.TextSecondary : visuals.TextPrimary, UiFontMedium, TextAlignment.Left);
            DrawIcon(dc, delRect, IconKind.Close, visuals.TextSecondary, 0.7);
            y += 30;
        }
    }

    private void DrawTodayPage(DrawingContext dc, Rect body, SkinVisuals visuals)
    {
        var weather = _dailySnapshot?.Weather;
        var cardBrush = new SolidColorBrush(visuals.CardFill);
        cardBrush.Freeze();

        var weatherCard = new Rect(body.X, body.Y + 6, body.Width * 0.44, body.Height - 14);
        dc.DrawRoundedRectangle(cardBrush, null, weatherCard, 14, 14);

        if (weather != null)
        {
            DrawText(dc, weather.Location, weatherCard.X + 14, weatherCard.Y + 12, weatherCard.Width - 28, 13, visuals.TextSecondary, UiFontMedium, TextAlignment.Left);
            DrawText(dc, $"{Math.Round(weather.TemperatureC):0}°", weatherCard.X + 14, weatherCard.Y + 34, weatherCard.Width - 28, 34, visuals.TextPrimary, UiFontBold, TextAlignment.Left);
            DrawText(dc, $"H:{Math.Round(weather.HighC):0}°  L:{Math.Round(weather.LowC):0}°  {Math.Round(weather.Humidity):0}%",
                weatherCard.X + 14, weatherCard.Bottom - 26, weatherCard.Width - 28, 11.5, visuals.TextSecondary, UiFontMedium, TextAlignment.Left);
        }
        else
        {
            DrawText(dc, QiyuSettingsStore.WeatherCity, weatherCard.X + 14, weatherCard.Y + 24, weatherCard.Width - 28, 14, visuals.TextPrimary, UiFontSemiBold, TextAlignment.Left);
            DrawText(dc, L10n.T("Weather unavailable"), weatherCard.X + 14, weatherCard.Y + 52, weatherCard.Width - 28, 12, visuals.TextSecondary, UiFont, TextAlignment.Left);
        }

        var calX = weatherCard.Right + 14;
        var calW = body.Right - calX;
        var entries = _dailySnapshot?.Calendar.Entries ?? new List<QiyuCalendarEntry>();
        DrawText(dc, L10n.T("Today"), calX, body.Y + 10, calW, 13, visuals.TextPrimary, UiFontSemiBold, TextAlignment.Left);
        if (entries.Count == 0)
        {
            DrawText(dc, L10n.T("No events today"), calX, body.Y + 44, calW, 12.5, visuals.TextSecondary, UiFont, TextAlignment.Left);
            return;
        }
        var y = body.Y + 36;
        foreach (var entry in entries.Take(3))
        {
            DrawText(dc, entry.TimeLabel, calX, y, 52, 11.5, visuals.Accent, UiFontSemiBold, TextAlignment.Left);
            DrawText(dc, entry.Title, calX + 56, y, calW - 56, 12.5, visuals.TextPrimary, UiFontMedium, TextAlignment.Left);
            y += 28;
        }
    }

    private void DrawShelfPage(DrawingContext dc, Rect body, SkinVisuals visuals)
    {
        var items = _shelfSnapshot?.Items ?? new List<QiyuClipboardItem>();
        if (items.Count > 0)
        {
            var clearRect = new Rect(body.Right - 64, body.Y + 2, 64, 24);
            RegisterHit("shelf-clear", clearRect);
            DrawText(dc, L10n.T("Clear"), clearRect.X, clearRect.Y + 4, clearRect.Width, 12, visuals.TextSecondary, UiFontMedium, TextAlignment.Right);
        }

        if (items.Count == 0)
        {
            DrawText(dc, L10n.T("Shelf is empty"), body.X, body.Y + 56, body.Width, 14, visuals.TextSecondary, UiFontMedium, TextAlignment.Center);
            return;
        }

        var y = body.Y + 30;
        var cardBrush = new SolidColorBrush(visuals.CardFill);
        cardBrush.Freeze();
        foreach (var item in items.Take(3))
        {
            var row = new Rect(body.X, y, body.Width, 34);
            dc.DrawRoundedRectangle(cardBrush, null, row, 10, 10);
            RegisterHit("shelf-copy-" + item.Id, new Rect(row.X, row.Y, row.Width - 52, row.Height));
            var pinRect = new Rect(row.Right - 50, row.Y + 6, 22, 22);
            var delRect = new Rect(row.Right - 24, row.Y + 6, 22, 22);
            RegisterHit("shelf-pin-" + item.Id, pinRect);
            RegisterHit("shelf-del-" + item.Id, delRect);

            var clean = item.Text.Replace('\r', ' ').Replace('\n', ' ').Trim();
            DrawText(dc, clean, row.X + 12, row.Y + 9, row.Width - 68, 12.5, visuals.TextPrimary, UiFont, TextAlignment.Left);
            DrawIcon(dc, pinRect, IconKind.Pin, item.Pinned ? visuals.Accent : visuals.TextSecondary, 0.75);
            DrawIcon(dc, delRect, IconKind.Close, visuals.TextSecondary, 0.7);
            y += 39;
        }
    }

    private void DrawMailPage(DrawingContext dc, Rect body, SkinVisuals visuals)
    {
        var mail = _mailSnapshot;
        var refreshRect = new Rect(body.Right - 28, body.Y + 2, 24, 24);
        RegisterHit("mail-refresh", refreshRect);
        DrawIcon(dc, refreshRect, IconKind.Reset, visuals.TextSecondary, 0.8);

        if (mail == null || mail.State is QiyuMailState.Disabled or QiyuMailState.NeedsSetup)
        {
            DrawText(dc, L10n.T("Configure mail in Settings"), body.X, body.Y + 56, body.Width, 13.5, visuals.TextSecondary, UiFontMedium, TextAlignment.Center);
            return;
        }

        var y = body.Y + 8;
        if (!string.IsNullOrEmpty(mail.VerificationCode))
        {
            var codeRect = new Rect(body.X, y, body.Width - 36, 36);
            RegisterHit("mail-copy-code", codeRect);
            var accentSoft = new SolidColorBrush(visuals.AccentSoft);
            accentSoft.Freeze();
            dc.DrawRoundedRectangle(accentSoft, null, codeRect, 12, 12);
            DrawText(dc, $"{L10n.T("Code")}: {mail.VerificationCode}", codeRect.X + 14, codeRect.Y + 9, codeRect.Width - 28, 15, visuals.Accent, UiFontBold, TextAlignment.Left);
            y += 44;
        }

        foreach (var msg in mail.Messages.Take(3))
        {
            DrawText(dc, msg.Subject, body.X, y, body.Width - 70, 12.5, visuals.TextPrimary, UiFontMedium, TextAlignment.Left);
            DrawText(dc, msg.ReceivedLabel, body.Right - 66, y + 1, 66, 11, visuals.TextSecondary, UiFont, TextAlignment.Right);
            y += 26;
        }
    }

    private void DrawOverviewPage(DrawingContext dc, Rect body, SkinVisuals visuals)
    {
        var cardBrush = new SolidColorBrush(visuals.CardFill);
        cardBrush.Freeze();

        var t = _telemetrySnapshot;
        var cpu = t?.CpuPercent is { } c ? $"{Math.Round(c):0}%" : "--";
        var mem = t is { MemoryTotalBytes: > 0 } ? $"{Math.Round(t.MemoryUsedBytes * 100.0 / t.MemoryTotalBytes):0}%" : "--";
        var gpu = t?.GpuPercent is { } g ? $"{Math.Round(g):0}%" : "--";

        var tileW = (body.Width - 96) / 3.0;
        var metrics = new[] { ("CPU", cpu), ("MEM", mem), ("GPU", gpu) };
        for (var i = 0; i < metrics.Length; i++)
        {
            var tile = new Rect(body.X + i * (tileW + 8), body.Y + 8, tileW, 64);
            dc.DrawRoundedRectangle(cardBrush, null, tile, 14, 14);
            DrawText(dc, metrics[i].Item1, tile.X + 10, tile.Y + 9, tile.Width - 20, 11, visuals.TextSecondary, UiFontSemiBold, TextAlignment.Left);
            DrawText(dc, metrics[i].Item2, tile.X + 10, tile.Y + 29, tile.Width - 20, 20, visuals.TextPrimary, UiFontBold, TextAlignment.Left);
        }

        if (!_mascotHidden)
        {
            var mascotBox = new Rect(body.Right - 70, body.Y + 8, 66, 64);
            dc.DrawRoundedRectangle(cardBrush, null, mascotBox, 16, 16);
            LivingMascot.Draw(dc, new Rect(mascotBox.X + 9, mascotBox.Y + 6, 48, 48),
                EffectiveMascotMood(), visuals, _animSeconds, _pointerHovered, IsPlayingMusic, _reduceMotion, HasNotification);
        }

        var bottomRect = new Rect(body.X, body.Y + 84, body.Width, 48);
        dc.DrawRoundedRectangle(cardBrush, null, bottomRect, 14, 14);
        var device = _wirelessSnapshot?.Devices.FirstOrDefault(d => d.Connected);
        if (device != null)
        {
            var parts = string.Join("  ", device.BatteryParts.Where(p => p.Level.HasValue).Select(p => $"{p.Label} {p.Level}%"));
            DrawText(dc, device.Name, bottomRect.X + 14, bottomRect.Y + 7, bottomRect.Width - 28, 13, visuals.TextPrimary, UiFontSemiBold, TextAlignment.Left);
            DrawText(dc, string.IsNullOrEmpty(parts) ? L10n.T("Connected") : parts, bottomRect.X + 14, bottomRect.Y + 26, bottomRect.Width - 28, 11.5, visuals.TextSecondary, UiFontMedium, TextAlignment.Left);
        }
        else
        {
            var lunar = t?.LunarLabel ?? "";
            DrawText(dc, string.IsNullOrEmpty(lunar) ? L10n.T("No wireless devices connected") : $"{t!.DateLabel}  ·  {lunar}",
                bottomRect.X + 14, bottomRect.Y + 15, bottomRect.Width - 28, 12.5, visuals.TextSecondary, UiFontMedium, TextAlignment.Left);
        }
    }

    private void DrawHoverCircle(DrawingContext dc, Rect rect, bool hovered, SkinVisuals visuals)
    {
        if (!hovered) return;
        var bg = new SolidColorBrush(Color.FromArgb(32, visuals.TextPrimary.R, visuals.TextPrimary.G, visuals.TextPrimary.B));
        bg.Freeze();
        dc.DrawEllipse(bg, null, new Point(rect.X + rect.Width / 2, rect.Y + rect.Height / 2), rect.Width / 2, rect.Height / 2);
    }

    private static void DrawArc(DrawingContext dc, double cx, double cy, double radius, double startDeg, double endDeg, Color color, double thickness)
    {
        var startRad = startDeg * Math.PI / 180.0;
        var endRad = endDeg * Math.PI / 180.0;
        var start = new Point(cx + radius * Math.Cos(startRad), cy + radius * Math.Sin(startRad));
        var end = new Point(cx + radius * Math.Cos(endRad), cy + radius * Math.Sin(endRad));
        var largeArc = Math.Abs(endDeg - startDeg) > 180.0;

        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(start, false, false);
            ctx.ArcTo(end, new Size(radius, radius), 0, largeArc, SweepDirection.Clockwise, true, false);
        }
        geo.Freeze();
        var pen = new Pen(new SolidColorBrush(color), thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        pen.Freeze();
        dc.DrawGeometry(null, pen, geo);
    }
}

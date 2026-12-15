using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

namespace Qiyu.Next;

public partial class MainWindow
{
    private void DropIsland((int X, int Y) cursor)
    {
        var monitor = MonitorService.At(_handle, cursor);
        var dpi = monitor.Dpi / 96d;
        var work = monitor.Work.ToDip(dpi);
        var x = cursor.X / dpi - work.X;
        var y = cursor.Y / dpi - work.Y;
        var compact = Island.CompactRect;
        var centerX = x + compact.Width / 2 - _grabOffset.X;
        var centerY = y + compact.Height / 2 - _grabOffset.Y;

        var edge = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)
            ? null
            : IslandPlacement.Snap(centerX, centerY, work.Width, work.Height, _scale);

        var expandedW = 472.0 * _scale;
        var expandedH = 216.0 * _scale;
        var position = edge == null
            ? new IslandPosition(
                monitor.Device,
                Floating: true,
                X: Math.Clamp(centerX / Math.Max(1, work.Width), 0, 1),
                Y: Math.Clamp(centerY / Math.Max(1, work.Height), 0, 1))
            : new IslandPosition(
                monitor.Device,
                Floating: false,
                X: edge < 2 ? IslandPlacement.EdgeFraction(centerX, work.Width, expandedW) : .5,
                Y: edge >= 2 ? IslandPlacement.EdgeFraction(centerY, work.Height, expandedH) : .5);

        PositionChanged(edge ?? _dock, position, true);
        _settingsWindow?.SyncPlacement(_dock, _position);
    }

    private void PositionChanged(uint dock, IslandPosition position, bool save)
    {
        _position = position;
        _dock = dock;
        RestorePlacement();
        if (save) QiyuSettingsStore.SavePosition(_dock, position);
    }

    private void RestorePlacement()
    {
        if (_handle == IntPtr.Zero) return;
        // Always stay on the user-selected display; never follow the mouse across screens.
        var monitor = MonitorService.Selected(_handle, _position.Display);
        var dpi = monitor.Dpi / 96d;
        var work = monitor.Work.ToDip(dpi);

        var canvasW = QiyuTokens.CanvasWidth * _scale;
        var canvasH = QiyuTokens.CanvasHeight * _scale;
        Width = canvasW;
        Height = canvasH;

        var expandedW = 472.0 * _scale;
        var expandedH = 216.0 * _scale;
        double winX, winY;

        if (_position.Floating)
        {
            // Choose smart inward expansion direction based on where the user placed the island.
            var targetX = work.X + work.Width * Math.Clamp(_position.X, 0, 1);
            var targetY = work.Y + work.Height * Math.Clamp(_position.Y, 0, 1);
            var growUp = _position.Y > 0.62;
            var dockDir = growUp ? 1u : 0u;
            _dock = dockDir;
            Island.SetDock(dockDir);
            Island.SetFloatingShift(0, 0, floating: true);

            var compact = Island.CompactRect;
            // Position window so the compact island center lands exactly at (targetX, targetY)
            var idealWinX = targetX - (compact.X + compact.Width / 2.0);
            var idealWinY = targetY - (compact.Y + compact.Height / 2.0);

            // Clamp the compact island inside work area
            var minWinX = work.X - compact.X;
            var maxWinX = work.X + work.Width - (compact.X + compact.Width);
            var minWinY = work.Y - compact.Y;
            var maxWinY = work.Y + work.Height - (compact.Y + compact.Height);
            winX = Math.Clamp(idealWinX, Math.Min(minWinX, maxWinX), Math.Max(minWinX, maxWinX));
            winY = Math.Clamp(idealWinY, Math.Min(minWinY, maxWinY), Math.Max(minWinY, maxWinY));

            // Compute inward shift for expanded panel so it never clips outside the monitor
            var expBaseLeft = winX + (canvasW - expandedW) / 2.0;
            var expBaseTop = dockDir == 1 ? winY + canvasH - expandedH - 12 * _scale : winY + 12 * _scale;
            var clampedExpLeft = Math.Clamp(expBaseLeft, work.X + 8, Math.Max(work.X + 8, work.X + work.Width - expandedW - 8));
            var clampedExpTop = Math.Clamp(expBaseTop, work.Y + 8, Math.Max(work.Y + 8, work.Y + work.Height - expandedH - 8));
            Island.SetFloatingShift((clampedExpLeft - expBaseLeft) / _scale, (clampedExpTop - expBaseTop) / _scale, floating: true);
        }
        else
        {
            Island.SetDock(_dock);
            Island.SetFloatingShift(0, 0, floating: false);
            var compact = Island.CompactRect;
            if (_dock < 2)
            {
                // Top (0) or Bottom (1) edge: flush with screen edge, arbitrary horizontal fraction 0..1
                var shiftX = IslandPlacement.EdgeShift(_position.X, work.Width, expandedW);
                winX = work.X + (work.Width - canvasW) / 2.0 + shiftX;
                winY = _dock == 0
                    ? work.Y - compact.Y
                    : work.Y + work.Height - (compact.Y + compact.Height);
            }
            else
            {
                // Left (2) or Right (3) edge: flush with screen edge, arbitrary vertical fraction 0..1
                var shiftY = IslandPlacement.EdgeShift(_position.Y, work.Height, expandedH);
                winX = _dock == 2
                    ? work.X - compact.X
                    : work.X + work.Width - (compact.X + compact.Width);
                winY = work.Y + (work.Height - canvasH) / 2.0 + shiftY;
            }
        }

        NativeWindow.MoveInPixels(_handle, winX * dpi, winY * dpi);
    }

    private void CenterSettings(SettingsWindow window)
    {
        var monitor = MonitorService.Selected(_handle, _position.Display);
        var dpi = monitor.Dpi / 96d;
        var work = monitor.Work;
        window.MinWidth = Math.Min(window.MinWidth, work.Width / dpi);
        window.MinHeight = Math.Min(window.MinHeight, work.Height / dpi);
        window.Width = Math.Min(window.Width, work.Width / dpi);
        window.Height = Math.Min(window.Height, work.Height / dpi);
        NativeWindow.MoveInPixels(new WindowInteropHelper(window).Handle,
            work.Left + (work.Width - window.Width * dpi) / 2,
            work.Top + (work.Height - window.Height * dpi) / 2);
    }
}

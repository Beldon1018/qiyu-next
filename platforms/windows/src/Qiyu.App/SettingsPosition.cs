using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Screen = System.Windows.Forms.Screen;

namespace Qiyu.Next;

internal sealed partial class SettingsWindow
{
    private IslandPosition _position = QiyuSettingsStore.Position;
    private uint _dock;
    private bool _syncingPlacement;
    private readonly ComboBox _displayBox = new() { Width = 290 };
    private readonly Grid _map = new() { Height = 206, Cursor = Cursors.Hand, Background = Brushes.Transparent };
    private readonly Border _marker = new() { Background = Brushes.Black, IsHitTestVisible = false,
        HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
    private readonly Slider _horizontal = new();
    private readonly Slider _vertical = new();
    private readonly TextBlock _horizontalValue = new();
    private readonly TextBlock _verticalValue = new();
    private Grid _horizontalRow = null!;
    private Grid _verticalRow = null!;
    private sealed record DisplayOption(string Device, string Label)
    {
        public override string ToString() => Label;
    }

    private StackPanel BuildPositionPage(uint dock)
    {
        _dock = dock;
        if (Environment.GetEnvironmentVariable("QIYU_DOCK") != null) _position = _position with { Floating = false };
        _dockBox.ItemsSource = new[] { L10n.T("Top"), L10n.T("Bottom"), L10n.T("Left"), L10n.T("Right"), L10n.T("Free") };
        _dockBox.Style = (Style)FindResource("Segments");
        _displayBox.SelectedValuePath = nameof(DisplayOption.Device);
        RefreshDisplays();
        var page = new StackPanel();
        _map.Children.Add(_marker);
        page.Children.Add(new Border { Background = (Brush)FindResource("Wallpaper"), CornerRadius = new CornerRadius(8),
            Child = _map, Margin = new Thickness(0, 0, 0, 16) });
        _map.SizeChanged += (_, _) => RefreshMarker();
        _map.MouseLeftButtonDown += (_, e) =>
        {
            if (_map.CaptureMouse()) MoveMarker(e.GetPosition(_map));
        };
        _map.MouseMove += (_, e) =>
        {
            if (_map.IsMouseCaptured) MoveMarker(e.GetPosition(_map));
        };
        _map.MouseLeftButtonUp += (_, e) =>
        {
            if (!_map.IsMouseCaptured) return;
            MoveMarker(e.GetPosition(_map));
            _map.ReleaseMouseCapture();
        };
        _map.LostMouseCapture += (_, _) => CommitPosition();
        _displayBox.SelectionChanged += (_, _) =>
        {
            if (_syncingPlacement || _displayBox.SelectedItem is not DisplayOption display) return;
            _position = _position with { Display = display.Device };
            CommitPosition();
        };
        _dockBox.SelectionChanged += (_, _) =>
        {
            if (_syncingPlacement || _dockBox.SelectedIndex < 0) return;
            var index = _dockBox.SelectedIndex;
            if (index < 4) _dock = (uint)index;
            _position = _position with { Floating = index == 4 };
            CommitPosition();
        };
        _horizontalRow = Axis("Horizontal position", _horizontal, _horizontalValue);
        _verticalRow = Axis("Vertical position", _vertical, _verticalValue);
        Group(page, Row("Display", _displayBox), Row("Dock", _dockBox), _horizontalRow, _verticalRow);
        Note(page, "Locked to selected display; will not follow cursor across monitors.");
        var center = new Button { Content = L10n.T("Center"), MinWidth = 88 };
        center.Click += (_, _) => { _position = _position with { X = .5, Y = .5 }; CommitPosition(); };
        var reset = new Button { Content = L10n.T("Reset position"), Margin = new Thickness(10, 0, 0, 0) };
        reset.Click += (_, _) => { _dock = 0; _position = new(); CommitPosition(); };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(center);
        buttons.Children.Add(reset);
        page.Children.Add(buttons);
        SyncPlacement(dock, _position);
        return page;
    }

    private Grid Axis(string label, Slider slider, TextBlock value)
    {
        slider.Style = (Style)FindResource("RateSlider");
        slider.Width = 234;
        slider.Maximum = 100;
        slider.TickFrequency = .1;
        slider.IsSnapToTickEnabled = true;
        slider.IsMoveToPointEnabled = true;
        value.Width = 56;
        value.TextAlignment = TextAlignment.Right;
        value.VerticalAlignment = VerticalAlignment.Center;
        var row = Row(label, slider, new ContentControl { Content = value });
        var dragging = false;
        slider.AddHandler(Thumb.DragStartedEvent, new DragStartedEventHandler((_, _) => dragging = true), true);
        slider.AddHandler(Thumb.DragCompletedEvent, new DragCompletedEventHandler((_, _) =>
        {
            dragging = false;
            CommitPosition();
        }), true);
        slider.ValueChanged += (_, _) =>
        {
            value.Text = $"{slider.Value:0.#}%";
            if (_syncingPlacement || _loading) return;
            _position = slider == _horizontal ? _position with { X = slider.Value / 100 } : _position with { Y = slider.Value / 100 };
            RefreshMarker();
            _onPosition(_dock, _position, !dragging);
        };
        return row;
    }

    internal void RefreshDisplays()
    {
        _syncingPlacement = true;
        _displayBox.ItemsSource = Screen.AllScreens.Select((screen, i) => new DisplayOption(screen.DeviceName,
            $"{L10n.T("Display")} {i + 1}  ·  {screen.Bounds.Width} × {screen.Bounds.Height}" +
            (screen.Primary ? $"  ({L10n.T("Primary")})" : ""))).ToList();
        SelectDisplay();
        _syncingPlacement = false;
    }

    private void SelectDisplay()
    {
        _displayBox.SelectedValue = _position.Display;
        if (_displayBox.SelectedIndex < 0) _displayBox.SelectedValue = Screen.PrimaryScreen?.DeviceName;
    }

    internal void SyncPlacement(uint dock, IslandPosition position)
    {
        _syncingPlacement = true;
        _position = position;
        _dock = dock;
        _dockBox.SelectedIndex = position.Floating ? 4 : (int)dock;
        SelectDisplay();
        _horizontal.Value = position.X * 100;
        _vertical.Value = position.Y * 100;
        _horizontalValue.Text = $"{_horizontal.Value:0.#}%";
        _verticalValue.Text = $"{_vertical.Value:0.#}%";
        _horizontalRow.Visibility = position.Floating || dock < 2 ? Visibility.Visible : Visibility.Collapsed;
        _verticalRow.Visibility = position.Floating || dock >= 2 ? Visibility.Visible : Visibility.Collapsed;
        _syncingPlacement = false;
        RefreshMarker();
        RefreshAppearance();
    }

    private void CommitPosition()
    {
        if (_loading || _syncingPlacement) return;
        SyncPlacement(_dock, _position);
        _onPosition(_dock, _position, true);
    }

    private void MoveMarker(Point p)
    {
        var w = _map.ActualWidth;
        var h = _map.ActualHeight;
        if (w <= 0 || h <= 0) return;
        var x = Math.Clamp(p.X, 0, w);
        var y = Math.Clamp(p.Y, 0, h);
        var edge = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? null : IslandPlacement.Snap(x, y, w, h, .7);
        var horizontal = edge < 2;
        var next = _position with
        {
            Floating = edge == null,
            X = edge == null ? x / w : horizontal ? IslandPlacement.EdgeFraction(x, w, 130) : .5,
            Y = edge == null ? y / h : horizontal ? .5 : IslandPlacement.EdgeFraction(y, h, 84)
        };
        SyncPlacement(edge ?? _dock, next);
        _onPosition(_dock, next, false);
    }

    private void RefreshMarker()
    {
        var w = _map.ActualWidth;
        var h = _map.ActualHeight;
        if (w <= 0 || h <= 0) return;
        var horizontal = _dock < 2;
        var minimal = _shapeBox.SelectedIndex == 2;
        var attached = _shapeBox.SelectedIndex > 0 && !_position.Floating;
        var length = minimal ? 52 : 86;
        var width = horizontal ? length : 16;
        var height = horizontal ? 16 : length;
        _marker.Width = width;
        _marker.Height = height;
        if (_themeBox.SelectedItem is QiyuActiveTheme theme)
            _marker.Background = new SolidColorBrush(theme.Palette.Surface);
        _marker.CornerRadius = Corners(_dock, attached, 8);
        var space = attached ? 0 : 5;
        var left = _position.Floating ? _position.X * w - width / 2d : horizontal
            ? (w - width) / 2 + IslandPlacement.EdgeShift(_position.X, w, 130) : _dock == 2 ? space : w - width - space;
        var top = _position.Floating ? _position.Y * h - height / 2d : !horizontal
            ? (h - height) / 2 + IslandPlacement.EdgeShift(_position.Y, h, 84) : _dock == 0 ? space : h - height - space;
        _marker.Margin = new Thickness(Math.Clamp(left, 0, Math.Max(0, w - width)), Math.Clamp(top, 0, Math.Max(0, h - height)), 0, 0);
    }

    private static CornerRadius Corners(uint side, bool attached, double r) => !attached ? new CornerRadius(r) : side switch
    {
        1 => new CornerRadius(r, r, 0, 0), 2 => new CornerRadius(0, r, r, 0),
        3 => new CornerRadius(r, 0, 0, r), _ => new CornerRadius(0, 0, r, r)
    };
}

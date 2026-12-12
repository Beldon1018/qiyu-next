using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Qiyu.Next;

internal sealed class SettingsWindow : Window
{
    private readonly List<QiyuActiveTheme> _themes;
    private readonly Action<QiyuActiveTheme> _onTheme;
    private readonly Action<uint> _onDock;
    private readonly Action<double> _onScale;
    private readonly Action<QiyuReduceMotionMode> _onMotion;
    private readonly Action<QiyuMascotPreference> _onMascot;
    private readonly Action<bool> _onVisibility;
    private readonly Action _onEditTheme;
    private readonly ComboBox _themeBox = new();
    private readonly ComboBox _dockBox = new();
    private readonly ComboBox _scaleBox = new();
    private readonly ComboBox _motionBox = new();
    private readonly ComboBox _mascotBox = new();
    private readonly CheckBox _visibility = new() { Content = "Show Island" };
    private readonly double[] _scales = [0.8, 1.0, 1.2, 1.4];
    private bool _loading;

    public SettingsWindow(
        QiyuActiveTheme currentTheme,
        uint currentDock,
        double scale,
        QiyuReduceMotionMode motion,
        QiyuMascotPreference mascot,
        bool visible,
        Action<QiyuActiveTheme> onTheme,
        Action<uint> onDock,
        Action<double> onScale,
        Action<QiyuReduceMotionMode> onMotion,
        Action<QiyuMascotPreference> onMascot,
        Action<bool> onVisibility,
        Action onEditTheme)
    {
        _onTheme = onTheme;
        _onDock = onDock;
        _onScale = onScale;
        _onMotion = onMotion;
        _onMascot = onMascot;
        _onVisibility = onVisibility;
        _onEditTheme = onEditTheme;
        _themes = ThemeStore.BuiltIns.ToList();
        if (ThemeStore.CustomTheme() is { } custom) _themes.Add(custom);

        Title = "Qiyu Settings";
        Width = 580;
        Height = 520;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ShowInTaskbar = true;
        Topmost = true;
        FontFamily = QiyuFonts.Family;
        BuildInterface(currentTheme, currentDock, scale, motion, mascot, visible);
    }

    private void BuildInterface(
        QiyuActiveTheme currentTheme,
        uint currentDock,
        double scale,
        QiyuReduceMotionMode motion,
        QiyuMascotPreference mascot,
        bool visible)
    {
        _loading = true;
        var root = new StackPanel { Margin = new Thickness(30) };
        AddBlock(root, new TextBlock
        {
            Text = "Qiyu Settings",
            FontSize = 24,
            FontWeight = FontWeights.SemiBold
        });

        _themeBox.ItemsSource = _themes.Select(theme => theme.Name).ToArray();
        _themeBox.SelectedIndex = Math.Max(0, _themes.FindIndex(theme => theme.Id == currentTheme.Id));
        _themeBox.Width = 220;
        _themeBox.SelectionChanged += (_, _) => ThemeChanged();
        var editTheme = new Button { Content = "Edit…", Width = 76, Margin = new Thickness(10, 0, 0, 0) };
        editTheme.Click += (_, _) => _onEditTheme();
        AddBlock(root, Row("Theme", _themeBox, editTheme));

        _dockBox.ItemsSource = new[] { "Top", "Bottom", "Left", "Right" };
        _dockBox.SelectedIndex = (int)Math.Clamp(currentDock, 0, 3);
        _dockBox.Width = 150;
        _dockBox.SelectionChanged += (_, _) => DockChanged();
        AddBlock(root, Row("Dock", _dockBox));

        _scaleBox.ItemsSource = _scales.Select(value => $"{value * 100:0}%").ToArray();
        _scaleBox.SelectedIndex = Enumerable.Range(0, _scales.Length)
            .MinBy(index => Math.Abs(_scales[index] - scale));
        _scaleBox.Width = 150;
        _scaleBox.SelectionChanged += (_, _) => ScaleChanged();
        AddBlock(root, Row("Scale", _scaleBox, new TextBlock
        {
            Text = "Applies after restart",
            Foreground = Brushes.Gray,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(10, 0, 0, 0)
        }));

        _motionBox.ItemsSource = new[] { "Follow System", "Always Reduce", "Always Animate" };
        _motionBox.SelectedIndex = motion switch
        {
            QiyuReduceMotionMode.On => 1,
            QiyuReduceMotionMode.Off => 2,
            _ => 0
        };
        _motionBox.Width = 180;
        _motionBox.SelectionChanged += (_, _) => MotionChanged();
        AddBlock(root, Row("Motion", _motionBox));

        _mascotBox.ItemsSource = Enum.GetValues<QiyuMascotPreference>().Select(Display).ToArray();
        _mascotBox.SelectedIndex = Array.IndexOf(Enum.GetValues<QiyuMascotPreference>(), mascot);
        _mascotBox.Width = 180;
        _mascotBox.SelectionChanged += (_, _) => MascotChanged();
        AddBlock(root, Row("Mascot", _mascotBox));

        _visibility.IsChecked = visible;
        _visibility.Checked += (_, _) => VisibilityChanged();
        _visibility.Unchecked += (_, _) => VisibilityChanged();
        AddBlock(root, Row("Visibility", _visibility));

        AddBlock(root, new TextBlock
        {
            Text = "Theme, dock, motion, and mascot changes apply immediately. Scale is saved for the next launch.",
            TextWrapping = TextWrapping.Wrap,
            Foreground = Brushes.Gray,
            Width = 500
        });

        var close = new Button
        {
            Content = "Close",
            Width = 88,
            HorizontalAlignment = HorizontalAlignment.Right,
            IsDefault = true
        };
        close.Click += (_, _) => Close();
        AddBlock(root, close);
        Content = root;
        _loading = false;
    }

    private static StackPanel Row(string label, params UIElement[] controls)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(new TextBlock
        {
            Text = label,
            Width = 100,
            TextAlignment = TextAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 12, 0)
        });
        foreach (var control in controls) row.Children.Add(control);
        return row;
    }

    private static void AddBlock(Panel panel, UIElement child)
    {
        child.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 14));
        panel.Children.Add(child);
    }

    private void ThemeChanged()
    {
        if (_loading || _themeBox.SelectedIndex < 0) return;
        var theme = _themes[_themeBox.SelectedIndex];
        ThemeStore.SelectBuiltIn(theme);
        _onTheme(theme);
    }

    private void DockChanged()
    {
        if (_loading || _dockBox.SelectedIndex < 0) return;
        var dock = (uint)_dockBox.SelectedIndex;
        QiyuSettingsStore.Dock = dock switch
        {
            1 => "bottom",
            2 => "left",
            3 => "right",
            _ => "top"
        };
        _onDock(dock);
    }

    private void ScaleChanged()
    {
        if (_loading || _scaleBox.SelectedIndex < 0) return;
        var scale = _scales[_scaleBox.SelectedIndex];
        QiyuSettingsStore.Scale = scale;
        _onScale(scale);
    }

    private void MotionChanged()
    {
        if (_loading || _motionBox.SelectedIndex < 0) return;
        var mode = _motionBox.SelectedIndex switch
        {
            1 => QiyuReduceMotionMode.On,
            2 => QiyuReduceMotionMode.Off,
            _ => QiyuReduceMotionMode.Automatic
        };
        QiyuSettingsStore.ReduceMotionMode = mode;
        _onMotion(mode);
    }

    private void MascotChanged()
    {
        if (_loading || _mascotBox.SelectedIndex < 0) return;
        var preference = Enum.GetValues<QiyuMascotPreference>()[_mascotBox.SelectedIndex];
        QiyuSettingsStore.Mascot = preference;
        _onMascot(preference);
    }

    private void VisibilityChanged()
    {
        if (_loading) return;
        _onVisibility(_visibility.IsChecked == true);
    }

    private static string Display(QiyuMascotPreference preference)
    {
        return preference switch
        {
            QiyuMascotPreference.Adaptive => "Adaptive",
            _ => preference.ToString()
        };
    }
}

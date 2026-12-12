using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Qiyu.Next;

internal sealed class ModuleSettingsWindow : Window
{
    private readonly Action<QiyuModulePreferences> _onChange;
    private QiyuModulePreferences _preferences;

    public ModuleSettingsWindow(
        QiyuModulePreferences preferences,
        Action<QiyuModulePreferences> onChange)
    {
        _preferences = preferences.Normalized();
        _onChange = onChange;
        Title = L10n.T("Modules");
        Width = 540;
        Height = 520;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ShowInTaskbar = true;
        Topmost = true;
        FontFamily = QiyuFonts.Family;
        Rebuild();
    }

    private void Rebuild()
    {
        var root = new StackPanel { Margin = new Thickness(28) };
        root.Children.Add(new TextBlock
        {
            Text = L10n.T("Modules"),
            FontSize = 22,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 10)
        });
        root.Children.Add(new TextBlock
        {
            Text = L10n.T("Choose which modules appear in the island and use the arrows to set their order. At least one module stays enabled."),
            Foreground = Brushes.Gray,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 18)
        });

        foreach (var preference in _preferences.Modules)
        {
            root.Children.Add(Row(preference));
        }

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 22, 0, 0)
        };
        var reset = new Button
        {
            Content = L10n.T("Reset Defaults"),
            MinWidth = 120,
            Margin = new Thickness(0, 0, 12, 0)
        };
        reset.Click += (_, _) =>
        {
            _preferences = QiyuModulePreferences.Standard;
            _onChange(_preferences);
            Rebuild();
        };
        var close = new Button
        {
            Content = L10n.T("Close"),
            MinWidth = 88,
            IsDefault = true
        };
        close.Click += (_, _) => Close();
        actions.Children.Add(reset);
        actions.Children.Add(close);
        root.Children.Add(actions);
        Content = root;
    }

    private UIElement Row(QiyuModulePreference preference)
    {
        var row = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var enabled = new CheckBox
        {
            Content = preference.Module.Title(),
            IsChecked = preference.Enabled,
            VerticalAlignment = VerticalAlignment.Center,
            FontSize = 14
        };
        enabled.Checked += (_, _) => SetEnabled(preference.Module, true);
        enabled.Unchecked += (_, _) => SetEnabled(preference.Module, false);
        Grid.SetColumn(enabled, 0);
        row.Children.Add(enabled);

        var up = new Button
        {
            Content = "↑",
            Width = 34,
            ToolTip = L10n.T("Move Up"),
            IsEnabled = _preferences.Modules[0].Module != preference.Module,
            Margin = new Thickness(0, 0, 6, 0)
        };
        up.Click += (_, _) => Move(preference.Module, -1);
        Grid.SetColumn(up, 1);
        row.Children.Add(up);

        var down = new Button
        {
            Content = "↓",
            Width = 34,
            ToolTip = L10n.T("Move Down"),
            IsEnabled = _preferences.Modules[^1].Module != preference.Module
        };
        down.Click += (_, _) => Move(preference.Module, 1);
        Grid.SetColumn(down, 2);
        row.Children.Add(down);
        return row;
    }

    private void SetEnabled(QiyuModule module, bool enabled)
    {
        _preferences.SetEnabled(module, enabled);
        _onChange(_preferences);
        Rebuild();
    }

    private void Move(QiyuModule module, int offset)
    {
        _preferences.Move(module, offset);
        _onChange(_preferences);
        Rebuild();
    }
}

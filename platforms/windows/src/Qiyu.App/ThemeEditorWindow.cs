using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Qiyu.Next;

internal sealed class ThemeEditorWindow : Window
{
    private readonly QiyuActiveTheme _original;
    private readonly Action<QiyuActiveTheme> _onPreview;
    private readonly Action<QiyuActiveTheme> _onSave;
    private readonly Action<QiyuActiveTheme> _onCancel;
    private readonly ComboBox _presetBox = new();
    private readonly TextBox _nameBox = new();
    private readonly TextBlock _status = new();
    private readonly Button _saveButton = new() { Content = L10n.T("Save"), IsDefault = true };
    private readonly Dictionary<QiyuThemeRole, TextBox> _colorBoxes = new();
    private readonly Dictionary<QiyuThemeRole, Border> _swatches = new();
    private string _selectedPresetId;
    private bool _isCustomEdited;
    private bool _loading;
    private bool _didFinish;

    public ThemeEditorWindow(
        QiyuActiveTheme current,
        Action<QiyuActiveTheme> onPreview,
        Action<QiyuActiveTheme> onSave,
        Action<QiyuActiveTheme> onCancel)
    {
        _original = current;
        _onPreview = onPreview;
        _onSave = onSave;
        _onCancel = onCancel;
        _selectedPresetId = current.IsCustom ? "custom" : current.Id;
        _isCustomEdited = current.IsCustom;

        Title = L10n.T("Theme Editor…");
        Width = 620;
        Height = Math.Min(740, SystemParameters.WorkArea.Height);
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ShowInTaskbar = true;
        SetResourceReference(StyleProperty, "Qiyu.Dialog");
        BuildInterface();
        _loading = true;
        var builtInIndex = ThemeStore.BuiltIns
            .Select((theme, index) => (theme, index))
            .FirstOrDefault(item => item.theme.Id == _selectedPresetId)
            .index;
        _presetBox.SelectedIndex = builtInIndex >= 0 && _selectedPresetId != "custom"
            ? builtInIndex
            : ThemeStore.BuiltIns.Count;
        _loading = false;
        LoadDefinition(current.EditorDefinition);
        RefreshPreview();
        Closed += OnClosed;
    }

    private void BuildInterface()
    {
        var root = new StackPanel { Margin = new Thickness(28) };
        AddBlock(root, new TextBlock
        {
            Text = L10n.T("Theme Editor"),
            FontSize = 24,
            FontWeight = FontWeights.SemiBold
        });
        AddBlock(root, new TextBlock
        {
            Text = L10n.T("Choose a built-in palette or tune every semantic color."),
            Foreground = Brushes.Gray
        });

        _presetBox.ItemsSource = ThemeStore.BuiltIns
            .Select(theme => theme.Name)
            .Append(L10n.T("Custom"))
            .ToArray();
        _presetBox.Width = 240;
        _presetBox.HorizontalAlignment = HorizontalAlignment.Left;
        _presetBox.SelectionChanged += (_, _) => PresetChanged();
        AddBlock(root, FormRow(L10n.T("Preset"), _presetBox));

        _nameBox.Width = 330;
        _nameBox.HorizontalAlignment = HorizontalAlignment.Left;
        _nameBox.TextChanged += (_, _) => MarkCustom();
        AddBlock(root, FormRow(L10n.T("Name"), _nameBox));

        var colors = new Grid();
        colors.ColumnDefinitions.Add(new ColumnDefinition());
        colors.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
        colors.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        for (var index = 0; index < QiyuThemeRoles.All.Length; index++)
        {
            var role = QiyuThemeRoles.All[index];
            colors.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var label = new TextBlock
            {
                Text = role.Label(),
                VerticalAlignment = VerticalAlignment.Center
            };
            var swatch = new Border
            {
                Width = 32,
                Height = 24,
                CornerRadius = new CornerRadius(5),
                BorderBrush = Brushes.DimGray,
                BorderThickness = new Thickness(1)
            };
            var box = new TextBox { Width = 130, Margin = new Thickness(0, 2, 0, 2) };
            System.Windows.Automation.AutomationProperties.SetName(box, role.Label());
            box.TextChanged += (_, _) => ColorTextChanged(role);
            Grid.SetRow(label, index);
            Grid.SetColumn(label, 0);
            Grid.SetRow(swatch, index);
            Grid.SetColumn(swatch, 1);
            Grid.SetRow(box, index);
            Grid.SetColumn(box, 2);
            colors.Children.Add(label);
            colors.Children.Add(swatch);
            colors.Children.Add(box);
            _swatches[role] = swatch;
            _colorBoxes[role] = box;
        }
        AddBlock(root, new Border
        {
            Child = colors, Background = (Brush)FindResource("Qiyu.Surface"),
            Padding = new Thickness(16, 10, 16, 10), CornerRadius = new CornerRadius(8)
        });

        _status.TextWrapping = TextWrapping.Wrap;
        _status.MinHeight = 42;
        _status.Foreground = Brushes.Gray;
        AddBlock(root, _status);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        var reset = new Button
        {
            Content = L10n.T("Reset Preset"),
            Width = 110,
            Margin = new Thickness(0, 0, 8, 0)
        };
        reset.Click += (_, _) => ResetPreset();
        var cancel = new Button
        {
            Content = L10n.T("Cancel"),
            Width = 88,
            IsCancel = true,
            Margin = new Thickness(0, 0, 8, 0)
        };
        cancel.Click += (_, _) => Close();
        _saveButton.Width = 88;
        _saveButton.Click += (_, _) => Save();
        buttons.Children.Add(reset);
        buttons.Children.Add(cancel);
        buttons.Children.Add(_saveButton);
        AddBlock(root, buttons);
        Content = new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    private static void AddBlock(Panel panel, UIElement child)
    {
        child.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 12));
        panel.Children.Add(child);
    }

    private static StackPanel FormRow(string label, Control control)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(new TextBlock
        {
            Text = label,
            Width = 92,
            TextAlignment = TextAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 12, 0)
        });
        row.Children.Add(control);
        return row;
    }

    private void LoadDefinition(QiyuThemeDefinition definition)
    {
        _loading = true;
        _nameBox.Text = definition.Name;
        foreach (var role in QiyuThemeRoles.All)
        {
            _colorBoxes[role].Text = definition.Color(role);
            UpdateSwatch(role);
        }
        _loading = false;
    }

    private void PresetChanged()
    {
        if (_loading || _presetBox.SelectedIndex < 0) return;
        var builtInCount = ThemeStore.BuiltIns.Count;
        _selectedPresetId = _presetBox.SelectedIndex < builtInCount
            ? ThemeStore.BuiltIns[_presetBox.SelectedIndex].Id
            : "custom";
        if (_presetBox.SelectedIndex < builtInCount)
        {
            _isCustomEdited = false;
            LoadDefinition(ThemeStore.BuiltIns[_presetBox.SelectedIndex].EditorDefinition);
        }
        else
        {
            _isCustomEdited = true;
            LoadDefinition(ThemeStore.CustomTheme()?.EditorDefinition ?? _original.EditorDefinition);
        }
        RefreshPreview();
    }

    private void ColorTextChanged(QiyuThemeRole role)
    {
        if (_loading) return;
        UpdateSwatch(role);
        MarkCustom();
    }

    private void UpdateSwatch(QiyuThemeRole role)
    {
        var color = QiyuColor.Parse(_colorBoxes[role].Text);
        _swatches[role].Background = color is null
            ? Brushes.Transparent
            : new SolidColorBrush(color.Value);
    }

    private void MarkCustom()
    {
        if (_loading) return;
        _isCustomEdited = true;
        _selectedPresetId = "custom";
        _loading = true;
        _presetBox.SelectedIndex = ThemeStore.BuiltIns.Count;
        _loading = false;
        RefreshPreview();
    }

    private QiyuThemeDefinition Definition()
    {
        var colors = QiyuThemeRoles.All.ToDictionary(
            role => role.Key(),
            role => _colorBoxes[role].Text.Trim().ToUpperInvariant());
        return new QiyuThemeDefinition(_nameBox.Text.Trim(), colors);
    }

    private void RefreshPreview()
    {
        var definition = Definition();
        var validation = ThemeBridge.Validate(definition);
        if (validation is null)
        {
            _status.Text = L10n.T("Unable to validate the theme.");
            _status.Foreground = Brushes.Red;
            _saveButton.IsEnabled = false;
            return;
        }
        _saveButton.IsEnabled = validation.Valid;
        if (!validation.Valid)
        {
            _status.Text = string.Join(Environment.NewLine, validation.Errors);
            _status.Foreground = Brushes.Red;
        }
        else if (validation.Warnings.Count > 0)
        {
            _status.Text = string.Join(Environment.NewLine, validation.Warnings);
            _status.Foreground = Brushes.DarkOrange;
        }
        else
        {
            _status.Text = L10n.T("Contrast and required tokens are valid.");
            _status.Foreground = Brushes.Gray;
        }
        var palette = QiyuPaletteExtensions.FromDefinition(definition);
        if (!validation.Valid || palette is null) return;
        _onPreview(new QiyuActiveTheme(
            _isCustomEdited ? "custom" : _selectedPresetId,
            definition.Name,
            palette,
            _isCustomEdited ? definition : null,
            _isCustomEdited));
    }

    private void ResetPreset()
    {
        if (ThemeStore.BuiltIns.FirstOrDefault(theme => theme.Id == _selectedPresetId) is { } builtIn)
        {
            _isCustomEdited = false;
            LoadDefinition(builtIn.EditorDefinition);
        }
        else if (ThemeStore.CustomTheme() is { } custom)
        {
            _isCustomEdited = true;
            LoadDefinition(custom.EditorDefinition);
        }
        RefreshPreview();
    }

    private void Save()
    {
        var definition = Definition();
        var validation = ThemeBridge.Validate(definition);
        if (validation is not { Valid: true }) return;
        QiyuActiveTheme? active;
        if (_isCustomEdited)
        {
            active = ThemeStore.SaveCustom(definition.Name, definition.Colors);
        }
        else
        {
            active = ThemeStore.BuiltIns.FirstOrDefault(theme => theme.Id == _selectedPresetId);
            if (active is not null) ThemeStore.SelectBuiltIn(active);
        }
        if (active is null) return;
        _didFinish = true;
        _onSave(active);
        Close();
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        if (!_didFinish) _onCancel(_original);
    }
}

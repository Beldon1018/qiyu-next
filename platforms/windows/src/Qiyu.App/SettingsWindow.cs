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
    private readonly Action<QiyuLanguageMode> _onLanguage;
    private readonly Action<QiyuNotificationSettings> _onNotifications;
    private readonly Action _onDailySettings;
    private readonly Action _onProductivitySettings;
    private readonly Action _onModules;
    private readonly Action _onMailAccount;
    private readonly Action<bool> _onVisibility;
    private readonly Action _onEditTheme;
    private readonly Action _onAbout;
    private readonly ComboBox _themeBox = new();
    private readonly ComboBox _dockBox = new();
    private readonly ComboBox _scaleBox = new();
    private readonly ComboBox _motionBox = new();
    private readonly ComboBox _mascotBox = new();
    private readonly ComboBox _languageBox = new();
    private readonly ComboBox _notificationPreviewBox = new();
    private readonly CheckBox _notificationEnabled = new() { Content = L10n.T("Enable notifications") };
    private readonly CheckBox _notificationDnd = new() { Content = L10n.T("Do not disturb") };
    private readonly TextBox _weatherCity = new();
    private readonly CheckBox _calendarEnabled = new() { Content = L10n.T("Enable calendar") };
    private readonly CheckBox _waterReminders = new() { Content = L10n.T("Water reminders") };
    private readonly CheckBox _standReminders = new() { Content = L10n.T("Stand reminders") };
    private readonly CheckBox _visibility = new() { Content = L10n.T("Show Island") };
    private readonly double[] _scales = [0.8, 1.0, 1.2, 1.4];
    private bool _loading;

    public SettingsWindow(
        QiyuActiveTheme currentTheme,
        uint currentDock,
        double scale,
        QiyuReduceMotionMode motion,
        QiyuMascotPreference mascot,
        QiyuLanguageMode language,
        QiyuNotificationSettings notifications,
        string weatherCity,
        bool calendarEnabled,
        bool waterReminders,
        bool standReminders,
        bool visible,
        Action<QiyuActiveTheme> onTheme,
        Action<uint> onDock,
        Action<double> onScale,
        Action<QiyuReduceMotionMode> onMotion,
        Action<QiyuMascotPreference> onMascot,
        Action<QiyuLanguageMode> onLanguage,
        Action<QiyuNotificationSettings> onNotifications,
        Action onDailySettings,
        Action onProductivitySettings,
        Action onModules,
        Action onMailAccount,
        Action<bool> onVisibility,
        Action onEditTheme,
        Action onAbout)
    {
        _onTheme = onTheme;
        _onDock = onDock;
        _onScale = onScale;
        _onMotion = onMotion;
        _onMascot = onMascot;
        _onLanguage = onLanguage;
        _onNotifications = onNotifications;
        _onDailySettings = onDailySettings;
        _onProductivitySettings = onProductivitySettings;
        _onModules = onModules;
        _onMailAccount = onMailAccount;
        _onVisibility = onVisibility;
        _onEditTheme = onEditTheme;
        _onAbout = onAbout;
        _themes = ThemeStore.BuiltIns.ToList();
        if (ThemeStore.CustomTheme() is { } custom) _themes.Add(custom);

        Title = L10n.T("Qiyu Settings");
        Width = 580;
        Height = 890;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ShowInTaskbar = true;
        Topmost = true;
        FontFamily = QiyuFonts.Family;
        BuildInterface(
            currentTheme,
            currentDock,
            scale,
            motion,
            mascot,
            language,
            notifications,
            weatherCity,
            calendarEnabled,
            waterReminders,
            standReminders,
            visible);
    }

    private void BuildInterface(
        QiyuActiveTheme currentTheme,
        uint currentDock,
        double scale,
        QiyuReduceMotionMode motion,
        QiyuMascotPreference mascot,
        QiyuLanguageMode language,
        QiyuNotificationSettings notifications,
        string weatherCity,
        bool calendarEnabled,
        bool waterReminders,
        bool standReminders,
        bool visible)
    {
        _loading = true;
        var root = new StackPanel { Margin = new Thickness(30) };
        AddBlock(root, new TextBlock
        {
            Text = L10n.T("Qiyu Settings"),
            FontSize = 24,
            FontWeight = FontWeights.SemiBold
        });

        _themeBox.ItemsSource = _themes.Select(theme => theme.Name).ToArray();
        _themeBox.SelectedIndex = Math.Max(0, _themes.FindIndex(theme => theme.Id == currentTheme.Id));
        _themeBox.Width = 220;
        _themeBox.SelectionChanged += (_, _) => ThemeChanged();
        var editTheme = new Button { Content = L10n.T("Edit…"), Width = 76, Margin = new Thickness(10, 0, 0, 0) };
        editTheme.Click += (_, _) => _onEditTheme();
        AddBlock(root, Row(L10n.T("Theme"), _themeBox, editTheme));

        _dockBox.ItemsSource = new[] { L10n.T("Top"), L10n.T("Bottom"), L10n.T("Left"), L10n.T("Right") };
        _dockBox.SelectedIndex = (int)Math.Clamp(currentDock, 0, 3);
        _dockBox.Width = 150;
        _dockBox.SelectionChanged += (_, _) => DockChanged();
        AddBlock(root, Row(L10n.T("Dock"), _dockBox));

        _scaleBox.ItemsSource = _scales.Select(value => $"{value * 100:0}%").ToArray();
        _scaleBox.SelectedIndex = Enumerable.Range(0, _scales.Length)
            .MinBy(index => Math.Abs(_scales[index] - scale));
        _scaleBox.Width = 150;
        _scaleBox.SelectionChanged += (_, _) => ScaleChanged();
        AddBlock(root, Row(L10n.T("Scale"), _scaleBox, new TextBlock
        {
            Text = L10n.T("Applies after restart"),
            Foreground = Brushes.Gray,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(10, 0, 0, 0)
        }));

        _motionBox.ItemsSource = new[] { L10n.T("Follow System"), L10n.T("Always Reduce"), L10n.T("Always Animate") };
        _motionBox.SelectedIndex = motion switch
        {
            QiyuReduceMotionMode.On => 1,
            QiyuReduceMotionMode.Off => 2,
            _ => 0
        };
        _motionBox.Width = 180;
        _motionBox.SelectionChanged += (_, _) => MotionChanged();
        AddBlock(root, Row(L10n.T("Motion"), _motionBox));

        _mascotBox.ItemsSource = Enum.GetValues<QiyuMascotPreference>().Select(Display).ToArray();
        _mascotBox.SelectedIndex = Array.IndexOf(Enum.GetValues<QiyuMascotPreference>(), mascot);
        _mascotBox.Width = 180;
        _mascotBox.SelectionChanged += (_, _) => MascotChanged();
        AddBlock(root, Row(L10n.T("Mascot"), _mascotBox));

        _languageBox.ItemsSource = new[]
        {
            L10n.T("Follow System"),
            "English",
            "简体中文"
        };
        _languageBox.SelectedIndex = language switch
        {
            QiyuLanguageMode.English => 1,
            QiyuLanguageMode.SimplifiedChinese => 2,
            _ => 0
        };
        _languageBox.Width = 180;
        _languageBox.SelectionChanged += (_, _) => LanguageChanged();
        AddBlock(root, Row(L10n.T("Language"), _languageBox));

        _notificationPreviewBox.ItemsSource = new[]
        {
            L10n.T("Full preview"),
            L10n.T("Title only"),
            L10n.T("App name only")
        };
        _notificationPreviewBox.SelectedIndex = notifications.PreviewMode switch
        {
            QiyuNotificationPreviewMode.TitleOnly => 1,
            QiyuNotificationPreviewMode.Hidden => 2,
            _ => 0
        };
        _notificationPreviewBox.Width = 180;
        _notificationPreviewBox.SelectionChanged += (_, _) => NotificationChanged();
        AddBlock(root, Row(L10n.T("Notification preview"), _notificationPreviewBox));

        _notificationEnabled.IsChecked = notifications.Enabled;
        _notificationEnabled.Checked += (_, _) => NotificationChanged();
        _notificationEnabled.Unchecked += (_, _) => NotificationChanged();
        AddBlock(root, Row(L10n.T("Notifications"), _notificationEnabled));

        _notificationDnd.IsChecked = notifications.DoNotDisturb;
        _notificationDnd.Checked += (_, _) => NotificationChanged();
        _notificationDnd.Unchecked += (_, _) => NotificationChanged();
        AddBlock(root, Row(L10n.T("Do not disturb"), _notificationDnd));

        _weatherCity.Text = weatherCity;
        _weatherCity.Width = 180;
        _weatherCity.LostFocus += (_, _) => DailySettingsChanged();
        AddBlock(root, Row(L10n.T("Weather city"), _weatherCity));

        _calendarEnabled.IsChecked = calendarEnabled;
        _calendarEnabled.Checked += (_, _) => DailySettingsChanged();
        _calendarEnabled.Unchecked += (_, _) => DailySettingsChanged();
        AddBlock(root, Row(L10n.T("Calendar"), _calendarEnabled));

        _waterReminders.IsChecked = waterReminders;
        _waterReminders.Checked += (_, _) => ProductivityReminderChanged();
        _waterReminders.Unchecked += (_, _) => ProductivityReminderChanged();
        AddBlock(root, Row(L10n.T("Water"), _waterReminders));

        _standReminders.IsChecked = standReminders;
        _standReminders.Checked += (_, _) => ProductivityReminderChanged();
        _standReminders.Unchecked += (_, _) => ProductivityReminderChanged();
        AddBlock(root, Row(L10n.T("Stand"), _standReminders));

        var manageModules = new Button
        {
            Content = L10n.T("Manage Modules…"),
            Width = 160
        };
        manageModules.Click += (_, _) => _onModules();
        AddBlock(root, Row(L10n.T("Modules"), manageModules));

        var mailAccount = new Button
        {
            Content = L10n.T("Mail account…"),
            Width = 160
        };
        mailAccount.Click += (_, _) => _onMailAccount();
        AddBlock(root, Row(L10n.T("Mail"), mailAccount));

        _visibility.IsChecked = visible;
        _visibility.Checked += (_, _) => VisibilityChanged();
        _visibility.Unchecked += (_, _) => VisibilityChanged();
        AddBlock(root, Row(L10n.T("Visibility"), _visibility));

        AddBlock(root, new TextBlock
        {
            Text = L10n.T("Theme, dock, motion, mascot, notification, and language changes are saved. Scale and language apply after restart."),
            TextWrapping = TextWrapping.Wrap,
            Foreground = Brushes.Gray,
            Width = 500
        });

        var about = new Button
        {
            Content = L10n.T("About & Diagnostics…"),
            Width = 170
        };
        about.Click += (_, _) => _onAbout();
        var close = new Button
        {
            Content = L10n.T("Close"),
            Width = 88,
            HorizontalAlignment = HorizontalAlignment.Right,
            IsDefault = true
        };
        close.Click += (_, _) => Close();
        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        about.Margin = new Thickness(0, 0, 10, 0);
        actions.Children.Add(about);
        actions.Children.Add(close);
        AddBlock(root, actions);
        Content = root;
        _loading = false;
    }

    private static StackPanel Row(string label, params UIElement[] controls)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(new TextBlock
        {
            Text = label,
            Width = 130,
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

    private void LanguageChanged()
    {
        if (_loading || _languageBox.SelectedIndex < 0) return;
        var mode = _languageBox.SelectedIndex switch
        {
            1 => QiyuLanguageMode.English,
            2 => QiyuLanguageMode.SimplifiedChinese,
            _ => QiyuLanguageMode.System
        };
        QiyuSettingsStore.Language = mode;
        _onLanguage(mode);
    }

    private void NotificationChanged()
    {
        if (_loading) return;
        var settings = new QiyuNotificationSettings(
            _notificationEnabled.IsChecked == true,
            _notificationPreviewBox.SelectedIndex switch
            {
                1 => QiyuNotificationPreviewMode.TitleOnly,
                2 => QiyuNotificationPreviewMode.Hidden,
                _ => QiyuNotificationPreviewMode.Full
            },
            _notificationDnd.IsChecked == true);
        QiyuSettingsStore.NotificationSettings = settings;
        _onNotifications(settings);
    }

    private void DailySettingsChanged()
    {
        if (_loading) return;
        QiyuSettingsStore.WeatherCity = _weatherCity.Text;
        QiyuSettingsStore.CalendarEnabled = _calendarEnabled.IsChecked == true;
        _weatherCity.Text = QiyuSettingsStore.WeatherCity;
        _onDailySettings();
    }

    private void ProductivityReminderChanged()
    {
        if (_loading) return;
        QiyuSettingsStore.WaterRemindersEnabled = _waterReminders.IsChecked == true;
        QiyuSettingsStore.StandRemindersEnabled = _standReminders.IsChecked == true;
        _onProductivitySettings();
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
            QiyuMascotPreference.Adaptive => L10n.T("Adaptive"),
            _ => preference.ToString()
        };
    }
}

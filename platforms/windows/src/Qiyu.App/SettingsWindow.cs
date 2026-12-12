using Microsoft.Win32;
using System.IO;
using System.Text.Json;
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
    private readonly Action<bool> _onDailySettings;
    private readonly Action _onProductivitySettings;
    private readonly Action _onModules;
    private readonly Action _onMailAccount;
    private readonly Action _onPermissions;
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
    private readonly CheckBox _notificationEnabled = new();
    private readonly CheckBox _notificationDnd = new();
    private readonly TextBox _weatherCity = new();
    private readonly CheckBox _calendarEnabled = new();
    private readonly CheckBox _waterReminders = new();
    private readonly CheckBox _standReminders = new();
    private readonly CheckBox _visibility = new();
    private readonly double[] _scales = [0.8, 1.0, 1.2, 1.4];
    private readonly Border _preview = new()
    {
        Height = 69, CornerRadius = new CornerRadius(18), Padding = new Thickness(20, 0, 20, 0),
        Margin = new Thickness(0, 0, 0, 14)
    };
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
        Action<bool> onDailySettings,
        Action onProductivitySettings,
        Action onModules,
        Action onMailAccount,
        Action onPermissions,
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
        _onPermissions = onPermissions;
        _onVisibility = onVisibility;
        _onEditTheme = onEditTheme;
        _onAbout = onAbout;
        _themes = ThemeStore.BuiltIns.ToList();
        if (ThemeStore.CustomTheme() is { } custom) _themes.Add(custom);

        Title = L10n.T("Qiyu Settings");
        Width = 580;
        Height = Math.Min(654, SystemParameters.WorkArea.Height);
        Background = SystemColors.ControlBrush;
        FontSize = 13;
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
        _themeBox.ItemsSource = _themes.Select(theme => theme.Name).ToArray();
        _themeBox.SelectedIndex = Math.Max(0, _themes.FindIndex(theme => theme.Id == currentTheme.Id));
        _themeBox.Width = 186;
        _themeBox.SelectionChanged += (_, _) => ThemeChanged();
        var editTheme = new Button { Content = L10n.T("Edit…"), Width = 76, Margin = new Thickness(10, 0, 0, 0) };
        editTheme.Click += (_, _) => _onEditTheme();

        _dockBox.ItemsSource = new[] { L10n.T("Top"), L10n.T("Bottom"), L10n.T("Left"), L10n.T("Right") };
        _dockBox.SelectedIndex = (int)Math.Clamp(currentDock, 0, 3);
        _dockBox.Width = 186;
        _dockBox.SelectionChanged += (_, _) => DockChanged();

        _scaleBox.ItemsSource = _scales.Select(value => $"{value * 100:0}%").ToArray();
        _scaleBox.SelectedIndex = Enumerable.Range(0, _scales.Length)
            .MinBy(index => Math.Abs(_scales[index] - scale));
        _scaleBox.Width = 186;
        _scaleBox.SelectionChanged += (_, _) => ScaleChanged();

        _motionBox.ItemsSource = new[] { L10n.T("Follow System"), L10n.T("Always Reduce"), L10n.T("Always Animate") };
        _motionBox.SelectedIndex = motion switch
        {
            QiyuReduceMotionMode.On => 1,
            QiyuReduceMotionMode.Off => 2,
            _ => 0
        };
        _motionBox.Width = 186;
        _motionBox.SelectionChanged += (_, _) => MotionChanged();

        _mascotBox.ItemsSource = Enum.GetValues<QiyuMascotPreference>().Select(Display).ToArray();
        _mascotBox.SelectedIndex = Array.IndexOf(Enum.GetValues<QiyuMascotPreference>(), mascot);
        _mascotBox.Width = 186;
        _mascotBox.SelectionChanged += (_, _) => MascotChanged();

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
        _languageBox.Width = 186;
        _languageBox.SelectionChanged += (_, _) => LanguageChanged();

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
        _notificationPreviewBox.Width = 186;
        _notificationPreviewBox.SelectionChanged += (_, _) => NotificationChanged();

        _notificationEnabled.IsChecked = notifications.Enabled;
        _notificationEnabled.Checked += (_, _) => NotificationChanged();
        _notificationEnabled.Unchecked += (_, _) => NotificationChanged();

        _notificationDnd.IsChecked = notifications.DoNotDisturb;
        _notificationDnd.Checked += (_, _) => NotificationChanged();
        _notificationDnd.Unchecked += (_, _) => NotificationChanged();

        _weatherCity.Text = weatherCity;
        _weatherCity.Width = 186;
        _weatherCity.LostFocus += (_, _) => DailySettingsChanged(false);

        _calendarEnabled.IsChecked = calendarEnabled;
        _calendarEnabled.Checked += (_, _) => DailySettingsChanged(true);
        _calendarEnabled.Unchecked += (_, _) => DailySettingsChanged(true);

        _waterReminders.IsChecked = waterReminders;
        _waterReminders.Checked += (_, _) => ProductivityReminderChanged();
        _waterReminders.Unchecked += (_, _) => ProductivityReminderChanged();

        _standReminders.IsChecked = standReminders;
        _standReminders.Checked += (_, _) => ProductivityReminderChanged();
        _standReminders.Unchecked += (_, _) => ProductivityReminderChanged();

        var manageModules = new Button
        {
            Content = L10n.T("Manage Modules…"),
            Width = 160
        };
        manageModules.Click += (_, _) => _onModules();

        var mailAccount = new Button
        {
            Content = L10n.T("Mail account…"),
            Width = 160
        };
        mailAccount.Click += (_, _) => _onMailAccount();

        var permissions = new Button
        {
            Content = L10n.T("Permissions…"),
            Width = 160
        };
        permissions.Click += (_, _) => _onPermissions();

        var backupStatus = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            FontSize = 12,
            Margin = new Thickness(4, 0, 4, 14),
            Visibility = Visibility.Collapsed
        };
        System.Windows.Automation.AutomationProperties.SetName(
            backupStatus, L10n.T("Backup status"));
        var exportBackup = new Button
        {
            Content = L10n.T("Export Backup…"),
            Width = 128
        };
        exportBackup.Click += (_, _) => ExportBackup(backupStatus);
        var importBackup = new Button
        {
            Content = L10n.T("Import Backup…"),
            Width = 128,
            Margin = new Thickness(10, 0, 0, 0)
        };
        importBackup.Click += (_, _) => ImportBackup(backupStatus);
        var legacyImport = new Button
        {
            Content = L10n.T("Import Old Qiyu Data…"),
            Width = 160
        };
        legacyImport.Click += (_, _) => ImportLegacySettings(backupStatus);

        _visibility.IsChecked = visible;
        _visibility.Checked += (_, _) => VisibilityChanged();
        _visibility.Unchecked += (_, _) => VisibilityChanged();

        UpdatePreview(currentTheme);
        var appearance = new StackPanel();
        appearance.Children.Add(_preview);
        Group(appearance, Row("Theme", _themeBox, editTheme), Row("Dock", _dockBox),
            Row("Scale", _scaleBox), Row("Motion", _motionBox), Row("Mascot", _mascotBox),
            Row("Language", _languageBox), Row("Show Island", _visibility));
        Note(appearance, "Scale and language apply after restart.");
        var services = new StackPanel();
        Group(services, Row("Modules", manageModules), Row("Mail", mailAccount),
            Row("Permissions", permissions));
        Note(services, "Enable Shelf to save copied text locally. Mail requires an account and an enabled module.");
        Group(services, Row("Weather city", _weatherCity), Row("Enable calendar", _calendarEnabled));
        Note(services, "Today uses your city for weather. Calendar access is optional.");
        Group(services, Row("Backup", exportBackup, importBackup), Row("Old Qiyu Data", legacyImport));
        Note(services, "Backup exports include settings, themes, tasks, focus state, Shelf text, and mail account metadata. Legacy import only includes allowlisted preferences; credentials, logs, notifications, caches, and messages are always excluded.");
        services.Children.Add(backupStatus);
        var alerts = new StackPanel();
        Group(alerts, Row("Enable notifications", _notificationEnabled),
            Row("Notification preview", _notificationPreviewBox), Row("Do not disturb", _notificationDnd));
        Note(alerts, "These options control chat messages shown on the island.");
        Group(alerts, Row("Water reminders", _waterReminders), Row("Stand reminders", _standReminders));
        Note(alerts, "Water every 60 minutes and standing every 45 minutes while Qiyu is running.");

        var root = new DockPanel { Margin = new Thickness(26, 20, 26, 18) };
        var title = new TextBlock
        {
            Text = L10n.T("Qiyu Settings"), FontSize = 23, FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 17)
        };
        var storageWarning = new TextBlock
        {
            Text = L10n.T("Some changes may not be saved"), Foreground = Brushes.Firebrick,
            VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 0, 0, 17), FontSize = 12
        };
        void RefreshWarning() => storageWarning.Visibility = LocalStorage.HasFailures
            ? Visibility.Visible : Visibility.Collapsed;
        void ScheduleRefresh() => Dispatcher.InvokeAsync(RefreshWarning);
        LocalStorage.StatusChanged += ScheduleRefresh;
        Closed += (_, _) => LocalStorage.StatusChanged -= ScheduleRefresh;
        RefreshWarning();
        var header = new Grid();
        header.Children.Add(title);
        header.Children.Add(storageWarning);
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);
        var actions = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 14, 0, 0) };
        var about = new Button { Content = L10n.T("About & Diagnostics…"), Padding = new Thickness(12, 4, 12, 4) };
        about.Click += (_, _) => _onAbout();
        var close = new Button { Content = L10n.T("Close"), MinWidth = 88, IsCancel = true };
        close.Click += (_, _) => Close();
        DockPanel.SetDock(close, Dock.Right);
        actions.Children.Add(about);
        actions.Children.Add(close);
        DockPanel.SetDock(actions, Dock.Bottom);
        root.Children.Add(actions);
        var tabs = new TabControl { BorderThickness = new Thickness(0), Background = Brushes.Transparent, Padding = new Thickness(0, 14, 0, 0) };
        foreach (var (key, page) in new[] { ("Appearance", appearance), ("Modules & Services", services), ("Alerts", alerts) })
        {
            tabs.Items.Add(new TabItem
            {
                Header = L10n.T(key), Width = 164, Padding = new Thickness(4, 6, 4, 6),
                Content = new ScrollViewer { Content = page, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }
            });
        }
        root.Children.Add(tabs);
        Content = root;
        _loading = false;
    }

    private void UpdatePreview(QiyuActiveTheme theme)
    {
        var palette = theme.Palette;
        _preview.Background = new SolidColorBrush(palette.Surface);
        var line = new DockPanel();
        var swatches = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var color in new[] { palette.Accent, palette.Success, palette.Warning, palette.Danger, palette.TextPrimary })
        {
            swatches.Children.Add(new System.Windows.Shapes.Ellipse
            {
                Fill = new SolidColorBrush(color), Width = 27, Height = 27, Margin = new Thickness(9, 0, 0, 0)
            });
        }
        DockPanel.SetDock(swatches, Dock.Right);
        line.Children.Add(swatches);
        line.Children.Add(new TextBlock
        {
            Text = theme.Name, FontSize = 18, FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
            Foreground = new SolidColorBrush(palette.TextPrimary)
        });
        _preview.Child = line;
    }

    private static void Note(Panel page, string key) => page.Children.Add(new TextBlock
    {
        Text = L10n.T(key), TextWrapping = TextWrapping.Wrap, FontSize = 13,
        Foreground = SystemColors.GrayTextBrush, Margin = new Thickness(4, 0, 4, 14)
    });

    private static void Group(Panel page, params UIElement[] rows)
    {
        var group = new StackPanel();
        foreach (var row in rows)
        {
            if (group.Children.Count > 0) group.Children.Add(new Separator { Height = 1, Opacity = 0.5 });
            group.Children.Add(row);
        }
        page.Children.Add(new Border
        {
            Child = group, CornerRadius = new CornerRadius(15), Padding = new Thickness(18, 5, 18, 5),
            Background = SystemColors.WindowBrush, Margin = new Thickness(0, 0, 0, 14)
        });
    }

    private static DockPanel Row(string key, params Control[] controls)
    {
        var row = new DockPanel { Height = 42 };
        var label = L10n.T(key);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        foreach (var control in controls)
        {
            if (control is CheckBox checkBox) checkBox.Content = null;
            else control.MinHeight = 25;
            buttons.Children.Add(control);
        }
        System.Windows.Automation.AutomationProperties.SetName(controls[0], label);
        DockPanel.SetDock(buttons, Dock.Right);
        row.Children.Add(buttons);
        row.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, FontSize = 14 });
        return row;
    }

    private void ThemeChanged()
    {
        if (_loading || _themeBox.SelectedIndex < 0) return;
        var theme = _themes[_themeBox.SelectedIndex];
        UpdatePreview(theme);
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

    private void DailySettingsChanged(bool calendarChanged)
    {
        if (_loading) return;
        QiyuSettingsStore.WeatherCity = _weatherCity.Text;
        QiyuSettingsStore.CalendarEnabled = _calendarEnabled.IsChecked == true;
        _weatherCity.Text = QiyuSettingsStore.WeatherCity;
        _onDailySettings(calendarChanged);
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

    private void ExportBackup(TextBlock status)
    {
        var dialog = new SaveFileDialog
        {
            Title = L10n.T("Export Backup…"),
            Filter = $"{L10n.T("Qiyu Backup")} (*.json)|*.json",
            DefaultExt = ".json",
            AddExtension = true,
            OverwritePrompt = true,
            FileName = $"QiyuNext-backup-{DateTime.Now:yyyy-MM-dd}.json"
        };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            File.WriteAllBytes(dialog.FileName, LocalStorage.ExportBackupData());
            ShowBackupStatus(status, L10n.T("Backup exported."), false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or StorageException)
        {
            ShowBackupStatus(status, BackupError(ex, "Unable to export backup."), true);
        }
    }

    private void ImportLegacySettings(TextBlock status)
    {
        try
        {
            var preview = LocalStorage.PreviewLegacyMigration();
            if (preview.AlreadyImported)
            {
                ShowBackupStatus(status, L10n.T("Old Qiyu settings were already imported."), false);
                return;
            }
            if (!preview.Available || string.IsNullOrEmpty(preview.Source))
            {
                ShowBackupStatus(status, L10n.T("No old Qiyu or Jarvis preferences were found."), true);
                return;
            }
            var sourceName = preview.Source == "jarvis" ? "Jarvis" : "Qiyu";
            var messageFormat = L10n.T(
                    "Found %d legacy preferences in %@. Credentials, logs, notifications, and caches are not imported.")
                .Replace("%d", "{0}")
                .Replace("%@", "{1}");
            var message = string.Format(messageFormat, preview.SettingsCount, sourceName);
            var choice = MessageBox.Show(
                this,
                message,
                L10n.T("Import old Qiyu preferences?"),
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (choice != MessageBoxResult.Yes) return;
            var result = LocalStorage.ImportLegacyMigration(preview.Source);
            ShowBackupStatus(
                status,
                string.Format(
                    L10n.T("Imported %d old preferences. Restart Qiyu to apply.")
                        .Replace("%d", "{0}"),
                    result.SettingsCount),
                false);
        }
        catch (StorageException ex) when (ex.Code == "alreadyDone")
        {
            ShowBackupStatus(status, L10n.T("Old Qiyu settings were already imported."), false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or StorageException or InvalidDataException)
        {
            ShowBackupStatus(status, BackupError(ex, "Unable to import old Qiyu settings."), true);
        }
    }

    private void ImportBackup(TextBlock status)
    {
        var dialog = new OpenFileDialog
        {
            Title = L10n.T("Import Backup…"),
            Filter = $"{L10n.T("Qiyu Backup")} (*.json)|*.json",
            DefaultExt = ".json",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            LocalStorage.ImportBackupData(File.ReadAllBytes(dialog.FileName));
            ShowBackupStatus(status, L10n.T("Backup imported. Restart Qiyu to apply."), false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or StorageException)
        {
            ShowBackupStatus(status, BackupError(ex, "Unable to import backup."), true);
        }
    }

    private static void ShowBackupStatus(TextBlock status, string message, bool error)
    {
        status.Text = message;
        status.Foreground = error ? Brushes.Firebrick : Brushes.SeaGreen;
        status.Visibility = Visibility.Visible;
        System.Windows.Automation.AutomationProperties.SetHelpText(status, message);
    }

    private static string BackupError(Exception error, string fallback)
    {
        if (error is JsonException) return L10n.T("This backup is invalid or damaged.");
        if (error is not StorageException storage) return L10n.T(fallback);
        return storage.Code switch
        {
            "incompatible" => L10n.T("This backup was created by a newer version of Qiyu."),
            "tooLarge" => L10n.T("The selected backup is too large."),
            "busy" or "unavailable" => L10n.T("Qiyu storage is unavailable. Close other copies of Qiyu and try again."),
            _ => L10n.T("This backup is invalid or damaged.")
        };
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

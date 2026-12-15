using Microsoft.Win32;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Qiyu.Next;

internal sealed partial class SettingsWindow : Window
{
    private readonly List<QiyuActiveTheme> _themes;
    private readonly Action<QiyuActiveTheme> _onTheme;
    private readonly Action<uint, IslandPosition, bool> _onPosition;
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
    private readonly ListBox _themeBox = new();
    private readonly ListBox _shapeBox = new();
    private readonly ListBox _skinBox = new();
    private readonly ListBox _avatarBox = new();
    private readonly CheckBox _islandLyrics = new();
    private readonly Action<int> _onRate;
    private readonly Action<IslandShape> _onShape;
    private readonly Action<IslandSkin>? _onSkin;
    private readonly Action<bool>? _onIslandLyrics;
    private readonly ListBox _dockBox = new();
    private readonly ListBox _scaleBox = new();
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
    private readonly Border _preview = new() { Height = 164, CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 0, 18) };
    private bool _loading;

    private sealed record SettingsPage(string Title, string Icon, string Tint, UIElement Content);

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
        Action<uint, IslandPosition, bool> onPosition,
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
        Action onAbout,
        Action<int> onRate,
        Action<IslandShape> onShape,
        Action<IslandSkin>? onSkin = null,
        Action<bool>? onIslandLyrics = null)
    {
        _onRate = onRate;
        _onShape = onShape;
        _onSkin = onSkin;
        _onIslandLyrics = onIslandLyrics;
        _onTheme = onTheme;
        _onPosition = onPosition;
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

        InitializeComponent();
        Title = L10n.T("Qiyu Settings");
        var area = SystemParameters.WorkArea;
        MinWidth = Math.Min(760, area.Width);
        MinHeight = Math.Min(480, area.Height);
        Width = Math.Min(900, area.Width);
        Height = Math.Min(692, area.Height);
        VersionText.Text = $"{L10n.T("Version")} {QiyuAppInfo.Version}";
        AboutLabel.Text = L10n.T("About & Diagnostics");
        AboutButton.Click += (_, _) => _onAbout();
        System.Windows.Automation.AutomationProperties.SetName(AboutButton, AboutLabel.Text);
        System.Windows.Automation.AutomationProperties.SetName(Navigation, Title);
        KeyDown += (_, e) =>
        {
            if (e.Key == System.Windows.Input.Key.Escape && !e.Handled) Close();
        };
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
        _themeBox.ItemsSource = _themes;
        _themeBox.ItemTemplate = (DataTemplate)FindResource("PaletteOption");
        _themeBox.Style = (Style)FindResource("Themes");
        _themeBox.SelectedIndex = Math.Max(0, _themes.FindIndex(theme => theme.Id == currentTheme.Id));
        _themeBox.SelectionChanged += (_, _) => ThemeChanged();
        System.Windows.Automation.AutomationProperties.SetName(_themeBox, L10n.T("Theme"));
        var editTheme = new Button { Content = "\uE70F", FontFamily = new FontFamily("Segoe MDL2 Assets"),
            FontSize = 15, ToolTip = L10n.T("Theme Editor"), Padding = new Thickness(8, 0, 8, 0),
            Background = Brushes.Transparent, BorderBrush = Brushes.Transparent };
        System.Windows.Automation.AutomationProperties.SetName(editTheme, L10n.T("Theme Editor"));
        editTheme.Click += (_, _) => _onEditTheme();

        _skinBox.ItemsSource = IslandSkinCatalog.All.Select(IslandSkinCatalog.DisplayName).ToArray();
        _skinBox.SelectedIndex = Array.IndexOf(IslandSkinCatalog.All, IslandUiPrefsStore.Skin);
        if (_skinBox.SelectedIndex < 0) _skinBox.SelectedIndex = 0;
        _skinBox.Style = (Style)FindResource("Segments");
        _skinBox.SelectionChanged += (_, _) =>
        {
            if (_loading || _skinBox.SelectedIndex < 0) return;
            var skin = IslandSkinCatalog.All[_skinBox.SelectedIndex];
            IslandUiPrefsStore.Skin = skin;
            _onSkin?.Invoke(skin);
            UpdatePreview(_themes[_themeBox.SelectedIndex]);
        };

        _avatarBox.ItemsSource = IslandSkinCatalog.AllAvatars.Select(IslandSkinCatalog.AvatarName).ToArray();
        _avatarBox.SelectedIndex = Array.IndexOf(IslandSkinCatalog.AllAvatars, IslandUiPrefsStore.Avatar);
        if (_avatarBox.SelectedIndex < 0) _avatarBox.SelectedIndex = 0;
        _avatarBox.Style = (Style)FindResource("Segments");
        _avatarBox.SelectionChanged += (_, _) =>
        {
            if (_loading || _avatarBox.SelectedIndex < 0) return;
            IslandUiPrefsStore.Avatar = IslandSkinCatalog.AllAvatars[_avatarBox.SelectedIndex];
            UpdatePreview(_themes[_themeBox.SelectedIndex]);
            if (Application.Current.MainWindow is MainWindow mw) mw.Island.InvalidateVisual();
        };

        _islandLyrics.IsChecked = IslandUiPrefsStore.IslandLyrics;
        _islandLyrics.Checked += (_, _) => { if (_loading) return; IslandUiPrefsStore.IslandLyrics = true; _onIslandLyrics?.Invoke(true); };
        _islandLyrics.Unchecked += (_, _) => { if (_loading) return; IslandUiPrefsStore.IslandLyrics = false; _onIslandLyrics?.Invoke(false); };

        _shapeBox.ItemsSource = new[] { L10n.T("Capsule"), L10n.T("Standard notch"), L10n.T("Minimal notch") };
        _shapeBox.SelectedIndex = (int)QiyuSettingsStore.Shape;
        _shapeBox.Style = (Style)FindResource("Segments");
        _shapeBox.SelectionChanged += (_, _) =>
        {
            if (_loading || _shapeBox.SelectedIndex < 0) return;
            var shape = (IslandShape)_shapeBox.SelectedIndex;
            QiyuSettingsStore.Shape = shape;
            _onShape(shape);
            UpdatePreview(_themes[_themeBox.SelectedIndex]);
        };

        var position = BuildPositionPage(currentDock);

        _scaleBox.ItemsSource = _scales.Select(value => $"{value * 100:0}%").ToArray();
        _scaleBox.SelectedIndex = Enumerable.Range(0, _scales.Length)
            .MinBy(index => Math.Abs(_scales[index] - scale));
        _scaleBox.Style = (Style)FindResource("Segments");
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
        _weatherCity.KeyDown += (_, e) =>
        {
            if (e.Key == System.Windows.Input.Key.Enter) DailySettingsChanged(false);
        };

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
            MinWidth = 160
        };
        legacyImport.Click += (_, _) => ImportLegacySettings(backupStatus);

        _visibility.IsChecked = visible;
        _visibility.Checked += (_, _) => VisibilityChanged();
        _visibility.Unchecked += (_, _) => VisibilityChanged();

        _preview.Background = (Brush)FindResource("Wallpaper");
        _preview.SizeChanged += (_, _) => PlacePreview();
        UpdatePreview(currentTheme);
        var appearance = new StackPanel();
        appearance.Children.Add(_preview);
        var themeHeading = Row("Theme", editTheme);
        themeHeading.MinHeight = 34;
        appearance.Children.Add(themeHeading);
        appearance.Children.Add(_themeBox);
        Group(appearance, Row("Skin", _skinBox), Row("Shape", _shapeBox), Row("Mascot", _mascotBox), Row("Island lyrics", _islandLyrics), Row("Scale", _scaleBox), Row("Show Island", _visibility));

        var services = new StackPanel();
        Group(services, Row("Modules", manageModules), Row("Mail", mailAccount));
        Note(services, "Enable Shelf to save copied text locally. Mail requires an account and an enabled module.");
        Group(services, Row("Weather city", _weatherCity), Row("Enable calendar", _calendarEnabled));
        Note(services, "Today uses your city for weather. Calendar access is optional.");

        var alerts = new StackPanel();
        Group(alerts, Row("Enable notifications", _notificationEnabled),
            Row("Notification preview", _notificationPreviewBox), Row("Do not disturb", _notificationDnd));
        Note(alerts, "These options control chat messages shown on the island.");
        Group(alerts, Row("Water reminders", _waterReminders), Row("Stand reminders", _standReminders));
        Note(alerts, "Water every 60 minutes and standing every 45 minutes while Qiyu is running.");

        var privacy = new StackPanel();
        var hideCapture = new CheckBox { IsChecked = IslandUiPrefsStore.HideFromCapture };
        hideCapture.Checked += (_, _) => { IslandUiPrefsStore.HideFromCapture = true; if (Application.Current.MainWindow is { } mw) NativeWindow.SetHideFromCapture(new System.Windows.Interop.WindowInteropHelper(mw).Handle, true); };
        hideCapture.Unchecked += (_, _) => { IslandUiPrefsStore.HideFromCapture = false; if (Application.Current.MainWindow is { } mw) NativeWindow.SetHideFromCapture(new System.Windows.Interop.WindowInteropHelper(mw).Handle, false); };
        Group(privacy, Row("Hide from screenshots & recording", hideCapture), Row("Permissions", permissions));
        Group(privacy, Row("Backup", exportBackup, importBackup), Row("Old Qiyu Data", legacyImport));
        privacy.Children.Add(backupStatus);
        Note(privacy, "Backup exports include settings, themes, tasks, focus state, Shelf text, and mail account metadata. Legacy import only includes allowlisted preferences; credentials, logs, notifications, caches, and messages are always excluded.");

        var general = new StackPanel();
        BuildMotionControls(general);
        Group(general, Row("Motion", _motionBox), Row("Language", _languageBox));
        Note(general, "Language changes take effect after restarting Qiyu.");

        Navigation.ItemsSource = new SettingsPage[]
        {
            new(L10n.T("Appearance"), "\uE790", "#07806B", appearance),
            new(L10n.T("Position & display"), "\uE7F4", "#4076B9", position),
            new(L10n.T("Motion & FPS"), "\uE9D9", "#C4751F", general),
            new(L10n.T("Modules & Services"), "\uECA5", "#148B79", services),
            new(L10n.T("Alerts"), "\uEA8F", "#EA454C", alerts),
            new(L10n.T("Privacy & Data"), "\uE72E", "#3689E6", privacy)
        };
        Navigation.SelectedIndex = 0;
        StorageWarning.Text = L10n.T("Some changes may not be saved");
        void RefreshWarning() => StorageWarning.Visibility = LocalStorage.HasFailures
            ? Visibility.Visible : Visibility.Collapsed;
        void ScheduleRefresh() => Dispatcher.InvokeAsync(RefreshWarning);
        LocalStorage.StatusChanged += ScheduleRefresh;
        Closed += (_, _) => LocalStorage.StatusChanged -= ScheduleRefresh;
        RefreshWarning();
        _loading = false;
    }

    private void Navigate(object sender, SelectionChangedEventArgs e)
    {
        if (Navigation.SelectedItem is not SettingsPage page) return;
        PageTitle.Text = page.Title;
        PageHost.Content = page.Content;
        PageHost.ScrollToHome();
    }

    internal bool SmokeTest()
    {
        try
        {
            var root = (FrameworkElement)Content;
            var size = new Size(MinWidth - 16, MinHeight - 40);
            if (Navigation.Items.Count != 6 || _preview.Child == null) return false;
            for (var index = 0; index < Navigation.Items.Count; index++)
            {
                Navigation.SelectedIndex = index;
                root.Measure(size);
                root.Arrange(new Rect(size));
                root.UpdateLayout();
                if (Navigation.SelectedItem is not SettingsPage page || PageTitle.Text != page.Title ||
                    PageHost.Content != page.Content ||
                    page.Content.RenderSize.Width <= 0 || page.Content.RenderSize.Height <= 0) return false;
            }
            return true;
        }
        finally
        {
            Close();
        }
    }

    internal void SyncTheme(QiyuActiveTheme theme)
    {
        _loading = true;
        _themes.RemoveAll(t => t.IsCustom);
        if (ThemeStore.CustomTheme() is { } custom) _themes.Add(custom);
        _themeBox.Items.Refresh();
        _themeBox.SelectedIndex = Math.Max(0, _themes.FindIndex(item => item.Id == theme.Id));
        UpdatePreview(theme);
        _loading = false;
    }

    private void UpdatePreview(QiyuActiveTheme theme)
    {
        if (_scaleBox.SelectedIndex < 0 || _dockBox.SelectedIndex < 0) return;
        var attached = _shapeBox.SelectedIndex > 0 && !_position.Floating;
        var minimal = _shapeBox.SelectedIndex == 2;
        var side = _dock;
        var preference = (QiyuMascotPreference)Math.Clamp(_mascotBox.SelectedIndex, 0, Enum.GetValues<QiyuMascotPreference>().Length - 1);
        var hidden = preference == QiyuMascotPreference.Hidden;
        var vertical = side is 2 or 3;
        var skin = _skinBox.SelectedIndex >= 0 ? IslandSkinCatalog.All[_skinBox.SelectedIndex] : IslandUiPrefsStore.Skin;
        var visuals = IslandSkinCatalog.Resolve(skin, theme.Palette);
        var scale = _scales[_scaleBox.SelectedIndex] * (vertical ? (minimal ? .93 : .40) : .87);
        var label = new TextBlock
        {
            Text = vertical ? "09\n41" : "09:41",
            TextAlignment = TextAlignment.Center,
            Foreground = new SolidColorBrush(visuals.TextPrimary),
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            FontSize = minimal ? 15 : 18,
            Margin = vertical ? new Thickness(0, minimal && !hidden ? 16 : 0, 0, 0) : new Thickness(hidden ? 0 : 30, 0, 0, 0),
            HorizontalAlignment = vertical || minimal ? HorizontalAlignment.Center : HorizontalAlignment.Left
        };
        var content = new Grid();
        if (!vertical && !minimal)
        {
            content.Children.Add(new TextBlock
            {
                Text = DateTime.Today.ToString(QiyuLocalization.Current == QiyuLocale.SimplifiedChinese ? "M月d日 ddd" : "MMM d, ddd",
                    System.Globalization.CultureInfo.GetCultureInfo(QiyuLocalization.Current == QiyuLocale.SimplifiedChinese ? "zh-CN" : "en-US")),
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
                Foreground = new SolidColorBrush(visuals.TextSecondary)
            });
        }
        if (!hidden) content.Children.Add(new Image
        {
            Width = 22, Height = 22,
            Source = LivingMascot.PreviewImage(MascotSelection.ExpressionFor(preference) ?? QiyuMascotExpression.Idle, visuals),
            VerticalAlignment = vertical ? VerticalAlignment.Top : VerticalAlignment.Center,
            HorizontalAlignment = vertical ? HorizontalAlignment.Center : HorizontalAlignment.Left
        });
        content.Children.Add(label);
        _preview.Child = new Border
        {
            Background = new LinearGradientBrush(visuals.SurfaceTop, visuals.SurfaceBottom, 90),
            BorderBrush = new SolidColorBrush(visuals.Border),
            BorderThickness = new Thickness(1),
            CornerRadius = Corners(side, attached, minimal ? 15 : 20),
            Padding = vertical ? new Thickness(0, 10, 0, 10) : new Thickness(14, 0, 14, 0),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
            Width = minimal ? (vertical ? 30 : 116) : (vertical ? 44 : 248),
            Height = minimal ? (vertical ? 104 : 30) : (vertical ? 248 : 44),
            LayoutTransform = new ScaleTransform(scale, scale), Child = content,
            Visibility = _visibility.IsChecked == true ? Visibility.Visible : Visibility.Hidden
        };
        PlacePreview();
        RefreshMarker();
    }

    private void PlacePreview()
    {
        if (_preview.Child is not Border b || b.LayoutTransform is not ScaleTransform t) return;
        var width = Math.Max(0, _preview.ActualWidth - b.Width * t.ScaleX);
        var height = Math.Max(0, _preview.Height - b.Height * t.ScaleY);
        var gap = _shapeBox.SelectedIndex > 0 ? 0 : 8;
        var x = !_position.Floating && _dock >= 2 ? (_dock == 2 ? gap : width - gap) : width * _position.X;
        var y = !_position.Floating && _dock < 2 ? (_dock == 0 ? gap : height - gap) : height * _position.Y;
        b.Margin = new Thickness(Math.Max(0, Math.Floor(x)), Math.Max(0, Math.Floor(y)), 0, 0);
    }

    private static void Note(Panel page, string key) => page.Children.Add(new TextBlock
    {
        Text = L10n.T(key),
        TextWrapping = TextWrapping.Wrap,
        FontSize = 12,
        LineHeight = 18,
        Foreground = (Brush)Application.Current.FindResource("Qiyu.TextSecondary"),
        Margin = new Thickness(8, 0, 8, 16)
    });

    private static void Group(Panel page, params UIElement[] rows)
    {
        var group = new StackPanel();
        foreach (var row in rows)
        {
            if (group.Children.Count > 0)
            {
                group.Children.Add(new Border
                {
                    Height = 1,
                    Background = (Brush)Application.Current.FindResource("Qiyu.Border")
                });
            }
            group.Children.Add(row);
        }
        page.Children.Add(new Border
        {
            Child = group,
            Padding = new Thickness(0, 0, 0, 0),
            BorderBrush = (Brush)Application.Current.FindResource("Qiyu.Border"),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Margin = new Thickness(0, 0, 0, 14)
        });
    }

    private static Grid Row(string key, params Control[] controls)
    {
        var row = new Grid { MinHeight = 52 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var label = L10n.T(key);
        var trailing = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center
        };
        foreach (var control in controls)
        {
            control.VerticalAlignment = VerticalAlignment.Center;
            trailing.Children.Add(control);
        }
        Grid.SetColumn(trailing, 1);
        row.Children.Add(trailing);
        row.Children.Add(new TextBlock
        {
            Text = label,
            VerticalAlignment = VerticalAlignment.Center,
            FontSize = 14,
            TextWrapping = TextWrapping.Wrap,
            Foreground = (Brush)Application.Current.FindResource("Qiyu.TextPrimary"),
            Margin = new Thickness(0, 0, 18, 0)
        });
        if (controls[0] is not Button) System.Windows.Automation.AutomationProperties.SetName(controls[0], label);
        return row;
    }

    private void ThemeChanged()
    {
        if (_loading) return;
        if (_themeBox.SelectedIndex < 0)
        {
            _loading = true;
            _themeBox.SelectedIndex = Math.Max(0, _themes.FindIndex(item => item.Id == ThemeStore.Current.Id));
            _loading = false;
            return;
        }
        var theme = _themes[_themeBox.SelectedIndex];
        UpdatePreview(theme);
        ThemeStore.SelectBuiltIn(theme);
        _onTheme(theme);
    }

    private void RefreshAppearance()
    {
        if (!_loading && _themeBox.SelectedIndex >= 0) UpdatePreview(_themes[_themeBox.SelectedIndex]);
    }

    private void ScaleChanged()
    {
        if (_loading || _scaleBox.SelectedIndex < 0) return;
        var scale = _scales[_scaleBox.SelectedIndex];
        QiyuSettingsStore.Scale = scale;
        UpdatePreview(_themes[_themeBox.SelectedIndex]);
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
        RefreshAppearance();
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
        if (!calendarChanged && QiyuSettingsStore.WeatherCity == _weatherCity.Text) return;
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
        UpdatePreview(_themes[_themeBox.SelectedIndex]);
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
            _ => L10n.T(preference.ToString())
        };
    }
}

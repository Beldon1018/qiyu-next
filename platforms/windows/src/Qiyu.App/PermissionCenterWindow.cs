using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Qiyu.Next;

internal sealed class PermissionCenterWindow : Window
{
    private readonly QiyuPermissionCenter _center;
    private readonly Action _onOpenMailAccount;
    private readonly Action<QiyuPermissionKind>? _onPermissionChanged;
    private readonly StackPanel _rows = new();
    private IReadOnlyList<QiyuPermissionRow> _current = Array.Empty<QiyuPermissionRow>();

    public PermissionCenterWindow(
        QiyuPermissionCenter? center = null,
        Action? onOpenMailAccount = null,
        Action<QiyuPermissionKind>? onPermissionChanged = null)
    {
        _center = center ?? QiyuPermissionCenter.Shared;
        _onOpenMailAccount = onOpenMailAccount ?? (() => { });
        _onPermissionChanged = onPermissionChanged;
        Title = L10n.T("Permissions");
        Width = 700;
        Height = Math.Min(720, SystemParameters.WorkArea.Height - 60);
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ShowInTaskbar = true;
        Topmost = true;
        Background = SystemColors.ControlBrush;
        FontFamily = QiyuFonts.Family;
        FontSize = 13;
        BuildInterface();
        Loaded += async (_, _) => await RefreshAsync();
    }

    public async Task RefreshAsync()
    {
        _current = await _center.GetRowsAsync();
        _rows.Children.Clear();
        foreach (var row in _current)
        {
            _rows.Children.Add(BuildRow(row));
        }
    }

    private void BuildInterface()
    {
        var root = new DockPanel { Margin = new Thickness(28, 24, 28, 20) };
        var title = new TextBlock
        {
            Text = L10n.T("Permissions"),
            FontSize = 23,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 10)
        };
        DockPanel.SetDock(title, Dock.Top);
        root.Children.Add(title);

        var note = new TextBlock
        {
            Text = L10n.T(
                "Qiyu never requests permission at startup. Each capability is requested only after you enable its feature or press Request Access."),
            TextWrapping = TextWrapping.Wrap,
            Foreground = SystemColors.GrayTextBrush,
            Margin = new Thickness(0, 0, 0, 16)
        };
        DockPanel.SetDock(note, Dock.Top);
        root.Children.Add(note);

        var footer = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 14, 0, 0) };
        var refresh = new Button { Content = L10n.T("Refresh"), Padding = new Thickness(12, 4, 12, 4) };
        refresh.Click += async (_, _) => await RefreshAsync();
        var close = new Button
        {
            Content = L10n.T("Close"),
            MinWidth = 88,
            IsCancel = true,
            Margin = new Thickness(12, 0, 0, 0)
        };
        close.Click += (_, _) => Close();
        DockPanel.SetDock(close, Dock.Right);
        footer.Children.Add(refresh);
        footer.Children.Add(close);
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);

        var scroll = new ScrollViewer
        {
            Content = _rows,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        root.Children.Add(scroll);
        Content = root;
    }

    private Border BuildRow(QiyuPermissionRow row)
    {
        var left = new StackPanel();
        var heading = new DockPanel { LastChildFill = true };
        var status = new TextBlock
        {
            Text = StatusTitle(row.Status),
            Foreground = StatusBrush(row.Status),
            FontSize = 12,
            FontWeight = FontWeights.Medium,
            VerticalAlignment = VerticalAlignment.Center
        };
        DockPanel.SetDock(status, Dock.Right);
        heading.Children.Add(status);
        heading.Children.Add(new TextBlock
        {
            Text = KindTitle(row.Kind),
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center
        });
        left.Children.Add(heading);
        left.Children.Add(new TextBlock
        {
            Text = KindDetail(row.Kind),
            TextWrapping = TextWrapping.Wrap,
            Foreground = SystemColors.GrayTextBrush,
            FontSize = 12,
            Margin = new Thickness(0, 4, 12, 0)
        });

        var action = new Button
        {
            Content = ButtonTitle(row),
            Width = 156,
            VerticalAlignment = VerticalAlignment.Center,
            IsEnabled = ButtonEnabled(row)
        };
        action.Click += async (_, _) => await PerformAsync(row.Kind);
        System.Windows.Automation.AutomationProperties.SetName(
            action, $"{KindTitle(row.Kind)}, {ButtonTitle(row)}");

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(left, 0);
        Grid.SetColumn(action, 1);
        grid.Children.Add(left);
        grid.Children.Add(action);

        return new Border
        {
            Child = grid,
            Padding = new Thickness(14, 12, 14, 12),
            Margin = new Thickness(0, 0, 0, 9),
            CornerRadius = new CornerRadius(14),
            Background = SystemColors.WindowBrush
        };
    }

    private async Task PerformAsync(QiyuPermissionKind kind)
    {
        if (kind == QiyuPermissionKind.MailCredentials)
        {
            _onOpenMailAccount();
            return;
        }
        await _center.PerformAsync(kind);
        _onPermissionChanged?.Invoke(kind);
        await Task.Delay(150);
        await RefreshAsync();
    }

    private static string ButtonTitle(QiyuPermissionRow row)
    {
        if (row.Kind == QiyuPermissionKind.MailCredentials)
        {
            return row.Status switch
            {
                QiyuPermissionStatus.Authorized => L10n.T("Enabled"),
                QiyuPermissionStatus.NotDetermined => L10n.T("Set Up Mail…"),
                _ => L10n.T("Fix Mail Account…")
            };
        }
        return row.Action switch
        {
            QiyuPermissionAction.Request => L10n.T("Request Access"),
            QiyuPermissionAction.OpenSettings => L10n.T("Open System Settings"),
            _ when row.Status == QiyuPermissionStatus.Restricted => L10n.T("Managed by System"),
            _ => StatusTitle(row.Status)
        };
    }

    private static bool ButtonEnabled(QiyuPermissionRow row)
    {
        if (row.Kind == QiyuPermissionKind.MailCredentials)
        {
            return row.Status is not QiyuPermissionStatus.Authorized and
                not QiyuPermissionStatus.Restricted;
        }
        return row.Action != QiyuPermissionAction.None;
    }

    private static string KindTitle(QiyuPermissionKind kind) => kind switch
    {
        QiyuPermissionKind.Accessibility => L10n.T("Accessibility Access"),
        QiyuPermissionKind.ChatNotifications => L10n.T("Chat Notifications"),
        QiyuPermissionKind.ReminderNotifications => L10n.T("Reminder Notifications"),
        QiyuPermissionKind.Calendar => L10n.T("Calendar Access"),
        QiyuPermissionKind.ScreenRecording => L10n.T("Screen Recording"),
        QiyuPermissionKind.MailCredentials => L10n.T("Mail Credentials"),
        _ => kind.ToString()
    };

    private static string KindDetail(QiyuPermissionKind kind) => kind switch
    {
        QiyuPermissionKind.Accessibility => L10n.T(
            "Allows Qiyu to read player controls in Soda Music and similar Accessibility-only apps."),
        QiyuPermissionKind.ChatNotifications => L10n.T(
            "Reads WeChat, QQ, and WeCom notifications locally. Windows uses Notification Listener access."),
        QiyuPermissionKind.ReminderNotifications => L10n.T(
            "Shows local focus, task, water, and standing reminders."),
        QiyuPermissionKind.Calendar => L10n.T(
            "Reads upcoming events for the Today module."),
        QiyuPermissionKind.ScreenRecording => L10n.T(
            "Uses a window-only capture for Soda Music artwork. Qiyu never captures the full screen."),
        QiyuPermissionKind.MailCredentials => L10n.T(
            "Stores an IMAP password in Credential Manager. Mail bodies and credentials are never included in backups."),
        _ => ""
    };

    private static string StatusTitle(QiyuPermissionStatus status) => status switch
    {
        QiyuPermissionStatus.NotDetermined => L10n.T("Not requested"),
        QiyuPermissionStatus.Authorized => L10n.T("Enabled"),
        QiyuPermissionStatus.Denied => L10n.T("Denied"),
        QiyuPermissionStatus.Restricted => L10n.T("Restricted"),
        _ => ""
    };

    private static Brush StatusBrush(QiyuPermissionStatus status) => status switch
    {
        QiyuPermissionStatus.Authorized => Brushes.SeaGreen,
        QiyuPermissionStatus.Denied => Brushes.DarkOrange,
        _ => SystemColors.GrayTextBrush
    };
}

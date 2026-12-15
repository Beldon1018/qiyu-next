using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Qiyu.Next;

internal sealed class MailAccountWindow : Window
{
    private sealed record Preset(string Name, string Host, ushort Port);

    private static readonly Preset[] Presets =
    [
        new("Custom", "", 993),
        new("iCloud", "imap.mail.me.com", 993),
        new("Gmail / Google Workspace", "imap.gmail.com", 993),
        new("Outlook / Microsoft 365", "outlook.office365.com", 993),
        new("QQ Mail", "imap.qq.com", 993),
        new("163 Mail", "imap.163.com", 993)
    ];

    private readonly QiyuMailAccountSettings _initial;
    private readonly Action<QiyuMailAccountSettings, string?> _onSave;
    private readonly Action _onRemove;
    private readonly Func<QiyuMailAccountSettings, string, Task<string?>> _onTest;
    private readonly ComboBox _provider = new();
    private readonly TextBox _host = new();
    private readonly TextBox _port = new();
    private readonly TextBox _username = new();
    private readonly PasswordBox _password = new();
    private readonly TextBox _mailbox = new();
    private readonly TextBlock _status = new();
    private readonly Button _test = new();

    public MailAccountWindow(
        QiyuMailAccountSettings settings,
        bool hasStoredPassword,
        Action<QiyuMailAccountSettings, string?> onSave,
        Action onRemove,
        Func<QiyuMailAccountSettings, string, Task<string?>> onTest)
    {
        _initial = settings;
        _onSave = onSave;
        _onRemove = onRemove;
        _onTest = onTest;
        Title = L10n.T("Mail account…");
        Width = 560;
        Height = 540;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ShowInTaskbar = true;
        SetResourceReference(StyleProperty, "Qiyu.Dialog");
        BuildInterface(hasStoredPassword);
    }

    private void BuildInterface(bool hasStoredPassword)
    {
        var root = new StackPanel { Margin = new Thickness(28) };
        root.Children.Add(new TextBlock
        {
            Text = L10n.T("IMAP Mail"),
            FontSize = 22,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 10)
        });
        root.Children.Add(new TextBlock
        {
            Text = L10n.T("Use an app password from your mail provider. Credentials are stored in Windows Credential Manager and are never written to diagnostics."),
            Foreground = Brushes.Gray,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 16)
        });

        _provider.ItemsSource = Presets.Select(preset => preset.Name).ToArray();
        _provider.SelectedIndex = PresetIndex(_initial.Host);
        _provider.Width = 260;
        _provider.SelectionChanged += (_, _) => ApplyPreset();
        AddRow(root, "Provider", _provider);

        _host.Text = _initial.Host;
        _host.Width = 320;
        AddRow(root, "IMAP host", _host);
        _port.Text = _initial.Port.ToString();
        _port.Width = 100;
        AddRow(root, "Port", _port);
        _username.Text = _initial.Username;
        _username.Width = 320;
        AddRow(root, "Username", _username);
        _password.PasswordChar = '●';
        _password.Width = 320;
        _password.ToolTip = hasStoredPassword
            ? L10n.T("Leave blank to keep the saved password")
            : L10n.T("App password");
        AddRow(root, "Password", _password);
        _mailbox.Text = _initial.Mailbox;
        _mailbox.Width = 200;
        AddRow(root, "Mailbox", _mailbox);

        _status.Foreground = Brushes.Gray;
        _status.TextWrapping = TextWrapping.Wrap;
        _status.Margin = new Thickness(0, 10, 0, 12);
        root.Children.Add(_status);

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        _test.Content = L10n.T("Test Connection");
        _test.MinWidth = 120;
        _test.Margin = new Thickness(0, 0, 10, 0);
        _test.Click += async (_, _) => await TestAsync();
        var remove = new Button
        {
            Content = L10n.T("Remove Account"),
            MinWidth = 110,
            Margin = new Thickness(0, 0, 10, 0),
            IsEnabled = _initial.IsConfigured
        };
        remove.Click += (_, _) =>
        {
            _onRemove();
            Close();
        };
        var cancel = new Button
        {
            Content = L10n.T("Cancel"),
            MinWidth = 86,
            Margin = new Thickness(0, 0, 10, 0),
            IsCancel = true
        };
        var save = new Button
        {
            Content = L10n.T("Save"),
            MinWidth = 86,
            IsDefault = true
        };
        save.Click += (_, _) => Save();
        actions.Children.Add(_test);
        actions.Children.Add(remove);
        actions.Children.Add(cancel);
        actions.Children.Add(save);
        root.Children.Add(actions);
        Content = new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    private static void AddRow(Panel panel, string label, UIElement control)
    {
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(0, 0, 0, 10)
        };
        row.Children.Add(new TextBlock
        {
            Text = L10n.T(label),
            Width = 110,
            TextAlignment = TextAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0)
        });
        row.Children.Add(control);
        panel.Children.Add(row);
    }

    private static int PresetIndex(string host)
    {
        var index = Array.FindIndex(Presets, preset =>
            !string.IsNullOrEmpty(preset.Host) &&
            string.Equals(preset.Host, host, StringComparison.OrdinalIgnoreCase));
        return index < 0 ? 0 : index;
    }

    private void ApplyPreset()
    {
        if (_provider.SelectedIndex < 0) return;
        var preset = Presets[_provider.SelectedIndex];
        if (string.IsNullOrEmpty(preset.Host)) return;
        _host.Text = preset.Host;
        _port.Text = preset.Port.ToString();
    }

    private QiyuMailAccountSettings? ReadSettings()
    {
        var host = _host.Text.Trim();
        var username = _username.Text.Trim();
        var mailbox = _mailbox.Text.Trim();
        if (host.Length == 0 || username.Length == 0 || mailbox.Length == 0 ||
            !ushort.TryParse(_port.Text, out var port) || port == 0)
        {
            _status.Text = L10n.T("Host, port, username, and mailbox are required.");
            return null;
        }
        return new QiyuMailAccountSettings(host, port, username, mailbox);
    }

    private string? EffectivePassword(QiyuMailAccountSettings settings)
    {
        if (!string.IsNullOrEmpty(_password.Password)) return _password.Password;
        return WindowsMailCredentialStore.LoadPassword(settings.CredentialAccount);
    }

    private async Task TestAsync()
    {
        var settings = ReadSettings();
        if (settings is null) return;
        var password = EffectivePassword(settings) ?? "";
        var oauthToken = Environment.GetEnvironmentVariable("QIYU_MAIL_OAUTH_TOKEN")?.Trim();
        if (string.IsNullOrEmpty(password) && string.IsNullOrEmpty(oauthToken))
        {
            _status.Text = L10n.T("Enter an app password before testing.");
            return;
        }
        _test.IsEnabled = false;
        _status.Text = L10n.T("Testing connection…");
        var error = await _onTest(settings, password);
        _test.IsEnabled = true;
        _status.Text = string.IsNullOrWhiteSpace(error)
            ? L10n.T("Connection successful.")
            : error;
    }

    private void Save()
    {
        var settings = ReadSettings();
        if (settings is null) return;
        var password = string.IsNullOrEmpty(_password.Password) ? null : _password.Password;
        _onSave(settings, password);
        Close();
    }
}

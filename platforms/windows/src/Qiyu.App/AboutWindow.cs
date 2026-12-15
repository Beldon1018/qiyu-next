using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Qiyu.Next;

internal sealed class AboutWindow : Window
{
    private readonly Func<string> _diagnostics;
    private readonly Func<byte[]?> _diagnosticBundle;
    private readonly Action _onRestart;
    private readonly TextBlock _status = new();
    private readonly Button _releaseButton = new() { Content = L10n.T("Open Release"), Visibility = Visibility.Collapsed };
    private readonly Button _installButton = new() { Content = L10n.T("Download & Install"), Visibility = Visibility.Collapsed };
    private readonly Button _checkButton = new() { Content = L10n.T("Check for Updates") };
    private Uri? _releaseUrl;
    private QiyuUpdateManifest? _updateManifest;

    public AboutWindow(
        Func<string> diagnostics,
        Func<byte[]?> diagnosticBundle,
        Action onRestart)
    {
        _diagnostics = diagnostics;
        _diagnosticBundle = diagnosticBundle;
        _onRestart = onRestart;
        Title = L10n.T("About Qiyu Next");
        Width = 620;
        Height = 500;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ShowInTaskbar = true;
        SetResourceReference(StyleProperty, "Qiyu.Dialog");
        BuildInterface();
    }

    public async Task CheckForUpdatesAsync()
    {
        _checkButton.IsEnabled = false;
        _status.Text = L10n.T("Checking…");
        _status.Foreground = Brushes.Gray;
        var result = await QiyuUpdateService.CheckAsync(QiyuAppInfo.Version);
        _checkButton.IsEnabled = true;
        switch (result)
        {
            case QiyuUpdateResult.NotConfigured:
                _status.Text = L10n.T("Update channel not configured");
                break;
            case QiyuUpdateResult.Current:
                _status.Text = L10n.T("Up to date");
                break;
            case QiyuUpdateResult.Available available:
                _status.Text = $"{L10n.T("Update available")}: {available.Manifest.Version}";
                _releaseUrl = Uri.TryCreate(available.Manifest.Url, UriKind.Absolute, out var uri)
                    ? uri
                    : null;
                _releaseButton.Visibility = _releaseUrl is null
                    ? Visibility.Collapsed
                    : Visibility.Visible;
                _updateManifest = available.Manifest;
                _installButton.Visibility = WindowsUpdateInstaller.CanInstall(available.Manifest)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
                break;
            case QiyuUpdateResult.Failed:
                _status.Text = L10n.T("Unable to check updates");
                break;
        }
    }

    private void BuildInterface()
    {
        var root = new StackPanel { Margin = new Thickness(34) };
        AddBlock(root, new TextBlock
        {
            Text = "Qiyu Next",
            FontSize = 28,
            FontWeight = FontWeights.SemiBold
        });
        AddBlock(root, new TextBlock
        {
            Text = $"{L10n.T("Version")} {QiyuAppInfo.Version} ({QiyuAppInfo.Build})",
            Foreground = Brushes.Gray
        });
        AddBlock(root, new TextBlock
        {
            Text = L10n.T("A native desktop island for music, focus, tasks, and quick system controls."),
            TextWrapping = TextWrapping.Wrap,
            Width = 540
        });
        AddBlock(root, new TextBlock
        {
            Text = $"{L10n.T("License")}: MIT OR Apache-2.0",
            Foreground = Brushes.Gray
        });
        if (QiyuAppInfo.RepositoryUrl is { } repository)
        {
            var link = new Button
            {
                Content = $"{L10n.T("Repository")}: {repository.Host}",
                Padding = new Thickness(0),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = Brushes.DodgerBlue
            };
            link.Click += (_, _) => OpenUrl(repository);
            AddBlock(root, link);
        }

        _checkButton.Click += async (_, _) => await CheckForUpdatesAsync();
        _releaseButton.Click += (_, _) => OpenUrl(_releaseUrl);
        _installButton.Click += async (_, _) => await InstallUpdateAsync();
        var updateRow = new StackPanel { Orientation = Orientation.Horizontal };
        _releaseButton.Margin = new Thickness(10, 0, 0, 0);
        _installButton.Margin = new Thickness(10, 0, 0, 0);
        updateRow.Children.Add(_checkButton);
        updateRow.Children.Add(_releaseButton);
        updateRow.Children.Add(_installButton);
        AddBlock(root, updateRow);
        _status.Foreground = Brushes.Gray;
        AddBlock(root, _status);

        var copy = new Button { Content = L10n.T("Copy Diagnostics"), Width = 140 };
        copy.Click += (_, _) =>
        {
            Clipboard.SetText(_diagnostics());
            _status.Text = L10n.T("Diagnostics copied");
        };
        var save = new Button { Content = L10n.T("Save Diagnostic Bundle…"), MinWidth = 174 };
        save.Margin = new Thickness(10, 0, 0, 0);
        save.Click += (_, _) => SaveDiagnostics();
        var restart = new Button { Content = L10n.T("Restart"), Width = 96 };
        restart.Click += (_, _) => _onRestart();
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        buttons.Children.Add(copy);
        buttons.Children.Add(save);
        restart.Margin = new Thickness(10, 0, 0, 0);
        buttons.Children.Add(restart);
        AddBlock(root, buttons);
        Content = new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    private async Task InstallUpdateAsync()
    {
        if (_updateManifest is not { } manifest || !WindowsUpdateInstaller.CanInstall(manifest))
        {
            return;
        }
        var answer = MessageBox.Show(
            this,
            L10n.T("Qiyu Next will download the package, verify its SHA-256 digest, quit, and restart after installation."),
            L10n.T("Install update?"),
            MessageBoxButton.OKCancel,
            MessageBoxImage.Question);
        if (answer != MessageBoxResult.OK) return;

        _installButton.IsEnabled = false;
        _checkButton.IsEnabled = false;
        _status.Text = L10n.T("Downloading update…");
        var result = await WindowsUpdateInstaller.InstallAsync(manifest);
        _installButton.IsEnabled = true;
        _checkButton.IsEnabled = true;
        switch (result)
        {
            case QiyuWindowsUpdateInstallResult.Installed:
                _status.Text = L10n.T("Update verified. Restarting…");
                dispatcherShutdown();
                break;
            case QiyuWindowsUpdateInstallResult.Unavailable:
                _status.Text = L10n.T("Automatic installation is unavailable");
                break;
            case QiyuWindowsUpdateInstallResult.Failed failed:
                _status.Text = failed.Message;
                break;
        }

        void dispatcherShutdown()
        {
            Dispatcher.BeginInvoke(new Action(() => Application.Current.Shutdown()));
        }
    }

    private void SaveDiagnostics()
    {
        var bundle = _diagnosticBundle();
        if (bundle is null)
        {
            _status.Text = L10n.T("Unable to save Diagnostics");
            return;
        }
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            FileName = "qiyu-diagnostics.qiyudiag.json",
            Filter = "Qiyu diagnostic bundle (*.json)|*.json"
        };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            System.IO.File.WriteAllBytes(dialog.FileName, bundle);
            _status.Text = L10n.T("Diagnostic bundle saved");
        }
        catch
        {
            _status.Text = L10n.T("Unable to save Diagnostics");
        }
    }

    private static void AddBlock(Panel panel, UIElement child)
    {
        child.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 13));
        panel.Children.Add(child);
    }

    private static void OpenUrl(Uri? uri)
    {
        if (uri is null) return;
        Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
    }
}

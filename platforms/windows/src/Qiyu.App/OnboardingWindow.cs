using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Qiyu.Next;

internal sealed class OnboardingWindow : Window
{
    private readonly Action _onContinue;
    private readonly Action _onOpenSettings;
    private readonly Action _onOpenPermissions;
    private bool _finished;

    public OnboardingWindow(
        Action onContinue,
        Action onOpenSettings,
        Action onOpenPermissions)
    {
        _onContinue = onContinue;
        _onOpenSettings = onOpenSettings;
        _onOpenPermissions = onOpenPermissions;
        Title = L10n.T("Welcome to Qiyu Next");
        Width = 640;
        Height = 500;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        SetResourceReference(StyleProperty, "Qiyu.Dialog");
        BuildInterface();
        Closed += (_, _) => Finish();
    }

    private void BuildInterface()
    {
        var root = new StackPanel { Margin = new Thickness(38) };
        AddBlock(root, new TextBlock
        {
            Text = L10n.T("Welcome to Qiyu Next"),
            FontSize = 28,
            FontWeight = FontWeights.SemiBold
        });
        AddBlock(root, new TextBlock
        {
            Text = L10n.T("A native desktop island for music, focus, tasks, and quick system controls."),
            TextWrapping = TextWrapping.Wrap,
            Foreground = Brushes.Gray,
            Width = 540
        });
        foreach (var key in new[]
                 {
                     "Native on macOS and Windows",
                     "Shared visuals without a web view",
                     "Keyboard and accessibility friendly"
                 })
        {
            AddBlock(root, new TextBlock
            {
                Text = $"✓  {L10n.T(key)}",
                FontSize = 13,
                FontWeight = FontWeights.Medium
            });
        }
        AddBlock(root, new TextBlock
        {
            Text = L10n.T(
                "This build does not request Accessibility, Notifications, or Microphone access during onboarding."),
            TextWrapping = TextWrapping.Wrap,
            Foreground = Brushes.Gray,
            Width = 540
        });
        AddBlock(root, new TextBlock
        {
            Text = L10n.T("Permissions are requested only when a feature actually needs them."),
            TextWrapping = TextWrapping.Wrap,
            Foreground = Brushes.Gray,
            Width = 540
        });

        var permissions = new Button
        {
            Content = L10n.T("Review Permissions…"),
            MinWidth = 150,
            Margin = new Thickness(0, 0, 10, 0)
        };
        permissions.Click += (_, _) => _onOpenPermissions();
        var settings = new Button
        {
            Content = L10n.T("Open Settings"),
            Width = 120,
            Margin = new Thickness(0, 0, 10, 0)
        };
        settings.Click += (_, _) => _onOpenSettings();
        var continueButton = new Button
        {
            Content = L10n.T("Continue"),
            Width = 110,
            IsDefault = true
        };
        continueButton.Click += (_, _) => Close();
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        buttons.Children.Add(permissions);
        buttons.Children.Add(settings);
        buttons.Children.Add(continueButton);
        AddBlock(root, buttons);
        Content = new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    private static void AddBlock(Panel panel, UIElement child)
    {
        child.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 13));
        panel.Children.Add(child);
    }

    private void Finish()
    {
        if (_finished) return;
        _finished = true;
        _onContinue();
    }
}

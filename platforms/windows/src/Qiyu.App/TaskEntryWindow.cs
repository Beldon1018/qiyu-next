using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Qiyu.Next;

internal sealed record QiyuTaskDraft(string Title, DateTimeOffset? DueAt);

internal sealed class TaskEntryWindow : Window
{
    private readonly TextBox _title = new();
    private readonly ComboBox _due = new();

    public QiyuTaskDraft? Result { get; private set; }

    public TaskEntryWindow(Window owner)
    {
        Owner = owner;
        Title = L10n.T("New task");
        Width = 430;
        Height = 235;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        Topmost = true;
        FontFamily = QiyuFonts.Family;
        Background = new SolidColorBrush(Color.FromRgb(24, 27, 33));

        var root = new StackPanel { Margin = new Thickness(24) };
        root.Children.Add(new TextBlock
        {
            Text = L10n.T("Add a task and choose when Qiyu should remind you."),
            Foreground = Brushes.White,
            FontSize = 15,
            Margin = new Thickness(0, 0, 0, 14)
        });

        _title.FontSize = 16;
        _title.Padding = new Thickness(10, 8, 10, 8);
        _title.Margin = new Thickness(0, 0, 0, 12);
        root.Children.Add(_title);

        _due.ItemsSource = new[]
        {
            L10n.T("No reminder"),
            L10n.T("In one hour"),
            L10n.T("Today at 18:00"),
            L10n.T("Tomorrow at 09:00")
        };
        _due.SelectedIndex = 0;
        _due.Margin = new Thickness(0, 0, 0, 18);
        root.Children.Add(_due);

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        var cancel = new Button
        {
            Content = L10n.T("Cancel"),
            MinWidth = 88,
            Margin = new Thickness(0, 0, 10, 0),
            IsCancel = true
        };
        var add = new Button
        {
            Content = L10n.T("Add"),
            MinWidth = 88,
            IsDefault = true
        };
        add.Click += (_, _) => Commit();
        actions.Children.Add(cancel);
        actions.Children.Add(add);
        root.Children.Add(actions);
        Content = root;

        Loaded += (_, _) => _title.Focus();
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                DialogResult = false;
            }
        };
    }

    private void Commit()
    {
        var value = _title.Text.Trim();
        if (value.Length == 0) return;
        Result = new QiyuTaskDraft(value, ReminderDate(_due.SelectedIndex));
        DialogResult = true;
    }

    private static DateTimeOffset? ReminderDate(int index)
    {
        var now = DateTimeOffset.Now;
        return index switch
        {
            1 => now.AddHours(1),
            2 => TodayAt(now, 18),
            3 => TomorrowAt(now, 9),
            _ => null
        };
    }

    private static DateTimeOffset TodayAt(DateTimeOffset now, int hour)
    {
        var local = now.LocalDateTime.Date.AddHours(hour);
        var value = new DateTimeOffset(local, now.Offset);
        return value > now.AddMinutes(5) ? value : value.AddDays(1);
    }

    private static DateTimeOffset TomorrowAt(DateTimeOffset now, int hour)
    {
        var local = now.LocalDateTime.Date.AddDays(1).AddHours(hour);
        return new DateTimeOffset(local, now.Offset);
    }
}

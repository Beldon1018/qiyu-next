using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace Qiyu.Next;

internal sealed partial class SettingsWindow
{
    private void BuildMotionControls(Panel page)
    {
        var initial = QiyuSettingsStore.FrameRateLimit;
        var auto = new CheckBox { IsChecked = initial == 0 };
        var slider = new Slider
        {
            Minimum = 15, Maximum = 240, TickFrequency = 1, IsSnapToTickEnabled = true,
            SmallChange = 1, LargeChange = 5, IsMoveToPointEnabled = true,
            Value = initial == 0 ? 60 : initial, VerticalAlignment = VerticalAlignment.Center,
            Style = (Style)FindResource("RateSlider")
        };
        var input = new TextBox { Width = 72, TextAlignment = TextAlignment.Center, MaxLength = 3, ToolTip = "15–240 FPS",
            Text = ((int)slider.Value).ToString(), FontWeight = FontWeights.SemiBold };
        var name = $"{L10n.T("Frame rate limit")}  ·  15–240 FPS";
        AutomationProperties.SetName(slider, name);
        AutomationProperties.SetName(input, name);
        var presets = new ListBox { ItemsSource = new[] { 30, 60, 90, 120, 144, 240 },
            Style = (Style)FindResource("Segments"), Width = double.NaN, Margin = new Thickness(0, 14, 0, 20) };
        AutomationProperties.SetName(presets, L10n.T("Frame rate presets"));
        var row = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
        var suffix = new TextBlock { Text = "FPS", Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(suffix, Dock.Right);
        DockPanel.SetDock(input, Dock.Right);
        row.Children.Add(suffix);
        row.Children.Add(input);
        row.Children.Add(slider);
        var manual = new StackPanel();
        manual.Children.Add(new TextBlock { Text = name, FontWeight = FontWeights.SemiBold });
        manual.Children.Add(row);
        manual.Children.Add(presets);
        page.Children.Add(Row("Match display", auto));
        page.Children.Add(manual);
        var dragging = false;
        var syncing = false;
        void Apply(bool save)
        {
            if (syncing) return;
            syncing = true;
            var fps = (int)slider.Value;
            input.Text = fps.ToString();
            presets.SelectedItem = presets.Items.Contains(fps) ? fps : null;
            manual.IsEnabled = auto.IsChecked != true;
            manual.Opacity = manual.IsEnabled ? 1 : .5;
            syncing = false;
            if (_loading) return;
            var limit = manual.IsEnabled ? fps : 0;
            _onRate(limit);
            if (save) QiyuSettingsStore.FrameRateLimit = limit;
        }
        void CommitText()
        {
            if (int.TryParse(input.Text, out var fps)) slider.Value = Math.Clamp(fps, 15, 240);
            input.Text = ((int)slider.Value).ToString();
        }
        input.LostKeyboardFocus += (_, _) => CommitText();
        input.PreviewTextInput += (_, e) => e.Handled = !e.Text.All(char.IsAsciiDigit);
        input.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            CommitText();
            input.SelectAll();
            e.Handled = true;
        };
        presets.SelectionChanged += (_, _) =>
        {
            if (!syncing && presets.SelectedItem is int fps) slider.Value = fps;
        };
        slider.AddHandler(Thumb.DragStartedEvent, new DragStartedEventHandler((_, _) => dragging = true), true);
        slider.AddHandler(Thumb.DragCompletedEvent, new DragCompletedEventHandler((_, _) =>
        {
            dragging = false;
            Apply(true);
        }), true);
        slider.ValueChanged += (_, _) => Apply(!dragging);
        auto.Checked += (_, _) => Apply(true);
        auto.Unchecked += (_, _) => Apply(true);
        Apply(false);
    }
}

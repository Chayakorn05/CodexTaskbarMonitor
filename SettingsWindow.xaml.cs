using System;
using System.Windows;
using System.Windows.Input;
using CodexTaskbarMonitor.Services;

namespace CodexTaskbarMonitor;

public partial class SettingsWindow : Window
{
    private static readonly System.Windows.Media.SolidColorBrush SelectedBg = CreateBrush(0x17, 0x29, 0x3B);
    private static readonly System.Windows.Media.SolidColorBrush SelectedBorder = CreateBrush(0x38, 0xBD, 0xF8);
    private static readonly System.Windows.Media.SolidColorBrush SelectedFg = CreateBrush(0x7D, 0xD3, 0xFC);

    private static readonly System.Windows.Media.SolidColorBrush DefaultBg = CreateBrush(0x25, 0x2A, 0x34);
    private static readonly System.Windows.Media.SolidColorBrush DefaultBorder = CreateBrush(0x35, 0x3A, 0x43);
    private static readonly System.Windows.Media.SolidColorBrush DefaultFg = CreateBrush(0xD1, 0xD5, 0xDB);

    private readonly UsageMonitor _monitor;
    private readonly System.Windows.Controls.Button[] _intervalButtons;
    private bool _syncing;
    private bool _draggingOpacity;

    public SettingsWindow(UsageMonitor monitor)
    {
        _monitor = monitor;

        InitializeComponent();

        _intervalButtons = new[]
        {
            Interval1Button,
            Interval2Button,
            Interval5Button,
            Interval10Button
        };

        _monitor.Changed += Render;
        Closed += (_, _) =>
        {
            if (_draggingOpacity)
            {
                _draggingOpacity = false;
                _monitor.SetWidgetOpacity(OpacitySlider.Value / 100.0, save: true);
            }

            _monitor.Changed -= Render;
        };

        Render();
    }

    private void Render()
    {
        _syncing = true;
        try
        {
            var settings = _monitor.Settings;

            foreach (var button in _intervalButtons)
            {
                int minutes = int.Parse(button.Tag.ToString()!);
                bool selected = settings.RefreshIntervalMinutes == minutes;

                button.Background = selected ? SelectedBg : DefaultBg;
                button.BorderBrush = selected ? SelectedBorder : DefaultBorder;
                button.Foreground = selected ? SelectedFg : DefaultFg;
                button.FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal;
            }

            int opacityPercent = (int)Math.Round(settings.WidgetOpacity * 100);
            if (!_draggingOpacity)
                OpacitySlider.Value = opacityPercent;

            OpacityValueText.Text = $"{opacityPercent}%";
            NotifyCheck.IsChecked = settings.NotifyBelowTenPercent;
            StartupCheck.IsChecked = settings.StartWithWindows;
        }
        finally
        {
            _syncing = false;
        }
    }

    private void IntervalButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button button &&
            int.TryParse(button.Tag?.ToString(), out int minutes))
        {
            _monitor.SetRefreshInterval(minutes);
        }
    }

    private void OpacitySlider_ValueChanged(
        object sender,
        RoutedPropertyChangedEventArgs<double> e)
    {
        if (_syncing || !IsLoaded)
            return;

        int percent = (int)Math.Round(e.NewValue);
        OpacityValueText.Text = $"{percent}%";

        _monitor.SetWidgetOpacity(percent / 100.0, save: !_draggingOpacity);
    }

    private void OpacitySlider_PreviewMouseLeftButtonDown(
        object sender,
        MouseButtonEventArgs e)
    {
        _draggingOpacity = true;
    }

    private void OpacitySlider_PreviewMouseLeftButtonUp(
        object sender,
        MouseButtonEventArgs e)
    {
        CommitOpacityDrag();
    }

    private void OpacitySlider_LostMouseCapture(
        object sender,
        System.Windows.Input.MouseEventArgs e)
    {
        CommitOpacityDrag();
    }

    private void CommitOpacityDrag()
    {
        if (!_draggingOpacity)
            return;

        _draggingOpacity = false;
        _monitor.SetWidgetOpacity(
            Math.Round(OpacitySlider.Value) / 100.0,
            save: true);
    }

    private void NotifyCheck_Click(object sender, RoutedEventArgs e)
    {
        _monitor.SetNotifyBelowTenPercent(NotifyCheck.IsChecked == true);
    }

    private void StartupCheck_Click(object sender, RoutedEventArgs e)
    {
        bool desired = StartupCheck.IsChecked == true;

        if (_monitor.SetStartWithWindows(desired, out string? error))
        {
            StartupErrorText.Visibility = Visibility.Collapsed;
            StartupErrorText.Text = string.Empty;
        }
        else
        {
            StartupErrorText.Text = error ?? "ตั้งค่าเปิดพร้อม Windows ไม่สำเร็จ";
            StartupErrorText.Visibility = Visibility.Visible;
            Render();
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private static System.Windows.Media.SolidColorBrush CreateBrush(byte r, byte g, byte b)
    {
        var brush = new System.Windows.Media.SolidColorBrush(
            System.Windows.Media.Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}

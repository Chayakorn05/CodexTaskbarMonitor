using System;
using System.Windows;
using System.Windows.Threading;
using CodexTaskbarMonitor.Services;

namespace CodexTaskbarMonitor;

public partial class MainWindow : Window
{
    private static readonly System.Windows.Media.SolidColorBrush ConnectedBg = CreateBrush(0x13, 0x2E, 0x24);
    private static readonly System.Windows.Media.SolidColorBrush ConnectedDot = CreateBrush(0x10, 0xB9, 0x81);
    private static readonly System.Windows.Media.SolidColorBrush ConnectedFg = CreateBrush(0x6E, 0xE7, 0xB7);

    private static readonly System.Windows.Media.SolidColorBrush PartialBg = CreateBrush(0x33, 0x29, 0x14);
    private static readonly System.Windows.Media.SolidColorBrush PartialDot = CreateBrush(0xF5, 0x9E, 0x0B);
    private static readonly System.Windows.Media.SolidColorBrush PartialFg = CreateBrush(0xFD, 0xE6, 0x8A);

    private static readonly System.Windows.Media.SolidColorBrush OfflineBg = CreateBrush(0x35, 0x19, 0x1C);
    private static readonly System.Windows.Media.SolidColorBrush OfflineDot = CreateBrush(0xEF, 0x44, 0x44);
    private static readonly System.Windows.Media.SolidColorBrush OfflineFg = CreateBrush(0xFC, 0xA5, 0xA5);

    private static readonly System.Windows.Media.SolidColorBrush RefreshingBg = CreateBrush(0x17, 0x29, 0x3B);
    private static readonly System.Windows.Media.SolidColorBrush RefreshingDot = CreateBrush(0x38, 0xBD, 0xF8);
    private static readonly System.Windows.Media.SolidColorBrush RefreshingFg = CreateBrush(0x7D, 0xD3, 0xFC);

    private static readonly System.Windows.Media.SolidColorBrush ConnectingBg = CreateBrush(0x25, 0x2A, 0x34);
    private static readonly System.Windows.Media.SolidColorBrush ConnectingDot = CreateBrush(0x9C, 0xA3, 0xAF);
    private static readonly System.Windows.Media.SolidColorBrush ConnectingFg = CreateBrush(0xD1, 0xD5, 0xDB);

    private readonly UsageMonitor _monitor;
    private readonly Action? _openSettings;
    private readonly DispatcherTimer _countdownTimer = new();
    private bool _userResized;
    private bool _isAutoSizing;
    private double _lastAutoHeight;

    public MainWindow(UsageMonitor monitor, Action? openSettings = null)
    {
        _monitor = monitor;
        _openSettings = openSettings;

        InitializeComponent();

        _countdownTimer.Interval = TimeSpan.FromSeconds(1);
        _countdownTimer.Tick += (_, _) => UpdateCountdowns();

        SizeChanged += (_, e) =>
        {
            if (IsLoaded &&
                !_isAutoSizing &&
                e.HeightChanged &&
                Math.Abs(ActualHeight - _lastAutoHeight) > 1.5)
            {
                _userResized = true;
            }
        };

        Loaded += (_, _) => FitHeightToContent(recenter: true);

        _monitor.Changed += Render;
        Closed += (_, _) =>
        {
            _countdownTimer.Stop();
            _monitor.Changed -= Render;
        };

        Render();
        _countdownTimer.Start();
    }

    private void Render()
    {
        bool refreshing = _monitor.IsRefreshing;
        bool onlyOne = _monitor.Settings.EnabledCount <= 1;

        RenderProvider(
            CodexCard, CodexCheck, ProviderIds.Codex, refreshing, onlyOne);

        RenderProvider(
            ClaudeCard, ClaudeCheck, ProviderIds.Claude, refreshing, onlyOne);

        RenderProvider(
            AntigravityCard, AntigravityCheck, ProviderIds.Antigravity, refreshing, onlyOne);

        RenderOverallStatus(refreshing);

        RefreshButton.IsEnabled = !refreshing;
        RefreshButton.Content = refreshing ? "กำลังอัปเดต..." : "Refresh";

        if (IsLoaded && !_userResized)
        {
            Dispatcher.BeginInvoke(
                DispatcherPriority.Loaded,
                new Action(() => FitHeightToContent(recenter: false)));
        }
    }

    private void FitHeightToContent(bool recenter)
    {
        if (_userResized || WindowState != WindowState.Normal)
            return;

        if (Content is not FrameworkElement root || root.ActualWidth <= 0)
            return;

        UpdateLayout();

        double chromeHeight = ActualHeight - root.ActualHeight;
        double cardsWidth = Math.Max(
            100,
            root.ActualWidth
                - CardsScrollViewer.Padding.Left
                - CardsScrollViewer.Padding.Right);

        CardsPanel.Measure(new System.Windows.Size(
            cardsWidth,
            double.PositiveInfinity));

        double headerHeight =
            HeaderGrid.ActualHeight
            + HeaderGrid.Margin.Top
            + HeaderGrid.Margin.Bottom;

        double footerHeight = FooterBorder.ActualHeight;

        // เผื่อ 4 px กัน sub-pixel rounding ทำให้แถบเลื่อนโผล่
        double desiredHeight =
            chromeHeight
            + headerHeight
            + CardsPanel.DesiredSize.Height
            + footerHeight
            + 4;

        var workArea = SystemParameters.WorkArea;
        double maxHeight = Math.Max(MinHeight, workArea.Height - 40);
        double targetHeight = Math.Clamp(desiredHeight, MinHeight, maxHeight);

        if (Math.Abs(ActualHeight - targetHeight) < 1)
        {
            _lastAutoHeight = ActualHeight;
            return;
        }

        _isAutoSizing = true;
        try
        {
            _lastAutoHeight = targetHeight;
            Height = targetHeight;

            if (recenter)
            {
                Top = workArea.Top + (workArea.Height - targetHeight) / 2;
            }
            else if (Top + targetHeight > workArea.Bottom - 8)
            {
                Top = Math.Max(
                    workArea.Top + 8,
                    workArea.Bottom - targetHeight - 8);
            }

            UpdateLayout();
        }
        finally
        {
            _isAutoSizing = false;
        }
    }

    private void RenderOverallStatus(bool refreshing)
    {
        if (refreshing)
        {
            SetOverallStatus("Refreshing", RefreshingBg, RefreshingDot, RefreshingFg);
            return;
        }

        int enabled = 0;
        int connected = 0;
        int offline = 0;

        foreach (var provider in _monitor.Providers)
        {
            if (!_monitor.IsEnabled(provider.Id))
                continue;

            enabled++;
            var snapshot = _monitor.GetSnapshot(provider.Id);

            if (snapshot?.Data != null)
                connected++;
            else if (snapshot?.Error != null)
                offline++;
        }

        if (connected == enabled && enabled > 0)
            SetOverallStatus("Connected", ConnectedBg, ConnectedDot, ConnectedFg);
        else if (offline == enabled && enabled > 0)
            SetOverallStatus("Offline", OfflineBg, OfflineDot, OfflineFg);
        else if (connected > 0 && offline > 0)
            SetOverallStatus("Partial", PartialBg, PartialDot, PartialFg);
        else
            SetOverallStatus("Connecting...", ConnectingBg, ConnectingDot, ConnectingFg);
    }

    private void SetOverallStatus(
        string text,
        System.Windows.Media.Brush background,
        System.Windows.Media.Brush dot,
        System.Windows.Media.Brush foreground)
    {
        OverallStatusText.Text = text;
        OverallStatusBadge.Background = background;
        OverallStatusDot.Fill = dot;
        OverallStatusText.Foreground = foreground;
    }

    private void UpdateCountdowns()
    {
        if (_monitor.IsEnabled(ProviderIds.Codex))
            CodexCard.UpdateCountdowns();

        if (_monitor.IsEnabled(ProviderIds.Claude))
            ClaudeCard.UpdateCountdowns();

        if (_monitor.IsEnabled(ProviderIds.Antigravity))
            AntigravityCard.UpdateCountdowns();
    }

    private void RenderProvider(
        Widgets.ProviderCard card,
        System.Windows.Controls.CheckBox check,
        string providerId,
        bool refreshing,
        bool onlyOne)
    {
        bool enabled = _monitor.IsEnabled(providerId);

        card.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
        check.IsChecked = enabled;

        // ตัวสุดท้ายที่เปิดอยู่ปิดไม่ได้ ต้องเหลืออย่างน้อย 1 ตัว
        check.IsEnabled = !(enabled && onlyOne);

        if (enabled)
            card.Render(_monitor.GetSnapshot(providerId), refreshing);
    }

    private void ProviderCheck_Click(object sender, RoutedEventArgs e)
    {
        var box = (System.Windows.Controls.CheckBox)sender;

        string providerId = ReferenceEquals(box, CodexCheck)
            ? ProviderIds.Codex
            : ReferenceEquals(box, ClaudeCheck)
                ? ProviderIds.Claude
                : ProviderIds.Antigravity;

        _monitor.SetEnabled(providerId, box.IsChecked == true);

        // SetEnabled ที่สำเร็จจะเรียก Render เองผ่าน Changed
        // เรียกซ้ำเพื่อคืนสถานะ checkbox กรณีถูกปฏิเสธ
        Render();
    }

    private async void RefreshButton_Click(
        object sender,
        RoutedEventArgs e)
    {
        await _monitor.RefreshAsync();
    }

    private void SettingsButton_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (_openSettings != null)
        {
            _openSettings();
            return;
        }

        var settingsWindow = new SettingsWindow(_monitor) { Owner = this };
        settingsWindow.Show();
    }

    private static System.Windows.Media.SolidColorBrush CreateBrush(byte r, byte g, byte b)
    {
        var brush = new System.Windows.Media.SolidColorBrush(
            System.Windows.Media.Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}

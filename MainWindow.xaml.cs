
using System;
using System.Windows;
using System.Windows.Threading;
using CodexTaskbarMonitor.Services;

namespace CodexTaskbarMonitor;

public partial class MainWindow : Window
{
    private readonly CodexUsageService _usageService = new();
    private readonly DispatcherTimer _timer = new();
    private bool _refreshing = false;

    public MainWindow()
    {
        InitializeComponent();

        FiveHourText.Text = "--%";
        WeeklyText.Text = "--%";
        FiveHourBar.Value = 0;
        WeeklyBar.Value = 0;

        _timer.Interval = TimeSpan.FromMinutes(5);
        _timer.Tick += async (_, _) => await RefreshUsageAsync();

        Loaded += async (_, _) =>
        {
            await RefreshUsageAsync();
            _timer.Start();
        };

        Closed += (_, _) => _timer.Stop();
    }

    private async System.Threading.Tasks.Task RefreshUsageAsync()
    {
        if (_refreshing) return;

        _refreshing = true;
        ConnectionStatus.Text = "กำลังอัปเดตข้อมูล...";

        try
        {
            var usage = await _usageService.GetUsageAsync();

            if (!IsLoaded) return;

            FiveHourText.Text = $"{usage.FiveHourRemaining}%";
            WeeklyText.Text = $"{usage.WeeklyRemaining}%";

            FiveHourBar.Value = usage.FiveHourRemaining;
            WeeklyBar.Value = usage.WeeklyRemaining;

            FiveHourReset.Text =
                $"รีเซ็ต: {usage.FiveHourReset.ToLocalTime():dd/MM/yyyy HH:mm}";

            WeeklyReset.Text =
                $"รีเซ็ต: {usage.WeeklyReset.ToLocalTime():dd/MM/yyyy HH:mm}";

            ConnectionStatus.Text =
                $"อัปเดตล่าสุด: {DateTime.Now:HH:mm:ss}";
        }
        catch (Exception ex)
        {
            ConnectionStatus.Text = "ไม่สามารถอัปเดตข้อมูลได้";

            FiveHourText.Text = "--%";
            WeeklyText.Text = "--%";
            FiveHourBar.Value = 0;
            WeeklyBar.Value = 0;
            FiveHourReset.Text = "ไม่มีข้อมูลล่าสุด";
            WeeklyReset.Text = "ไม่มีข้อมูลล่าสุด";

            System.Windows.MessageBox.Show(
                ex.Message,
                "Codex Connection Error",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        finally
        {
            _refreshing = false;
        }
    }

    private async void RefreshButton_Click(
        object sender,
        RoutedEventArgs e)
    {
        await RefreshUsageAsync();
    }
}

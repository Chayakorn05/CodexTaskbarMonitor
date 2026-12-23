using System;
using CodexTaskbarMonitor.Models;

namespace CodexTaskbarMonitor.Widgets;

public partial class ProviderRow : System.Windows.Controls.UserControl
{
    private const double StaleOpacity = 0.5;

    public ProviderRow()
    {
        InitializeComponent();
    }

    public string ProviderName
    {
        set => NameText.Text = value;
    }

    public System.Windows.Media.Brush Accent
    {
        set => Dot.Fill = value;
    }

    public void UpdateUsage(UsageData usage)
    {
        FiveHourText.Text = $"{usage.FiveHourRemaining}%";
        WeeklyText.Text = $"{usage.WeeklyRemaining}%";

        FiveHourText.Foreground = UsageColors.For(usage.FiveHourRemaining);
        WeeklyText.Foreground = UsageColors.For(usage.WeeklyRemaining);

        FiveHourText.Opacity = 1;
        WeeklyText.Opacity = 1;

        ToolTip = null;
    }

    public void ShowUnavailable(string? reason, LastUsage? lastKnown)
    {
        var now = DateTimeOffset.Now;
        int? fiveHour = lastKnown?.FiveHourRemaining(now);
        int? weekly = lastKnown?.WeeklyRemaining(now);

        ShowStale(FiveHourText, fiveHour);
        ShowStale(WeeklyText, weekly);

        // เอาเมาส์ชี้ที่แถวเพื่อดูสาเหตุที่ดึงข้อมูลไม่ได้
        ToolTip = lastKnown != null && (fiveHour ?? weekly) != null
            ? $"ตัวเลขเดิมเมื่อ {lastKnown.AtText} (ตอนนี้ดึงข้อมูลไม่ได้){Environment.NewLine}{reason}"
            : reason;
    }

    private static void ShowStale(
        System.Windows.Controls.TextBlock text,
        int? remaining)
    {
        text.Text = remaining is { } value ? $"{value}%" : "--%";
        text.Foreground = remaining is { } known
            ? UsageColors.For(known)
            : System.Windows.Media.Brushes.Gray;
        text.Opacity = remaining != null ? StaleOpacity : 1;
    }
}

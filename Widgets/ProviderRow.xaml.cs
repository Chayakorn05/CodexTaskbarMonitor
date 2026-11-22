using CodexTaskbarMonitor.Models;

namespace CodexTaskbarMonitor.Widgets;

public partial class ProviderRow : System.Windows.Controls.UserControl
{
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

        ToolTip = null;
    }

    public void ShowUnavailable(string? reason)
    {
        FiveHourText.Text = "--%";
        WeeklyText.Text = "--%";

        FiveHourText.Foreground = System.Windows.Media.Brushes.Gray;
        WeeklyText.Foreground = System.Windows.Media.Brushes.Gray;

        // เอาเมาส์ชี้ที่แถวเพื่อดูสาเหตุที่ดึงข้อมูลไม่ได้
        ToolTip = reason;
    }
}

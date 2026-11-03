
using CodexTaskbarMonitor.Models;
using System.Windows.Controls;
using System.Windows.Media;

namespace CodexTaskbarMonitor.Widgets;

public partial class TaskbarWidget : System.Windows.Controls.UserControl
{
    public TaskbarWidget()
    {
        InitializeComponent();
    }

    public void UpdateUsage(UsageData usage)
    {
        FiveHourText.Text = $"{usage.FiveHourRemaining}%";
        WeeklyText.Text = $"{usage.WeeklyRemaining}%";

        FiveHourText.Foreground =
            GetColor(usage.FiveHourRemaining);

        WeeklyText.Foreground =
            GetColor(usage.WeeklyRemaining);
    }

    public void ShowUnavailable()
    {
        FiveHourText.Text = "--%";
        WeeklyText.Text = "--%";

        FiveHourText.Foreground =
            System.Windows.Media.Brushes.Gray;

        WeeklyText.Foreground =
            System.Windows.Media.Brushes.Gray;
    }

    private static System.Windows.Media.Brush GetColor(int remaining)
    {
        if (remaining <= 20)
            return System.Windows.Media.Brushes.OrangeRed;

        if (remaining <= 50)
            return System.Windows.Media.Brushes.Gold;

        return System.Windows.Media.Brushes.LightGreen;
    }
}

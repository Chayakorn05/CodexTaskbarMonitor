namespace CodexTaskbarMonitor.Widgets;

internal static class UsageColors
{
    public static System.Windows.Media.Brush For(int remaining)
    {
        if (remaining <= 20)
            return System.Windows.Media.Brushes.OrangeRed;

        if (remaining <= 50)
            return System.Windows.Media.Brushes.Gold;

        return System.Windows.Media.Brushes.LightGreen;
    }
}

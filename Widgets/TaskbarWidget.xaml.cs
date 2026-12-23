using System.Windows;
using CodexTaskbarMonitor.Services;

namespace CodexTaskbarMonitor.Widgets;

public partial class TaskbarWidget : System.Windows.Controls.UserControl
{
    public const double SingleColumnWidth = 308;
    public const double TwoColumnWidth = 608;

    public TaskbarWidget()
    {
        InitializeComponent();
    }

    /// <summary>วาดใหม่ตามค่าตั้งค่าและข้อมูลล่าสุดใน monitor</summary>
    public void Render(UsageMonitor monitor)
    {
        // ปรับ opacity เฉพาะเนื้อหาด้านใน เพื่อให้พื้นหลัง #01000000 ยังรับคลิกได้เต็มพื้นที่
        ContentPanel.Opacity = monitor.Settings.WidgetOpacity;

        bool splitTwoColumns = monitor.Settings.EnabledCount >= 3;
        UpdateLayoutMode(splitTwoColumns);

        Apply(CodexRow, monitor, ProviderIds.Codex);
        Apply(ClaudeRow, monitor, ProviderIds.Claude);
        Apply(AntigravityRow, monitor, ProviderIds.Antigravity);

        NormalizeRowMargins(LeftStack);
        NormalizeRowMargins(RightStack);
    }

    private void UpdateLayoutMode(bool splitTwoColumns)
    {
        Width = splitTwoColumns ? TwoColumnWidth : SingleColumnWidth;
        RightColumn.Visibility = splitTwoColumns
            ? Visibility.Visible
            : Visibility.Collapsed;

        var targetParent = splitTwoColumns ? RightStack : LeftStack;
        if (!ReferenceEquals(AntigravityRow.Parent, targetParent))
        {
            if (AntigravityRow.Parent is System.Windows.Controls.Panel current)
                current.Children.Remove(AntigravityRow);

            targetParent.Children.Add(AntigravityRow);
        }
    }

    private static void NormalizeRowMargins(System.Windows.Controls.Panel panel)
    {
        bool seenVisible = false;

        foreach (UIElement child in panel.Children)
        {
            if (child is not FrameworkElement element ||
                element.Visibility != Visibility.Visible)
                continue;

            element.Margin = seenVisible
                ? new Thickness(0, 2, 0, 0)
                : new Thickness(0);
            seenVisible = true;
        }
    }

    private static void Apply(
        ProviderRow row,
        UsageMonitor monitor,
        string providerId)
    {
        bool enabled = monitor.IsEnabled(providerId);

        row.Visibility = enabled
            ? Visibility.Visible
            : Visibility.Collapsed;

        if (!enabled)
            return;

        var snapshot = monitor.GetSnapshot(providerId);

        if (snapshot?.Data is { } data)
            row.UpdateUsage(data);
        else if (snapshot != null)
            row.ShowUnavailable(snapshot.Error, snapshot.LastKnown);
        // ยังไม่มี snapshot = รอบแรกยังไม่เสร็จ คงค่า --% ไว้
    }
}

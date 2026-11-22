using System.Windows;
using CodexTaskbarMonitor.Services;

namespace CodexTaskbarMonitor.Widgets;

public partial class TaskbarWidget : System.Windows.Controls.UserControl
{
    public TaskbarWidget()
    {
        InitializeComponent();
    }

    /// <summary>วาดใหม่ตามค่าตั้งค่าและข้อมูลล่าสุดใน monitor</summary>
    public void Render(UsageMonitor monitor)
    {
        // ปรับ opacity เฉพาะเนื้อหาด้านใน เพื่อให้พื้นหลัง #01000000 ยังรับคลิกได้เต็มพื้นที่
        ContentPanel.Opacity = monitor.Settings.WidgetOpacity;

        Apply(CodexRow, monitor, ProviderIds.Codex);
        Apply(ClaudeRow, monitor, ProviderIds.Claude);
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
            row.ShowUnavailable(snapshot.Error);
        // ยังไม่มี snapshot = รอบแรกยังไม่เสร็จ คงค่า --% ไว้
    }
}

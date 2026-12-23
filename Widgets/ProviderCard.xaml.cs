using System;
using CodexTaskbarMonitor.Models;

namespace CodexTaskbarMonitor.Widgets;

public partial class ProviderCard : System.Windows.Controls.UserControl
{
    private const int LowQuotaThreshold = 20;

    private static readonly System.Windows.Media.SolidColorBrush ConnectedBg = CreateBrush(0x13, 0x2E, 0x24);
    private static readonly System.Windows.Media.SolidColorBrush ConnectedDot = CreateBrush(0x10, 0xB9, 0x81);
    private static readonly System.Windows.Media.SolidColorBrush ConnectedFg = CreateBrush(0x6E, 0xE7, 0xB7);

    private static readonly System.Windows.Media.SolidColorBrush OfflineBg = CreateBrush(0x35, 0x19, 0x1C);
    private static readonly System.Windows.Media.SolidColorBrush OfflineDot = CreateBrush(0xEF, 0x44, 0x44);
    private static readonly System.Windows.Media.SolidColorBrush OfflineFg = CreateBrush(0xFC, 0xA5, 0xA5);

    private static readonly System.Windows.Media.SolidColorBrush RefreshingBg = CreateBrush(0x17, 0x29, 0x3B);
    private static readonly System.Windows.Media.SolidColorBrush RefreshingDot = CreateBrush(0x38, 0xBD, 0xF8);
    private static readonly System.Windows.Media.SolidColorBrush RefreshingFg = CreateBrush(0x7D, 0xD3, 0xFC);

    private static readonly System.Windows.Media.SolidColorBrush ConnectingBg = CreateBrush(0x25, 0x2A, 0x34);
    private static readonly System.Windows.Media.SolidColorBrush ConnectingDot = CreateBrush(0x9C, 0xA3, 0xAF);
    private static readonly System.Windows.Media.SolidColorBrush ConnectingFg = CreateBrush(0xD1, 0xD5, 0xDB);

    private static readonly System.Windows.Media.SolidColorBrush EmptyAlertBg = CreateBrush(0x35, 0x19, 0x1C);
    private static readonly System.Windows.Media.SolidColorBrush EmptyAlertBorder = CreateBrush(0xEF, 0x44, 0x44);
    private static readonly System.Windows.Media.SolidColorBrush EmptyAlertFg = CreateBrush(0xFC, 0xA5, 0xA5);

    private static readonly System.Windows.Media.SolidColorBrush LowAlertBg = CreateBrush(0x33, 0x29, 0x14);
    private static readonly System.Windows.Media.SolidColorBrush LowAlertBorder = CreateBrush(0xF5, 0x9E, 0x0B);
    private static readonly System.Windows.Media.SolidColorBrush LowAlertFg = CreateBrush(0xFD, 0xE6, 0x8A);

    private static readonly System.Windows.Media.SolidColorBrush MutedFg = CreateBrush(0x9C, 0xA3, 0xAF);
    private static readonly System.Windows.Media.SolidColorBrush CountdownFg = CreateBrush(0xD1, 0xD5, 0xDB);

    private const double StaleOpacity = 0.5;

    private UsageData? _currentData;
    private LastUsage? _staleUsage;

    public ProviderCard()
    {
        InitializeComponent();
    }

    public string Title
    {
        set => TitleText.Text = value;
    }

    public System.Windows.Media.Brush Accent
    {
        set => Dot.Fill = value;
    }

    public void Render(ProviderSnapshot? snapshot, bool refreshing)
    {
        ErrorBox.Visibility = System.Windows.Visibility.Collapsed;
        QuotaAlertBox.Visibility = System.Windows.Visibility.Collapsed;

        _staleUsage = null;
        SetValuesOpacity(1, 1);

        if (snapshot?.Data is { } data)
        {
            _currentData = data;

            ShowWindow(
                FiveHourText, FiveHourBar, FiveHourReset, FiveHourCountdown,
                data.FiveHourRemaining, data.FiveHourReset);

            ShowWindow(
                WeeklyText, WeeklyBar, WeeklyReset, WeeklyCountdown,
                data.WeeklyRemaining, data.WeeklyReset);

            UpdateQuotaAlert(data);

            UpdatedText.Text = $"อัปเดต {snapshot.UpdatedAt:HH:mm:ss}";
            UpdatedText.Visibility = System.Windows.Visibility.Visible;

            if (refreshing)
                SetStatus("Refreshing", RefreshingBg, RefreshingDot, RefreshingFg);
            else
                SetStatus("Connected", ConnectedBg, ConnectedDot, ConnectedFg);

            return;
        }

        _currentData = null;

        ClearWindow(FiveHourText, FiveHourBar, FiveHourReset, FiveHourCountdown);
        ClearWindow(WeeklyText, WeeklyBar, WeeklyReset, WeeklyCountdown);

        if (snapshot?.Error is { } error)
        {
            ErrorText.Text = error;
            ErrorBox.Visibility = System.Windows.Visibility.Visible;

            UpdatedText.Text = $"{snapshot.UpdatedAt:HH:mm:ss}";
            UpdatedText.Visibility = System.Windows.Visibility.Visible;

            _staleUsage = snapshot.LastKnown;

            if (ShowStaleUsage() && _staleUsage is { } stale)
                ErrorText.Text =
                    $"{error}{Environment.NewLine}ตัวเลขสีจางเป็นข้อมูลเดิมเมื่อ {stale.AtText}";

            if (refreshing)
                SetStatus("Refreshing", RefreshingBg, RefreshingDot, RefreshingFg);
            else
                SetStatus("Offline", OfflineBg, OfflineDot, OfflineFg);
        }
        else
        {
            UpdatedText.Visibility = System.Windows.Visibility.Collapsed;

            if (refreshing)
                SetStatus("Refreshing", RefreshingBg, RefreshingDot, RefreshingFg);
            else
                SetStatus("Connecting...", ConnectingBg, ConnectingDot, ConnectingFg);
        }
    }

    /// <summary>อัปเดตเวลานับถอยหลังโดยไม่ต้องวาดการ์ดใหม่ทั้งหมด</summary>
    public void UpdateCountdowns()
    {
        if (_currentData is not { } data)
        {
            ShowStaleUsage();
            return;
        }

        UpdateCountdownText(FiveHourCountdown, data.FiveHourReset);
        UpdateCountdownText(WeeklyCountdown, data.WeeklyReset);
        UpdateQuotaAlert(data);
    }

    /// <summary>แสดงตัวเลขเดิมแบบสีจาง คืน false ถ้าไม่มีรอบไหนใช้ได้แล้ว</summary>
    private bool ShowStaleUsage()
    {
        if (_staleUsage is not { } stale)
            return false;

        var now = DateTimeOffset.Now;
        int? fiveHour = stale.FiveHourRemaining(now);
        int? weekly = stale.WeeklyRemaining(now);

        if (fiveHour is { } five)
            ShowWindow(
                FiveHourText, FiveHourBar, FiveHourReset, FiveHourCountdown,
                five, stale.Data.FiveHourReset);
        else
            ClearWindow(FiveHourText, FiveHourBar, FiveHourReset, FiveHourCountdown);

        if (weekly is { } week)
            ShowWindow(
                WeeklyText, WeeklyBar, WeeklyReset, WeeklyCountdown,
                week, stale.Data.WeeklyReset);
        else
            ClearWindow(WeeklyText, WeeklyBar, WeeklyReset, WeeklyCountdown);

        SetValuesOpacity(
            fiveHour != null ? StaleOpacity : 1,
            weekly != null ? StaleOpacity : 1);

        return (fiveHour ?? weekly) != null;
    }

    private void SetValuesOpacity(double fiveHour, double weekly)
    {
        FiveHourText.Opacity = fiveHour;
        FiveHourBar.Opacity = fiveHour;
        WeeklyText.Opacity = weekly;
        WeeklyBar.Opacity = weekly;
    }

    private void SetStatus(
        string text,
        System.Windows.Media.Brush background,
        System.Windows.Media.Brush dot,
        System.Windows.Media.Brush foreground)
    {
        StatusText.Text = text;
        StatusBadge.Background = background;
        StatusDot.Fill = dot;
        StatusText.Foreground = foreground;
    }

    private void UpdateQuotaAlert(UsageData data)
    {
        bool fiveEmpty = data.FiveHourRemaining == 0;
        bool weekEmpty = data.WeeklyRemaining == 0;
        bool fiveLow = data.FiveHourRemaining <= LowQuotaThreshold;
        bool weekLow = data.WeeklyRemaining <= LowQuotaThreshold;

        if (fiveEmpty || weekEmpty)
        {
            QuotaAlertBox.Background = EmptyAlertBg;
            QuotaAlertBox.BorderBrush = EmptyAlertBorder;
            QuotaAlertText.Foreground = EmptyAlertFg;
            QuotaAlertText.Text = BuildEmptyMessage(data, fiveEmpty, weekEmpty, fiveLow, weekLow);
            QuotaAlertBox.Visibility = System.Windows.Visibility.Visible;
            return;
        }

        if (fiveLow || weekLow)
        {
            QuotaAlertBox.Background = LowAlertBg;
            QuotaAlertBox.BorderBrush = LowAlertBorder;
            QuotaAlertText.Foreground = LowAlertFg;
            QuotaAlertText.Text = BuildLowMessage(data, fiveLow, weekLow);
            QuotaAlertBox.Visibility = System.Windows.Visibility.Visible;
            return;
        }

        QuotaAlertBox.Visibility = System.Windows.Visibility.Collapsed;
    }

    private static string BuildEmptyMessage(
        UsageData data,
        bool fiveEmpty,
        bool weekEmpty,
        bool fiveLow,
        bool weekLow)
    {
        if (fiveEmpty && weekEmpty)
        {
            string resetInfo = FormatBothEmptyCountdown(
                data.FiveHourReset,
                data.WeeklyReset);
            return $"โควตา 5 ชั่วโมง และ 7 วันหมดแล้ว — รอรีเซ็ต{resetInfo}";
        }

        if (fiveEmpty)
        {
            string resetInfo = FormatInlineCountdown(data.FiveHourReset);
            string extra = weekLow
                ? $" และโควตา 7 วันใกล้หมด (เหลือ {data.WeeklyRemaining}%)"
                : "";
            return $"โควตา 5 ชั่วโมงหมดแล้ว — รอรีเซ็ต{resetInfo}{extra}";
        }
        else
        {
            string resetInfo = FormatInlineCountdown(data.WeeklyReset);
            string extra = fiveLow
                ? $" และโควตา 5 ชั่วโมงใกล้หมด (เหลือ {data.FiveHourRemaining}%)"
                : "";
            return $"โควตา 7 วันหมดแล้ว — รอรีเซ็ต{resetInfo}{extra}";
        }
    }

    private static string BuildLowMessage(
        UsageData data,
        bool fiveLow,
        bool weekLow)
    {
        if (fiveLow && weekLow)
            return $"โควตาเหลือน้อยทั้งคู่ (5 ชม. เหลือ {data.FiveHourRemaining}%, 7 วัน เหลือ {data.WeeklyRemaining}%)";

        if (fiveLow)
            return $"โควตา 5 ชั่วโมงใกล้หมด (เหลือ {data.FiveHourRemaining}%)";

        return $"โควตา 7 วันใกล้หมด (เหลือ {data.WeeklyRemaining}%)";
    }

    private static void ShowWindow(
        System.Windows.Controls.TextBlock text,
        System.Windows.Controls.ProgressBar bar,
        System.Windows.Controls.TextBlock reset,
        System.Windows.Controls.TextBlock countdown,
        int remaining,
        DateTimeOffset? resetAt)
    {
        var color = UsageColors.For(remaining);

        text.Text = $"{remaining}%";
        text.Foreground = color;
        bar.Value = remaining;
        bar.Foreground = color;

        if (resetAt is { } at)
        {
            reset.Text = $"รีเซ็ต: {at.ToLocalTime():dd/MM/yyyy HH:mm}";
            UpdateCountdownText(countdown, at);
        }
        else
        {
            reset.Text = "ยังไม่มีเวลารีเซ็ต (ยังไม่มีการใช้งานในช่วงนี้)";
            countdown.Text = string.Empty;
        }
    }

    private static void ClearWindow(
        System.Windows.Controls.TextBlock text,
        System.Windows.Controls.ProgressBar bar,
        System.Windows.Controls.TextBlock reset,
        System.Windows.Controls.TextBlock countdown)
    {
        text.Text = "--%";
        text.Foreground = MutedFg;
        bar.Value = 0;
        reset.Text = "ไม่มีข้อมูลล่าสุด";
        countdown.Text = string.Empty;
    }

    private static void UpdateCountdownText(
        System.Windows.Controls.TextBlock target,
        DateTimeOffset? resetAt)
    {
        if (resetAt is not { } at)
        {
            target.Text = string.Empty;
            return;
        }

        TimeSpan remaining = at - DateTimeOffset.Now;

        if (remaining <= TimeSpan.Zero)
        {
            target.Text = "ถึงเวลารีเซ็ตแล้ว";
            target.Foreground = ConnectedFg;
            return;
        }

        target.Text = FormatCountdown(remaining);
        target.Foreground = CountdownFg;
    }

    private static string FormatInlineCountdown(DateTimeOffset? resetAt)
    {
        if (resetAt is not { } at)
            return string.Empty;

        TimeSpan remaining = at - DateTimeOffset.Now;
        if (remaining <= TimeSpan.Zero)
            return " (ถึงเวลารีเซ็ตแล้ว กด Refresh)";

        return $" ({FormatCountdown(remaining)})";
    }

    private static string FormatBothEmptyCountdown(
        DateTimeOffset? fiveHourReset,
        DateTimeOffset? weeklyReset)
    {
        string? fiveText = FormatShortReset(fiveHourReset);
        string? weekText = FormatShortReset(weeklyReset);

        if (fiveText != null && weekText != null)
            return $" (5 ชม.: {fiveText}, 7 วัน: {weekText})";

        if (fiveText != null)
            return $" (5 ชม.: {fiveText})";

        if (weekText != null)
            return $" (7 วัน: {weekText})";

        return "ก่อนใช้งานต่อ";
    }

    private static string? FormatShortReset(DateTimeOffset? resetAt)
    {
        if (resetAt is not { } at)
            return null;

        TimeSpan remaining = at - DateTimeOffset.Now;
        return remaining <= TimeSpan.Zero
            ? "ถึงเวลารีเซ็ตแล้ว"
            : FormatCountdown(remaining);
    }

    internal static string FormatCountdown(TimeSpan remaining)
    {
        if (remaining.TotalDays >= 1)
        {
            int days = (int)remaining.TotalDays;
            return remaining.Hours > 0
                ? $"อีก {days} วัน {remaining.Hours} ชม."
                : $"อีก {days} วัน";
        }

        if (remaining.TotalHours >= 1)
        {
            return remaining.Minutes > 0
                ? $"อีก {remaining.Hours} ชม. {remaining.Minutes} นาที"
                : $"อีก {remaining.Hours} ชม.";
        }

        if (remaining.TotalMinutes >= 1)
        {
            return $"อีก {remaining.Minutes} นาที {remaining.Seconds} วินาที";
        }

        int seconds = Math.Max(1, (int)Math.Ceiling(remaining.TotalSeconds));
        return $"อีก {seconds} วินาที";
    }

    private static System.Windows.Media.SolidColorBrush CreateBrush(byte r, byte g, byte b)
    {
        var brush = new System.Windows.Media.SolidColorBrush(
            System.Windows.Media.Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}

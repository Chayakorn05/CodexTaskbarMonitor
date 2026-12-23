using System;
using System.Text.Json.Serialization;

namespace CodexTaskbarMonitor.Models;

/// <summary>
/// ตัวเลขล่าสุดที่ดึงสำเร็จ ใช้แสดงแทน --% ตอนดึงข้อมูลสดไม่ได้
/// คืน null เมื่อรอบนั้นรีเซ็ตไปแล้ว เพราะตัวเลขเดิมไม่มีความหมายอีก
/// </summary>
public record LastUsage(UsageData Data, DateTimeOffset At)
{
    public int? FiveHourRemaining(DateTimeOffset now) =>
        IsCurrent(Data.FiveHourReset, TimeSpan.FromHours(5), now)
            ? Data.FiveHourRemaining
            : null;

    public int? WeeklyRemaining(DateTimeOffset now) =>
        IsCurrent(Data.WeeklyReset, TimeSpan.FromDays(7), now)
            ? Data.WeeklyRemaining
            : null;

    // ไม่มีเวลารีเซ็ต = ตอนนั้นยังไม่ได้เริ่มใช้ ให้ถือว่าใช้ได้ไม่เกินความยาวของรอบ
    private bool IsCurrent(
        DateTimeOffset? resetAt,
        TimeSpan windowLength,
        DateTimeOffset now) =>
        (resetAt ?? At + windowLength) > now;

    /// <summary>เวลาแบบสั้น: วันนี้แสดงเวลา วันอื่นแสดงวันที่ด้วย</summary>
    [JsonIgnore]
    public string AtText
    {
        get
        {
            var local = At.ToLocalTime();
            return local.Date == DateTime.Today
                ? $"{local:HH:mm}"
                : $"{local:dd/MM HH:mm}";
        }
    }
}

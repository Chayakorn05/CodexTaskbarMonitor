using System;

namespace CodexTaskbarMonitor.Models;

/// <summary>
/// ผลการดึงข้อมูลล่าสุดของ provider หนึ่งตัว (สำเร็จ = Data, ล้มเหลว = Error)
/// LastKnown มีเฉพาะตอนล้มเหลว เป็นตัวเลขเก่าไว้แสดงเท่านั้น ห้ามใช้แจ้งเตือนหรือถือว่าเชื่อมต่ออยู่
/// </summary>
public record ProviderSnapshot(
    UsageData? Data,
    string? Error,
    DateTime UpdatedAt,
    LastUsage? LastKnown = null
);

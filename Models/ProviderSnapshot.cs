using System;

namespace CodexTaskbarMonitor.Models;

/// <summary>ผลการดึงข้อมูลล่าสุดของ provider หนึ่งตัว (สำเร็จ = Data, ล้มเหลว = Error)</summary>
public record ProviderSnapshot(
    UsageData? Data,
    string? Error,
    DateTime UpdatedAt
);

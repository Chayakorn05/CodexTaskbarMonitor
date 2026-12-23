using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using CodexTaskbarMonitor.Models;

namespace CodexTaskbarMonitor.Services;

/// <summary>
/// เก็บตัวเลขล่าสุดของแต่ละ provider ไว้ที่
/// %LOCALAPPDATA%\CodexTaskbarMonitor\last-usage.json เพื่อให้ยังเห็นหลังเปิดโปรแกรมใหม่
/// เก็บเฉพาะเปอร์เซ็นต์กับเวลา ไม่มี token หรือข้อมูลบัญชี
/// </summary>
public static class LastUsageStore
{
    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "CodexTaskbarMonitor",
        "last-usage.json");

    public static Dictionary<string, LastUsage> Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var loaded = JsonSerializer.Deserialize<Dictionary<string, LastUsage>>(
                    File.ReadAllText(FilePath));

                if (loaded != null)
                    return loaded
                        .Where(x => IsValid(x.Value))
                        .ToDictionary(x => x.Key, x => x.Value);
            }
        }
        catch
        {
            // ไฟล์เสียหรืออ่านไม่ได้ -> เริ่มใหม่ รอบถัดไปที่ดึงสำเร็จจะเขียนทับให้
        }

        return new Dictionary<string, LastUsage>();
    }

    public static void Save(IReadOnlyDictionary<string, LastUsage> usages)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);

            // เขียนไฟล์ชั่วคราวก่อน กันไฟล์เสียถ้าเครื่องดับกลางคัน
            string temp = FilePath + ".tmp";

            File.WriteAllText(
                temp,
                JsonSerializer.Serialize(
                    usages,
                    new JsonSerializerOptions { WriteIndented = true }));

            File.Move(temp, FilePath, overwrite: true);
        }
        catch
        {
            // บันทึกไม่ได้ไม่ควรทำให้การแสดงผลสดพัง
        }
    }

    private static bool IsValid(LastUsage? usage) =>
        usage?.Data is
        {
            FiveHourRemaining: >= 0 and <= 100,
            WeeklyRemaining: >= 0 and <= 100
        };
}

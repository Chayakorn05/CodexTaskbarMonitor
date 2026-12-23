using System;
using System.IO;
using Microsoft.Win32;

namespace CodexTaskbarMonitor.Services;

/// <summary>
/// จัดการการเปิดโปรแกรมอัตโนมัติพร้อม Windows ด้วย shortcut ในโฟลเดอร์ Startup ของผู้ใช้
/// (%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup) ไม่ต้องใช้สิทธิ์ Admin
///
/// เดิมใช้ค่าใน HKCU\Software\Microsoft\Windows\CurrentVersion\Run เปลี่ยนมาใช้ shortcut เพราะ
/// shortcut ใน Startup เคยเปิดโปรแกรมตอนบูตบนเครื่องผู้ใช้ได้จริง และผู้ใช้เห็น/ลบเองได้ง่าย
/// ทุกครั้งที่ตั้งค่าจะลบค่าเก่าใน Run ที่เวอร์ชันก่อนเขียนไว้ เพื่อไม่ให้มีสองทางเปิดซ้ำ
/// </summary>
public static class StartupService
{
    private const string ShortcutName = "Codex Taskbar Monitor.lnk";

    private const string LegacyRunKeyPath =
        @"Software\Microsoft\Windows\CurrentVersion\Run";

    private const string LegacyRunValueName = "CodexTaskbarMonitor";

    // Task Manager > Startup apps เก็บสถานะเปิด/ปิดของแต่ละ shortcut ไว้ที่นี่
    private const string ApprovedKeyPath =
        @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder";

    private static string ShortcutPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.Startup),
        ShortcutName);

    public static bool IsEnabled()
    {
        try
        {
            return File.Exists(ShortcutPath) && !IsDisabledInTaskManager();
        }
        catch
        {
            return false;
        }
    }

    public static bool SetEnabled(bool enabled, out string? error)
    {
        error = null;

        try
        {
            if (enabled)
            {
                string? exePath = ResolveExecutablePath();

                if (string.IsNullOrWhiteSpace(exePath))
                {
                    error = "ไม่พบตำแหน่งไฟล์โปรแกรมสำหรับตั้งค่าเปิดพร้อม Windows";
                    return false;
                }

                CreateShortcut(ShortcutPath, exePath);

                // ถ้าเคยปิดไว้ใน Task Manager ให้กลับมาเปิด
                ClearTaskManagerState();
            }
            else if (File.Exists(ShortcutPath))
            {
                File.Delete(ShortcutPath);
            }

            RemoveLegacyRunValue();
            return true;
        }
        catch (Exception ex)
        {
            error = $"ตั้งค่าเปิดพร้อม Windows ไม่สำเร็จ: {ex.Message}";
            return false;
        }
    }

    private static void CreateShortcut(string shortcutPath, string exePath)
    {
        Type shellType = Type.GetTypeFromProgID("WScript.Shell")
            ?? throw new InvalidOperationException("Windows ไม่มี WScript.Shell สำหรับสร้าง shortcut");

        dynamic shell = Activator.CreateInstance(shellType)!;
        dynamic shortcut = shell.CreateShortcut(shortcutPath);

        shortcut.TargetPath = exePath;
        shortcut.WorkingDirectory = Path.GetDirectoryName(exePath);
        shortcut.IconLocation = exePath + ",0";
        shortcut.Description = "Codex Taskbar Monitor";
        shortcut.Save();
    }

    private static bool IsDisabledInTaskManager()
    {
        using var key = Registry.CurrentUser.OpenSubKey(ApprovedKeyPath, writable: false);

        // ไบต์แรกเป็นเลขคี่ (เช่น 03) = ผู้ใช้ปิดไว้, เลขคู่ (02) หรือไม่มีค่า = เปิด
        return key?.GetValue(ShortcutName) is byte[] { Length: > 0 } state &&
               (state[0] & 1) == 1;
    }

    private static void ClearTaskManagerState()
    {
        using var key = Registry.CurrentUser.OpenSubKey(ApprovedKeyPath, writable: true);
        key?.DeleteValue(ShortcutName, throwOnMissingValue: false);
    }

    private static void RemoveLegacyRunValue()
    {
        using var key = Registry.CurrentUser.OpenSubKey(LegacyRunKeyPath, writable: true);
        key?.DeleteValue(LegacyRunValueName, throwOnMissingValue: false);
    }

    private static string? ResolveExecutablePath()
    {
        string? processPath = Environment.ProcessPath;

        if (!string.IsNullOrWhiteSpace(processPath) &&
            File.Exists(processPath))
            return processPath;

        string fallback = Path.Combine(
            AppContext.BaseDirectory,
            "CodexTaskbarMonitor.exe");

        return File.Exists(fallback) ? fallback : null;
    }
}

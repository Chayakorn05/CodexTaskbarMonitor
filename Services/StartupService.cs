using System;
using System.IO;
using Microsoft.Win32;

namespace CodexTaskbarMonitor.Services;

/// <summary>
/// จัดการการเปิดโปรแกรมอัตโนมัติพร้อม Windows ผ่าน Registry ของผู้ใช้ปัจจุบัน
/// (HKCU\Software\Microsoft\Windows\CurrentVersion\Run) ไม่ต้องใช้สิทธิ์ Admin
/// </summary>
public static class StartupService
{
    private const string RunKeyPath =
        @"Software\Microsoft\Windows\CurrentVersion\Run";

    private const string ValueName = "CodexTaskbarMonitor";

    public static bool IsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                RunKeyPath,
                writable: false);

            return key?.GetValue(ValueName) is string value &&
                   !string.IsNullOrWhiteSpace(value);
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
            using var key = Registry.CurrentUser.OpenSubKey(
                RunKeyPath,
                writable: true)
                ?? Registry.CurrentUser.CreateSubKey(RunKeyPath);

            if (key == null)
            {
                error = "ไม่สามารถเปิด Registry สำหรับการเปิดพร้อม Windows ได้";
                return false;
            }

            if (enabled)
            {
                string? exePath = ResolveExecutablePath();

                if (string.IsNullOrWhiteSpace(exePath))
                {
                    error = "ไม่พบตำแหน่งไฟล์โปรแกรมสำหรับตั้งค่าเปิดพร้อม Windows";
                    return false;
                }

                key.SetValue(ValueName, $"\"{exePath}\"");
            }
            else
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
            }

            return true;
        }
        catch (Exception ex)
        {
            error = $"ตั้งค่าเปิดพร้อม Windows ไม่สำเร็จ: {ex.Message}";
            return false;
        }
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

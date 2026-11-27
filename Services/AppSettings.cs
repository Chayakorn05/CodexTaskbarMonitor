using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CodexTaskbarMonitor.Services;

/// <summary>
/// ค่าตั้งค่าที่บันทึกไว้ที่ %LOCALAPPDATA%\CodexTaskbarMonitor\settings.json
/// </summary>
public class AppSettings
{
    public const double MinWidgetOpacity = 0.3;
    public const double MaxWidgetOpacity = 1.0;

    public static readonly int[] AllowedRefreshIntervals = { 1, 2, 5, 10 };

    public bool ShowCodex { get; set; } = true;
    public bool ShowClaude { get; set; } = true;
    public bool ShowAntigravity { get; set; } = false;
    public int RefreshIntervalMinutes { get; set; } = 5;
    public double WidgetOpacity { get; set; } = 1.0;
    public bool StartWithWindows { get; set; } = false;
    public bool NotifyBelowTenPercent { get; set; } = true;

    [JsonIgnore]
    public int EnabledCount =>
        (ShowCodex ? 1 : 0) +
        (ShowClaude ? 1 : 0) +
        (ShowAntigravity ? 1 : 0);

    public static int NormalizeRefreshInterval(int minutes) =>
        Array.IndexOf(AllowedRefreshIntervals, minutes) >= 0 ? minutes : 5;

    public static double NormalizeWidgetOpacity(double opacity) =>
        double.IsNaN(opacity) || double.IsInfinity(opacity)
            ? 1.0
            : Math.Round(Math.Clamp(opacity, MinWidgetOpacity, MaxWidgetOpacity), 2);

    public bool IsEnabled(string providerId) => providerId switch
    {
        ProviderIds.Codex => ShowCodex,
        ProviderIds.Claude => ShowClaude,
        ProviderIds.Antigravity => ShowAntigravity,
        _ => false
    };

    public void SetEnabled(string providerId, bool enabled)
    {
        switch (providerId)
        {
            case ProviderIds.Codex: ShowCodex = enabled; break;
            case ProviderIds.Claude: ShowClaude = enabled; break;
            case ProviderIds.Antigravity: ShowAntigravity = enabled; break;
        }
    }

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "CodexTaskbarMonitor",
        "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var loaded = JsonSerializer.Deserialize<AppSettings>(
                    File.ReadAllText(FilePath));

                if (loaded != null)
                {
                    // กันกรณีแก้ไฟล์เองแล้วปิดทั้งสองตัว หรือใส่ค่านอกช่วง
                    if (loaded.EnabledCount == 0)
                        loaded.ShowCodex = true;

                    loaded.RefreshIntervalMinutes =
                        NormalizeRefreshInterval(loaded.RefreshIntervalMinutes);

                    loaded.WidgetOpacity =
                        NormalizeWidgetOpacity(loaded.WidgetOpacity);

                    return loaded;
                }
            }
        }
        catch
        {
            // ไฟล์เสียหรืออ่านไม่ได้ -> ใช้ค่าเริ่มต้น
        }

        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);

            File.WriteAllText(
                FilePath,
                JsonSerializer.Serialize(
                    this,
                    new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
            // บันทึกไม่ได้ไม่ควรทำให้โปรแกรมล้ม
        }
    }
}

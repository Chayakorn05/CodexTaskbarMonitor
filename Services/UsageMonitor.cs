using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CodexTaskbarMonitor.Models;

namespace CodexTaskbarMonitor.Services;

/// <summary>
/// ศูนย์กลางข้อมูล: ถือ provider ทั้งหมด, ค่าตั้งค่า และผลล่าสุดของแต่ละตัว
/// ทั้ง Widget, Dashboard และเมนูอ่านจากที่นี่ที่เดียว
/// (ต้องเรียกจาก UI thread เท่านั้น)
/// </summary>
public sealed class UsageMonitor
{
    private readonly Dictionary<string, ProviderSnapshot> _snapshots = new();
    private readonly Dictionary<string, LastUsage> _lastUsages = LastUsageStore.Load();
    private bool _refreshQueued;

    public UsageMonitor()
    {
        Settings = AppSettings.Load();
        Settings.StartWithWindows = StartupService.IsEnabled();

        Providers = new IUsageProvider[]
        {
            new CodexUsageService(),
            new ClaudeUsageService(),
            new AntigravityUsageService()
        };
    }

    public AppSettings Settings { get; }
    public IReadOnlyList<IUsageProvider> Providers { get; }
    public bool IsRefreshing { get; private set; }

    /// <summary>เกิดเมื่อข้อมูล สถานะการ refresh หรือการตั้งค่าเปลี่ยน</summary>
    public event Action? Changed;

    public bool IsEnabled(string providerId) =>
        Settings.IsEnabled(providerId);

    public ProviderSnapshot? GetSnapshot(string providerId) =>
        _snapshots.GetValueOrDefault(providerId);

    /// <summary>
    /// เปิด/ปิด provider คืน false ถ้าไม่อนุญาต (ต้องเหลืออย่างน้อย 1 ตัว)
    /// </summary>
    public bool SetEnabled(string providerId, bool enabled)
    {
        bool current = Settings.IsEnabled(providerId);

        if (current == enabled)
            return true;

        if (!enabled && Settings.EnabledCount <= 1)
            return false;

        Settings.SetEnabled(providerId, enabled);
        Settings.Save();
        Changed?.Invoke();

        if (enabled)
        {
            if (IsRefreshing)
                _refreshQueued = true;
            else
                _ = RefreshAsync();
        }

        return true;
    }

    public void SetRefreshInterval(int minutes)
    {
        int normalized = AppSettings.NormalizeRefreshInterval(minutes);

        if (Settings.RefreshIntervalMinutes == normalized)
            return;

        Settings.RefreshIntervalMinutes = normalized;
        Settings.Save();
        Changed?.Invoke();
    }

    public void SetWidgetOpacity(double opacity, bool save = true)
    {
        double normalized = AppSettings.NormalizeWidgetOpacity(opacity);
        bool changed = Math.Abs(Settings.WidgetOpacity - normalized) >= 0.005;

        Settings.WidgetOpacity = normalized;

        if (save)
            Settings.Save();

        if (changed)
            Changed?.Invoke();
    }

    public void SetNotifyBelowTenPercent(bool enabled)
    {
        if (Settings.NotifyBelowTenPercent == enabled)
            return;

        Settings.NotifyBelowTenPercent = enabled;
        Settings.Save();
        Changed?.Invoke();
    }

    public bool SetStartWithWindows(bool enabled, out string? error)
    {
        if (!StartupService.SetEnabled(enabled, out error))
        {
            Settings.StartWithWindows = StartupService.IsEnabled();
            Changed?.Invoke();
            return false;
        }

        Settings.StartWithWindows = enabled;
        Settings.Save();
        Changed?.Invoke();
        return true;
    }

    public async Task RefreshAsync()
    {
        if (IsRefreshing)
            return;

        IsRefreshing = true;

        try
        {
            do
            {
                _refreshQueued = false;
                Changed?.Invoke();

                var active = Providers
                    .Where(p => Settings.IsEnabled(p.Id))
                    .ToList();

                await Task.WhenAll(active.Select(RefreshOneAsync));
            }
            while (_refreshQueued);
        }
        finally
        {
            IsRefreshing = false;
            Changed?.Invoke();
        }
    }

    private async Task RefreshOneAsync(IUsageProvider provider)
    {
        try
        {
            var data = await provider.GetUsageAsync();
            _snapshots[provider.Id] =
                new ProviderSnapshot(data, null, DateTime.Now);

            _lastUsages[provider.Id] = new LastUsage(data, DateTimeOffset.Now);
            LastUsageStore.Save(_lastUsages);
        }
        catch (Exception ex)
        {
            _snapshots[provider.Id] =
                new ProviderSnapshot(
                    null,
                    ex.Message,
                    DateTime.Now,
                    _lastUsages.GetValueOrDefault(provider.Id));
        }
    }
}

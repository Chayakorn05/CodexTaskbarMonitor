using System.Threading.Tasks;
using CodexTaskbarMonitor.Models;

namespace CodexTaskbarMonitor.Services;

public static class ProviderIds
{
    public const string Codex = "codex";
    public const string Claude = "claude";
    public const string Antigravity = "antigravity";
}

public interface IUsageProvider
{
    string Id { get; }
    string DisplayName { get; }
    Task<UsageData> GetUsageAsync();
}

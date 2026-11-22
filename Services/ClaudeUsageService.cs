using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading.Tasks;
using CodexTaskbarMonitor.Models;

namespace CodexTaskbarMonitor.Services;

/// <summary>
/// ดึงโควตา Claude (5 ชั่วโมง / 7 วัน) โดยอ่าน OAuth token ที่ Claude Code เก็บไว้
/// ที่ %USERPROFILE%\.claude\.credentials.json (หรือ $CLAUDE_CONFIG_DIR)
/// แล้วเรียก endpoint /api/oauth/usage
///
/// หมายเหตุ: endpoint นี้ไม่ได้เป็น API ทางการ อาจเปลี่ยนได้โดยไม่แจ้งล่วงหน้า
/// โปรแกรมนี้อ่าน token อย่างเดียว ไม่เคยรีเฟรชหรือเขียนทับไฟล์ของ Claude Code
/// </summary>
public class ClaudeUsageService : IUsageProvider
{
    private const string UsageUrl = "https://api.anthropic.com/api/oauth/usage";

    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(20)
    };

    public string Id => ProviderIds.Claude;
    public string DisplayName => "Claude";

    public async Task<UsageData> GetUsageAsync()
    {
        string token = await ReadAccessTokenAsync();

        using var request = new HttpRequestMessage(HttpMethod.Get, UsageUrl);
        request.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Add("anthropic-beta", "oauth-2025-04-20");
        request.Headers.UserAgent.ParseAdd("CodexTaskbarMonitor/1.0.0");

        using var response = await Http.SendAsync(request);

        if (response.StatusCode == HttpStatusCode.Unauthorized)
            throw new Exception(TokenExpiredMessage);

        if (response.StatusCode == HttpStatusCode.TooManyRequests)
            throw new Exception(
                "Claude จำกัดจำนวนการเรียก (429) — รอสักครู่แล้วลอง Refresh ใหม่");

        if (!response.IsSuccessStatusCode)
            throw new Exception(
                $"Claude usage API ตอบกลับ HTTP {(int)response.StatusCode}");

        string body = await response.Content.ReadAsStringAsync();

        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;

        var (fiveHour, fiveHourReset) = ParseWindow(root, "five_hour");
        var (weekly, weeklyReset) = ParseWindow(root, "seven_day");

        return new UsageData(fiveHour, weekly, fiveHourReset, weeklyReset);
    }

    private const string TokenExpiredMessage =
        "Claude token หมดอายุ — รัน claude -p \"hi\" ใน Terminal แยก " +
        "แล้วกด Refresh อีกครั้ง";

    private static (int Remaining, DateTimeOffset? ResetAt) ParseWindow(
        JsonElement root,
        string name)
    {
        // window เป็น null = ยังไม่มีการใช้งานในช่วงนั้น -> ถือว่าเหลือ 100%
        if (!root.TryGetProperty(name, out var window)
            || window.ValueKind != JsonValueKind.Object)
            return (100, null);

        double used = 0;
        if (window.TryGetProperty("utilization", out var utilization)
            && utilization.ValueKind == JsonValueKind.Number)
            used = utilization.GetDouble();

        int remaining = Math.Clamp(100 - (int)Math.Round(used), 0, 100);

        DateTimeOffset? resetAt = null;
        if (window.TryGetProperty("resets_at", out var resets)
            && resets.ValueKind == JsonValueKind.String
            && DateTimeOffset.TryParse(
                resets.GetString(),
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal,
                out var parsed))
            resetAt = parsed;

        return (remaining, resetAt);
    }

    private static async Task<string> ReadAccessTokenAsync()
    {
        string? custom =
            Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR");

        string directory = !string.IsNullOrWhiteSpace(custom)
            ? custom
            : Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.UserProfile),
                ".claude");

        string path = Path.Combine(directory, ".credentials.json");

        if (!File.Exists(path))
            throw new Exception(
                "ไม่พบไฟล์ login ของ Claude Code — ติดตั้ง Claude Code " +
                "แล้ว login ด้วยบัญชี Pro/Max ก่อน");

        string json;

        // เปิดแบบแชร์ เพื่อไม่ชนกับ Claude Code ที่อาจกำลังเขียนไฟล์
        using (var stream = new FileStream(
                   path,
                   FileMode.Open,
                   FileAccess.Read,
                   FileShare.ReadWrite | FileShare.Delete))
        using (var reader = new StreamReader(stream))
        {
            json = await reader.ReadToEndAsync();
        }

        using var document = JsonDocument.Parse(json);

        if (!document.RootElement.TryGetProperty("claudeAiOauth", out var oauth)
            || !oauth.TryGetProperty("accessToken", out var tokenElement)
            || string.IsNullOrWhiteSpace(tokenElement.GetString()))
            throw new Exception(
                "ไฟล์ login ของ Claude Code ไม่มี OAuth token — " +
                "ลอง login ใหม่ด้วยบัญชี Pro/Max");

        if (oauth.TryGetProperty("expiresAt", out var expires)
            && expires.ValueKind == JsonValueKind.Number
            && expires.TryGetInt64(out long expiresMs)
            && DateTimeOffset.FromUnixTimeMilliseconds(expiresMs)
                <= DateTimeOffset.UtcNow)
            throw new Exception(TokenExpiredMessage);

        return tokenElement.GetString()!;
    }
}

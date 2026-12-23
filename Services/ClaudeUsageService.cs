using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CodexTaskbarMonitor.Models;

namespace CodexTaskbarMonitor.Services;

/// <summary>
/// ดึงโควตา Claude (5 ชั่วโมง / 7 วัน) โดยอ่าน OAuth token ที่ Claude Code เก็บไว้
/// ที่ %USERPROFILE%\.claude\.credentials.json (หรือ $CLAUDE_CONFIG_DIR)
/// แล้วเรียก endpoint /api/oauth/usage
///
/// หมายเหตุ: endpoint นี้ไม่ได้เป็น API ทางการ อาจเปลี่ยนได้โดยไม่แจ้งล่วงหน้า
/// โปรแกรมนี้อ่าน token อย่างเดียว ไม่เคยเขียนทับไฟล์ .credentials.json เอง
/// เมื่อ token หมดอายุจะเรียก Claude Code CLI ให้เป็นผู้รีเฟรช token แทนอัตโนมัติ
/// (จำกัดความถี่ไม่เกิน 1 ครั้งต่อ 15 นาที เพื่อกันการเรียกวนซ้ำกรณีล้มเหลว)
/// </summary>
public class ClaudeUsageService : IUsageProvider
{
    private const string UsageUrl = "https://api.anthropic.com/api/oauth/usage";

    private static readonly TimeSpan AutoRefreshCooldown = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan CliRefreshTimeout = TimeSpan.FromSeconds(45);

    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(20)
    };

    private DateTimeOffset _lastAutoRefreshAttempt = DateTimeOffset.MinValue;

    public string Id => ProviderIds.Claude;
    public string DisplayName => "Claude";

    public async Task<UsageData> GetUsageAsync()
    {
        try
        {
            string token = await ReadAccessTokenAsync();
            return await FetchUsageAsync(token);
        }
        catch (TokenExpiredException)
        {
            if (!CanAttemptAutoRefresh())
                throw new Exception(TokenExpiredMessage);

            await TryAutoRefreshTokenAsync();

            try
            {
                string freshToken = await ReadAccessTokenAsync();
                return await FetchUsageAsync(freshToken);
            }
            catch (TokenExpiredException)
            {
                throw new Exception(AutoRefreshFailedMessage);
            }
        }
    }

    private async Task<UsageData> FetchUsageAsync(string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, UsageUrl);
        request.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Add("anthropic-beta", "oauth-2025-04-20");
        request.Headers.UserAgent.ParseAdd("CodexTaskbarMonitor/1.1.1");

        using var response = await Http.SendAsync(request);

        if (response.StatusCode == HttpStatusCode.Unauthorized)
            throw new TokenExpiredException();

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

    private bool CanAttemptAutoRefresh() =>
        DateTimeOffset.UtcNow - _lastAutoRefreshAttempt >= AutoRefreshCooldown;

    private async Task TryAutoRefreshTokenAsync()
    {
        _lastAutoRefreshAttempt = DateTimeOffset.UtcNow;

        string claudePath = FindClaude() ?? throw new Exception(TokenExpiredMessage);

        string workDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "CodexTaskbarMonitor");
        Directory.CreateDirectory(workDir);

        var startInfo = CreateCliStartInfo(claudePath, workDir);

        using var process = new Process { StartInfo = startInfo };
        using var timeout = new CancellationTokenSource(CliRefreshTimeout);

        try
        {
            process.Start();

            // อ่านทิ้งเพื่อไม่ให้ buffer เต็ม และไม่บันทึก/แสดงผลลัพธ์ใดๆ
            Task<string> stdout = process.StandardOutput.ReadToEndAsync(timeout.Token);
            Task<string> stderr = process.StandardError.ReadToEndAsync(timeout.Token);

            await process.WaitForExitAsync(timeout.Token);
            await Task.WhenAll(stdout, stderr);

            if (process.ExitCode != 0)
                throw new Exception(AutoRefreshFailedMessage);
        }
        catch (OperationCanceledException)
        {
            throw new Exception(
                "รีเฟรช Claude token อัตโนมัติใช้เวลานานเกินไป — " +
                "ลองรัน claude -p \"hi\" ใน Terminal แยกแล้วกด Refresh");
        }
        finally
        {
            try
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException) { }
        }
    }

    private static ProcessStartInfo CreateCliStartInfo(string claudePath, string workDir)
    {
        var startInfo = new ProcessStartInfo
        {
            WorkingDirectory = workDir,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        string[] cliArgs =
        {
            "--safe-mode",
            "--no-session-persistence",
            "--effort", "low",
            "-p", "hi"
        };

        if (claudePath.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase) ||
            claudePath.EndsWith(".bat", StringComparison.OrdinalIgnoreCase))
        {
            startInfo.FileName = "cmd.exe";
            startInfo.ArgumentList.Add("/d");
            startInfo.ArgumentList.Add("/c");
            startInfo.ArgumentList.Add(claudePath);
        }
        else
        {
            startInfo.FileName = claudePath;
        }

        foreach (string arg in cliArgs)
            startInfo.ArgumentList.Add(arg);

        return startInfo;
    }

    internal static string? FindClaude()
    {
        string? custom = Environment.GetEnvironmentVariable("CLAUDE_CLI_PATH");
        if (!string.IsNullOrWhiteSpace(custom) && File.Exists(custom))
            return custom;

        string[] executableNames = { "claude.exe", "claude.cmd" };

        foreach (string dir in (Environment.GetEnvironmentVariable("PATH") ?? "")
                     .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (string exeName in executableNames)
            {
                try
                {
                    string candidate = Path.Combine(dir.Trim(), exeName);
                    if (File.Exists(candidate))
                        return candidate;
                }
                catch (ArgumentException)
                {
                    // PATH มีรายการที่เป็น path ไม่ถูกต้อง ข้ามไป
                }
            }
        }

        string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        foreach (string candidate in new[]
                 {
                     Path.Combine(userProfile, ".local", "bin", "claude.exe"),
                     Path.Combine(appData, "npm", "claude.cmd"),
                     Path.Combine(localAppData, "Programs", "claude", "claude.exe"),
                     Path.Combine(localAppData, "Microsoft", "WinGet", "Links", "claude.exe")
                 })
        {
            if (File.Exists(candidate))
                return candidate;
        }

        return null;
    }

    private const string TokenExpiredMessage =
        "Claude token หมดอายุ — รัน claude -p \"hi\" ใน Terminal แยก " +
        "แล้วกด Refresh อีกครั้ง";

    private const string AutoRefreshFailedMessage =
        "รีเฟรช Claude token อัตโนมัติไม่สำเร็จ — ลองรัน claude -p \"hi\" ใน Terminal แยก " +
        "ถ้ายังไม่ได้ ให้รัน claude แล้วพิมพ์ /login จากนั้นกด Refresh";

    private const string LoginExpiredMessage =
        "login ของ Claude Code หมดอายุ — เปิด Terminal รัน claude แล้วพิมพ์ /login " +
        "จากนั้นกด Refresh";

    private const string NotLoggedInMessage =
        "ยังไม่ได้ login Claude Code — เปิด Terminal รัน claude แล้วพิมพ์ /login " +
        "ด้วยบัญชี Pro/Max จากนั้นกด Refresh";

    private sealed class TokenExpiredException : Exception { }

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
        {
            // Claude Code ล้าง token เองเมื่อ login หมดอายุ และบันทึกเหตุผลไว้ใน loginEnded
            // (เช่น "time_limit") กรณีนี้ต่ออายุอัตโนมัติไม่ได้ ต้อง login ใหม่ผ่านเบราว์เซอร์
            bool loginEnded = oauth.ValueKind == JsonValueKind.Object
                && oauth.TryGetProperty("loginEnded", out var ended)
                && ended.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(ended.GetString());

            throw new Exception(loginEnded ? LoginExpiredMessage : NotLoggedInMessage);
        }

        if (oauth.TryGetProperty("expiresAt", out var expires)
            && expires.ValueKind == JsonValueKind.Number
            && expires.TryGetInt64(out long expiresMs)
            && DateTimeOffset.FromUnixTimeMilliseconds(expiresMs)
                <= DateTimeOffset.UtcNow)
            throw new TokenExpiredException();

        return tokenElement.GetString()!;
    }
}

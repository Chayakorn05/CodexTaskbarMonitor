using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CodexTaskbarMonitor.Models;

namespace CodexTaskbarMonitor.Services;

/// <summary>
/// ดึงโควตา Antigravity กลุ่ม Gemini Models ด้วย Antigravity CLI:
///   agy -p "/usage" --output-format json
/// คำสั่ง /usage ทำงานในเครื่อง ไม่ส่งข้อความให้โมเดล จึงไม่กินโควตา
/// (ทดสอบ 2026-11-27 กับ agy 1.5.18: num_turns = 0, total_tokens = 0)
///
/// ถ้าผลลัพธ์บอกว่ามีการคุยกับโมเดลหรือใช้ token จะหยุดเรียกจนกว่าจะเปิดโปรแกรมใหม่
/// เพื่อไม่ให้ widget ไปกินโควตาของผู้ใช้ทุกรอบ Refresh
/// </summary>
public class AntigravityUsageService : IUsageProvider
{
    private const string GroupKeyword = "Gemini";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(45);

    private string? _stoppedReason;

    public string Id => ProviderIds.Antigravity;
    public string DisplayName => "Antigravity";

    public async Task<UsageData> GetUsageAsync()
    {
        if (_stoppedReason != null)
            throw new Exception(_stoppedReason);

        string agyPath = FindAgy() ?? throw new Exception(
            "ไม่พบ Antigravity CLI (agy) — ติดตั้งด้วย " +
            "winget install --id Google.AntigravityCLI แล้วกด Refresh");

        string output = await RunUsageAsync(agyPath);

        using var document = ParseJson(output);
        var root = document.RootElement;

        if (UsedModel(root))
        {
            _stoppedReason =
                "Antigravity CLI ตอบคำสั่ง /usage ด้วยการเรียกโมเดล (กินโควตา) — " +
                "หยุดดึงข้อมูล Antigravity จนกว่าจะเปิดโปรแกรมใหม่";
            throw new Exception(_stoppedReason);
        }

        if (!root.TryGetProperty("command", out var command) ||
            !command.TryGetProperty("data", out var data) ||
            !data.TryGetProperty("groups", out var groups) ||
            groups.ValueKind != JsonValueKind.Array)
        {
            throw new Exception(
                "Antigravity CLI ไม่ได้ส่งข้อมูลโควตากลับมา — ลองเปิด agy ใน Terminal " +
                "เพื่อเช็กว่ายัง login อยู่ แล้วกด Refresh");
        }

        foreach (var group in groups.EnumerateArray())
        {
            string name = group.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";

            if (!name.Contains(GroupKeyword, StringComparison.OrdinalIgnoreCase))
                continue;

            var (fiveHour, fiveHourReset) = ReadBucket(group, "5h");
            var (weekly, weeklyReset) = ReadBucket(group, "weekly");

            return new UsageData(fiveHour, weekly, fiveHourReset, weeklyReset);
        }

        throw new Exception("ไม่พบโควตากลุ่ม Gemini Models ในผลลัพธ์ของ Antigravity CLI");
    }

    private static string? FindAgy()
    {
        string? custom = Environment.GetEnvironmentVariable("ANTIGRAVITY_CLI_PATH");
        if (!string.IsNullOrWhiteSpace(custom) && File.Exists(custom))
            return custom;

        foreach (string dir in (Environment.GetEnvironmentVariable("PATH") ?? "")
                     .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                string candidate = Path.Combine(dir.Trim(), "agy.exe");
                if (File.Exists(candidate))
                    return candidate;
            }
            catch (ArgumentException)
            {
                // PATH มีรายการที่เป็น path ไม่ถูกต้อง ข้ามไป
            }
        }

        // PATH ของโปรแกรมที่เปิดก่อนติดตั้ง agy จะยังไม่มีโฟลเดอร์ใหม่ จึงเช็กตำแหน่งที่รู้จักด้วย
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        foreach (string candidate in new[]
                 {
                     Path.Combine(local, "Microsoft", "WinGet", "Links", "agy.exe"),
                     Path.Combine(local, "agy", "bin", "agy.exe")
                 })
        {
            if (File.Exists(candidate))
                return candidate;
        }

        return null;
    }

    private static async Task<string> RunUsageAsync(string agyPath)
    {
        // ให้ agy ทำงานในโฟลเดอร์ของโปรแกรมนี้ ไม่ใช่โฟลเดอร์งานของผู้ใช้
        string workDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "CodexTaskbarMonitor");
        Directory.CreateDirectory(workDir);

        var startInfo = new ProcessStartInfo
        {
            FileName = agyPath,
            WorkingDirectory = workDir,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        foreach (string arg in new[]
                 {
                     "-p", "/usage",
                     "--output-format", "json",
                     "--print-timeout", "40s"
                 })
            startInfo.ArgumentList.Add(arg);

        // ปิดการเช็กอัปเดตเฉพาะตอนที่ widget เรียก: agy จะเปิดโปรแกรมอัปเดตแยกพร้อมหน้าต่าง
        // console ของตัวเองทุก 15 นาที ทำให้มีหน้าต่าง Terminal แว็บขึ้นมา (ต้องเป็นค่า "true", "1" ใช้ไม่ได้)
        startInfo.Environment["AGY_CLI_DISABLE_AUTO_UPDATE"] = "true";

        using var process = new Process { StartInfo = startInfo };
        using var timeout = new CancellationTokenSource(Timeout);

        try
        {
            process.Start();

            Task<string> stdout = process.StandardOutput.ReadToEndAsync(timeout.Token);
            Task<string> stderr = process.StandardError.ReadToEndAsync(timeout.Token);

            await process.WaitForExitAsync(timeout.Token);

            string output = await stdout;

            if (string.IsNullOrWhiteSpace(output))
            {
                string error = (await stderr).Trim();
                throw new Exception(
                    "Antigravity CLI ไม่ตอบกลับ" +
                    (error.Length > 0 ? $": {Shorten(error)}" : ""));
            }

            return output;
        }
        catch (OperationCanceledException)
        {
            throw new Exception("Antigravity CLI ใช้เวลานานเกินไป — กด Refresh อีกครั้ง");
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

    private static JsonDocument ParseJson(string output)
    {
        try
        {
            return JsonDocument.Parse(output);
        }
        catch (JsonException)
        {
            throw new Exception($"อ่านผลลัพธ์ของ Antigravity CLI ไม่ได้: {Shorten(output.Trim())}");
        }
    }

    private static bool UsedModel(JsonElement root)
    {
        if (root.TryGetProperty("num_turns", out var turns) &&
            turns.ValueKind == JsonValueKind.Number &&
            turns.GetInt32() > 0)
            return true;

        return root.TryGetProperty("usage", out var usage) &&
               usage.TryGetProperty("total_tokens", out var tokens) &&
               tokens.ValueKind == JsonValueKind.Number &&
               tokens.GetInt64() > 0;
    }

    private static (int Remaining, DateTimeOffset? ResetAt) ReadBucket(
        JsonElement group,
        string window)
    {
        if (group.TryGetProperty("buckets", out var buckets) &&
            buckets.ValueKind == JsonValueKind.Array)
        {
            foreach (var bucket in buckets.EnumerateArray())
            {
                if (!bucket.TryGetProperty("window", out var w) ||
                    !string.Equals(w.GetString(), window, StringComparison.OrdinalIgnoreCase))
                    continue;

                double fraction =
                    bucket.TryGetProperty("remaining_fraction", out var f) &&
                    f.ValueKind == JsonValueKind.Number
                        ? f.GetDouble()
                        : 1.0;

                int remaining = Math.Clamp((int)Math.Round(fraction * 100), 0, 100);

                DateTimeOffset? resetAt = null;
                if (bucket.TryGetProperty("reset_time", out var r) &&
                    r.ValueKind == JsonValueKind.String &&
                    DateTimeOffset.TryParse(
                        r.GetString(),
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal,
                        out var parsed) &&
                    parsed.Year > 2000)
                {
                    // ช่วงที่ยังไม่ได้ใช้งาน CLI ส่ง 1970-01-01 มา ถือว่ายังไม่มีเวลารีเซ็ต
                    resetAt = parsed;
                }

                return (remaining, resetAt);
            }
        }

        // ไม่มีรอบนี้ (เช่นบัญชีบางแบบมีแค่รอบ weekly) ถือว่ายังเหลือเต็ม
        return (100, null);
    }

    private static string Shorten(string text) =>
        text.Length > 200 ? text[..200] + "..." : text;
}

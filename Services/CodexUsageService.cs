
using System;
using System.Diagnostics;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CodexTaskbarMonitor.Models;

namespace CodexTaskbarMonitor.Services;

public class CodexUsageService : IUsageProvider
{
    public string Id => ProviderIds.Codex;
    public string DisplayName => "Codex";

    public async Task<UsageData> GetUsageAsync()
    {
        using var timeout = new CancellationTokenSource(
            TimeSpan.FromSeconds(20));

        using var process = new Process();
        process.StartInfo = new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = "/d /c codex app-server",
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        try
        {
            process.Start();

            async Task SendAsync(object message)
            {
                string json = JsonSerializer.Serialize(message);

                await process.StandardInput.WriteLineAsync(json);
                await process.StandardInput.FlushAsync();
            }

            async Task<JsonElement> WaitForResponseAsync(int id)
            {
                while (true)
                {
                    string? line = await process.StandardOutput
                        .ReadLineAsync()
                        .WaitAsync(timeout.Token);

                    if (line == null)
                        throw new Exception(
                            "Codex App Server stopped unexpectedly.");

                    using var document = JsonDocument.Parse(line);
                    var root = document.RootElement;

                    if (!root.TryGetProperty("id", out var responseId)
                        || responseId.ValueKind != JsonValueKind.Number
                        || responseId.GetInt32() != id)
                        continue;

                    if (root.TryGetProperty("error", out var error))
                        throw new Exception(error.ToString());

                    return root.GetProperty("result").Clone();
                }
            }

            await SendAsync(new
            {
                method = "initialize",
                id = 1,
                @params = new
                {
                    clientInfo = new
                    {
                        name = "codex_taskbar_monitor",
                        title = "Codex Taskbar Monitor",
                        version = "1.0.0"
                    }
                }
            });

            await WaitForResponseAsync(1);

            await SendAsync(new
            {
                method = "initialized"
            });

            await SendAsync(new
            {
                method = "account/rateLimits/read",
                id = 2
            });

            var result = await WaitForResponseAsync(2);
            var limits = result.GetProperty("rateLimits");

            string? planType =
                limits.TryGetProperty("planType", out var planProp)
                && planProp.ValueKind == JsonValueKind.String
                    ? planProp.GetString()
                    : null;

            bool hasPrimary =
                limits.TryGetProperty("primary", out var primary)
                && primary.ValueKind == JsonValueKind.Object;

            bool hasSecondary =
                limits.TryGetProperty("secondary", out var secondary)
                && secondary.ValueKind == JsonValueKind.Object;

            if (!hasPrimary || !hasSecondary)
            {
                if (string.Equals(planType, "free", StringComparison.OrdinalIgnoreCase))
                    throw new Exception(
                        "แผน free ของ Codex มีเฉพาะโควตารอบ 30 วัน (ไม่มีรอบ 5 ชม. / 7 วัน)");

                throw new Exception(
                    "บัญชี Codex ไม่มีข้อมูลโควตารอบ 5 ชม. / 7 วัน");
            }

            int primaryMinutes =
                primary.GetProperty("windowDurationMins").GetInt32();

            int secondaryMinutes =
                secondary.GetProperty("windowDurationMins").GetInt32();

            if (primaryMinutes != 300 || secondaryMinutes != 10080)
                throw new Exception(
                    $"รอบโควตาของ Codex ไม่ตรงกับ 5 ชม. / 7 วัน ({primaryMinutes} / {secondaryMinutes} นาที)");

            int fiveHour = Math.Clamp(
                100 - primary.GetProperty("usedPercent").GetInt32(),
                0, 100);

            int weekly = Math.Clamp(
                100 - secondary.GetProperty("usedPercent").GetInt32(),
                0, 100);

            return new UsageData(
                fiveHour,
                weekly,
                DateTimeOffset.FromUnixTimeSeconds(
                    primary.GetProperty("resetsAt").GetInt64()),
                DateTimeOffset.FromUnixTimeSeconds(
                    secondary.GetProperty("resetsAt").GetInt64())
            );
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
}

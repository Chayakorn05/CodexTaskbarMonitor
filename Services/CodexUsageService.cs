
using System;
using System.Diagnostics;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CodexTaskbarMonitor.Models;

namespace CodexTaskbarMonitor.Services;

public class CodexUsageService
{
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
                        version = "0.1.0"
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

            var primary = limits.GetProperty("primary");
            var secondary = limits.GetProperty("secondary");

            int primaryMinutes =
                primary.GetProperty("windowDurationMins").GetInt32();

            int secondaryMinutes =
                secondary.GetProperty("windowDurationMins").GetInt32();

            if (primaryMinutes != 300 || secondaryMinutes != 10080)
                throw new Exception(
                    "Unexpected Codex rate-limit windows.");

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

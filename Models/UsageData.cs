using System;

namespace CodexTaskbarMonitor.Models;

public record UsageData(
    int FiveHourRemaining,
    int WeeklyRemaining,
    DateTimeOffset? FiveHourReset,
    DateTimeOffset? WeeklyReset
);

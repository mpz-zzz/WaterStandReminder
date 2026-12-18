namespace WaterStandReminder.Core;

public enum ReminderType
{
    Water,
    Stand,
    Both
}

public sealed record ReminderEvent(
    ReminderType Type,
    string Title,
    string Message,
    string CompleteActionText);

public sealed record ReminderSnapshot(
    TimeSpan? WaterRemaining,
    TimeSpan? StandRemaining,
    TimeSpan? CombinedRemaining,
    bool IsPaused,
    DateTimeOffset? PausedUntil,
    bool IsOutsideWorkHours,
    int TodayWaterCount,
    int TodayStandCount);

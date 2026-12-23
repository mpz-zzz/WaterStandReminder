namespace WaterStandReminder.Core;

[Flags]
public enum ReminderType
{
    None = 0,
    Water = 1,
    Stand = 2,
    EyeBreak = 4,
    WaterStand = Water | Stand,
    WaterEye = Water | EyeBreak,
    StandEye = Stand | EyeBreak,
    All = WaterStand | EyeBreak
}

public static class ReminderTypes
{
    public static bool IsGroup(this ReminderType type) =>
        type is ReminderType.WaterStand or ReminderType.WaterEye or ReminderType.StandEye or ReminderType.All;

    public static string Label(this ReminderType type) => type switch
    {
        ReminderType.Water => "喝水",
        ReminderType.Stand => "起身",
        ReminderType.EyeBreak => "远眺",
        ReminderType.WaterStand => "喝水 + 起身",
        ReminderType.WaterEye => "喝水 + 远眺",
        ReminderType.StandEye => "起身 + 远眺",
        ReminderType.All => "喝水 + 起身 + 远眺",
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };
}

public sealed record ReminderEvent(
    ReminderType Type,
    string Title,
    string Message,
    string CompleteActionText)
{
    public const int EyeBreakSeconds = 20;

    public static ReminderEvent Create(ReminderType type)
    {
        var together = $"\n看向 6 米外的物体，保持 {EyeBreakSeconds} 秒。\n计时结束后一起记为完成。";
        return type switch
        {
            ReminderType.Water => new(type, "该喝口水啦", "喝几口水，补充一下水分吧。", "我已喝水"),
            ReminderType.Stand => new(type, "起身活动一下", "站起来伸展 1–2 分钟吧。", "我已起身活动"),
            ReminderType.WaterStand => new(type, "该喝水并起身活动啦", "站起来伸展 1–2 分钟，顺便喝几口水吧。", "我已喝水并起身"),
            ReminderType.EyeBreak => new(type, "抬头，看看远处",
                $"把目光移到 6 米外的物体上，\n让双眼休息 {EyeBreakSeconds} 秒。", "开始远眺"),
            ReminderType.WaterEye => new(type, "喝口水，看看远处", "喝几口水。" + together, "开始远眺"),
            ReminderType.StandEye => new(type, "起身活动，看看远处", "站起来伸展一下。" + together, "开始远眺"),
            ReminderType.All => new(type, "喝水、起身、看远处", "站起来喝几口水。" + together, "开始远眺"),
            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };
    }
}

public sealed record Countdown(ReminderType Type, TimeSpan Remaining);

public sealed record ReminderSnapshot(
    IReadOnlyList<Countdown> Countdowns,
    bool IsPaused,
    DateTimeOffset? PausedUntil,
    bool IsOutsideWorkHours,
    int TodayWaterCount,
    int TodayStandCount,
    int TodayEyeBreakCount)
{
    public TimeSpan? WaterRemaining => Countdowns.FirstOrDefault(x => x.Type == ReminderType.Water)?.Remaining;
    public TimeSpan? StandRemaining => Countdowns.FirstOrDefault(x => x.Type == ReminderType.Stand)?.Remaining;
    public TimeSpan? CombinedRemaining => Countdowns.FirstOrDefault(x => x.Type.IsGroup())?.Remaining;
    public TimeSpan? EyeBreakRemaining => Countdowns.FirstOrDefault(x => x.Type == ReminderType.EyeBreak)?.Remaining;
}

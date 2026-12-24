using System.Globalization;
using System.Text.Json.Serialization;

namespace WaterStandReminder.Core;

public sealed class AppSettings
{
    public bool EnableWaterReminder { get; set; } = true;
    public int WaterIntervalMinutes { get; set; } = 45;

    public bool EnableStandReminder { get; set; } = true;
    public int StandIntervalMinutes { get; set; } = 50;

    // Read the original water + stand switch once when loading an older file.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool EnableCombinedReminder { get; set; }
    public ReminderType CombinedTypes { get; set; }
    public int CombinedIntervalMinutes { get; set; } = 60;

    public bool EnableEyeBreakReminder { get; set; } = true;
    public int EyeBreakIntervalMinutes { get; set; } = 20;

    public int SnoozeMinutes { get; set; } = 5;
    public const double MinPopupSeconds = 0.1;
    public const double MaxPopupSeconds = 60;
    public double PopupDurationSeconds { get; set; } = 8;

    public static bool TryParsePopupSeconds(string text, out double seconds)
    {
        return double.TryParse(text.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out seconds)
            && seconds is >= MinPopupSeconds and <= MaxPopupSeconds;
    }

    /// <summary>
    /// Minutes of keyboard/mouse inactivity after which the user is considered away
    /// and the sedentary and eye break timers reset. Set to 0 to disable idle auto-reset.
    /// </summary>
    public int IdleResetMinutes { get; set; } = 5;

    /// <summary>
    /// When true, fullscreen windows (e.g. watching videos) do NOT trigger idle reset
    /// so reminders continue to appear during fullscreen viewing.
    /// </summary>
    public bool KeepCountingDuringFullscreen { get; set; } = true;

    public bool LaunchAtStartup { get; set; } = true;
    public bool PlaySound { get; set; } = false;
    public string SoundName { get; set; } = "WaterDrop";

    public bool WorkHoursEnabled { get; set; } = false;
    public int WorkStartHour { get; set; } = 9;
    public int WorkStartMinute { get; set; } = 0;
    public int WorkEndHour { get; set; } = 21;
    public int WorkEndMinute { get; set; } = 0;

    public AppSettings Clone() => (AppSettings)MemberwiseClone();

    [JsonIgnore]
    public ReminderType EnabledTypes =>
        (EnableWaterReminder ? ReminderType.Water : ReminderType.None) |
        (EnableStandReminder ? ReminderType.Stand : ReminderType.None) |
        (EnableEyeBreakReminder ? ReminderType.EyeBreak : ReminderType.None);

    // Each enabled activity belongs to exactly one timer.
    public IEnumerable<ReminderType> GetSchedules()
    {
        var grouped = CombinedTypes & EnabledTypes;
        if (grouped.IsGroup()) yield return grouped;
        else grouped = ReminderType.None;

        var singles = EnabledTypes & ~grouped;
        if (singles.HasFlag(ReminderType.Water)) yield return ReminderType.Water;
        if (singles.HasFlag(ReminderType.Stand)) yield return ReminderType.Stand;
        if (singles.HasFlag(ReminderType.EyeBreak)) yield return ReminderType.EyeBreak;
    }

    public int IntervalMinutes(ReminderType type) => type switch
    {
        ReminderType.Water => WaterIntervalMinutes,
        ReminderType.Stand => StandIntervalMinutes,
        ReminderType.EyeBreak => EyeBreakIntervalMinutes,
        _ when type.IsGroup() => CombinedIntervalMinutes,
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };

    public void Normalize()
    {
        if (EnableCombinedReminder)
        {
            EnableWaterReminder = EnableStandReminder = true;
            CombinedTypes = ReminderType.WaterStand;
            EnableCombinedReminder = false;
        }
        CombinedTypes &= EnabledTypes;
        if (!CombinedTypes.IsGroup()) CombinedTypes = ReminderType.None;

        WaterIntervalMinutes = Math.Clamp(WaterIntervalMinutes, 1, 480);
        StandIntervalMinutes = Math.Clamp(StandIntervalMinutes, 1, 480);
        CombinedIntervalMinutes = Math.Clamp(CombinedIntervalMinutes, 1, 480);
        EyeBreakIntervalMinutes = Math.Clamp(EyeBreakIntervalMinutes, 1, 480);
        SnoozeMinutes = Math.Clamp(SnoozeMinutes, 1, 60);
        PopupDurationSeconds = double.IsFinite(PopupDurationSeconds)
            ? Math.Clamp(PopupDurationSeconds, MinPopupSeconds, MaxPopupSeconds)
            : 8;
        IdleResetMinutes = Math.Clamp(IdleResetMinutes, 0, 120);
        WorkStartHour = Math.Clamp(WorkStartHour, 0, 23);
        WorkStartMinute = Math.Clamp(WorkStartMinute, 0, 59);
        WorkEndHour = Math.Clamp(WorkEndHour, 0, 23);
        WorkEndMinute = Math.Clamp(WorkEndMinute, 0, 59);
    }

    public bool IsWithinWorkHours(DateTime localDateTime)
    {
        if (!WorkHoursEnabled)
        {
            return true;
        }

        var current = TimeOnly.FromDateTime(localDateTime);
        var start = new TimeOnly(WorkStartHour, WorkStartMinute);
        var end = new TimeOnly(WorkEndHour, WorkEndMinute);

        if (start == end)
        {
            return true;
        }

        return start < end
            ? current >= start && current <= end
            : current >= start || current <= end;
    }
}

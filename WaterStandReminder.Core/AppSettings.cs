namespace WaterStandReminder.Core;

public sealed class AppSettings
{
    public bool EnableWaterReminder { get; set; } = true;
    public int WaterIntervalMinutes { get; set; } = 45;

    public bool EnableStandReminder { get; set; } = true;
    public int StandIntervalMinutes { get; set; } = 50;

    public bool EnableCombinedReminder { get; set; } = false;
    public int CombinedIntervalMinutes { get; set; } = 60;

    public int SnoozeMinutes { get; set; } = 5;
    public int PopupDurationSeconds { get; set; } = 8;

    /// <summary>
    /// Minutes of keyboard/mouse inactivity after which the user is considered away
    /// and the sedentary timer resets. Set to 0 to disable idle auto-reset.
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

    public void Normalize()
    {
        WaterIntervalMinutes = Math.Clamp(WaterIntervalMinutes, 1, 480);
        StandIntervalMinutes = Math.Clamp(StandIntervalMinutes, 1, 480);
        CombinedIntervalMinutes = Math.Clamp(CombinedIntervalMinutes, 1, 480);
        SnoozeMinutes = Math.Clamp(SnoozeMinutes, 1, 60);
        PopupDurationSeconds = Math.Clamp(PopupDurationSeconds, 3, 60);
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

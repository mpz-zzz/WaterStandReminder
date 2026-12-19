using WaterStandReminder.Core;

var failures = new List<string>();
var tests = new (string Name, Action Run)[]
{
    ("Water reminder fires after configured interval", TestWaterFiresAfterInterval),
    ("Fullscreen video watching keeps counting and still fires reminders despite idle input", TestFullscreenKeepsCountingAndFires),
    ("Non-fullscreen idle resets stand timer", TestNonFullscreenIdleResetsStandTimer),
    ("Session lock >= idle threshold resets stand timer upon unlock", TestSessionLockResetsAfterIdle),
    ("Complete increments daily count and resets timer", TestCompleteIncrementsAndResets),
    ("Snooze reschedules reminder by snooze minutes", TestSnoozeReschedules),
    ("Simultaneous expiry merges into Both popup and completes both stats", TestSimultaneousExpiryMergesIntoBoth),
    ("Combined reminder schedule fires Both and supports snooze", TestCombinedReminderSchedule),
    ("Pause for duration blocks reminders until expiry", TestPauseForDuration),
    ("Work hours filtering works inside and outside window", TestWorkHoursFiltering),
    ("SettingsStore saves and loads persisted state", TestSettingsStoreRoundTrip)
};

foreach (var (name, run) in tests)
{
    try
    {
        run();
        Console.WriteLine($"[PASS] {name}");
    }
    catch (Exception ex)
    {
        failures.Add($"{name}: {ex.Message}");
        Console.WriteLine($"[FAIL] {name} -> {ex.Message}");
    }
}

Console.WriteLine();
Console.WriteLine($"Total: {tests.Length}, Passed: {tests.Length - failures.Count}, Failed: {failures.Count}");
return failures.Count == 0 ? 0 : 1;

static void AssertTrue(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void AssertEqual<T>(T expected, T actual, string message)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
    {
        throw new InvalidOperationException($"{message} (expected={expected}, actual={actual})");
    }
}

static ReminderScheduler CreateScheduler(Action<AppSettings>? configure = null)
{
    var settings = new AppSettings
    {
        WaterIntervalMinutes = 10,
        StandIntervalMinutes = 15,
        SnoozeMinutes = 5,
        IdleResetMinutes = 5,
        KeepCountingDuringFullscreen = true,
        WorkHoursEnabled = false
    };
    configure?.Invoke(settings);
    return new ReminderScheduler(settings);
}

static IReadOnlyList<ReminderEvent> AdvanceMinutes(
    ReminderScheduler scheduler,
    ref DateTimeOffset now,
    int minutes,
    TimeSpan? idleDuration = null,
    bool isFullscreen = false,
    bool isLocked = false)
{
    var collected = new List<ReminderEvent>();
    for (var i = 0; i < minutes * 2; i++)
    {
        now = now.AddSeconds(30);
        collected.AddRange(scheduler.Tick(now, idleDuration ?? TimeSpan.Zero, isFullscreen, isLocked));
    }
    return collected;
}

static void TestWaterFiresAfterInterval()
{
    var scheduler = CreateScheduler();
    var now = new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.FromHours(8));
    scheduler.Tick(now, TimeSpan.Zero, false, false);

    var beforeDue = AdvanceMinutes(scheduler, ref now, 9);
    AssertEqual(0, beforeDue.Count, "Should not fire before 10 minutes");

    var atDue = AdvanceMinutes(scheduler, ref now, 1);
    AssertEqual(1, atDue.Count, "Water reminder should fire at 10 minutes");
    AssertEqual(ReminderType.Water, atDue[0].Type, "Expected Water reminder");
}

static void TestFullscreenKeepsCountingAndFires()
{
    var scheduler = CreateScheduler(s =>
    {
        s.WaterIntervalMinutes = 20;
        s.StandIntervalMinutes = 5;
        s.IdleResetMinutes = 3;
        s.KeepCountingDuringFullscreen = true;
    });

    var now = new DateTimeOffset(2026, 12, 17, 14, 0, 0, TimeSpan.FromHours(8));
    scheduler.Tick(now, TimeSpan.Zero, true, false);

    // User watches fullscreen video without touching mouse/keyboard for 5+ minutes
    var events = AdvanceMinutes(scheduler, ref now, 5, idleDuration: TimeSpan.FromMinutes(6), isFullscreen: true);
    AssertTrue(events.Any(e => e.Type == ReminderType.Stand),
        "Stand reminder must still fire while watching fullscreen video even with idle input");
}

static void TestNonFullscreenIdleResetsStandTimer()
{
    var scheduler = CreateScheduler(s =>
    {
        s.WaterIntervalMinutes = 20;
        s.StandIntervalMinutes = 10;
        s.IdleResetMinutes = 5;
    });

    var now = new DateTimeOffset(2026, 12, 17, 14, 0, 0, TimeSpan.FromHours(8));
    scheduler.Tick(now, TimeSpan.Zero, false, false);

    AdvanceMinutes(scheduler, ref now, 8);
    var beforeIdle = scheduler.GetSnapshot(now);
    AssertEqual(TimeSpan.FromMinutes(2), beforeIdle.StandRemaining, "Stand remaining should be 2m after 8m active");

    now = now.AddSeconds(30);
    scheduler.Tick(now, TimeSpan.FromMinutes(5), isFullscreen: false, isSessionLocked: false);

    var afterIdle = scheduler.GetSnapshot(now);
    AssertEqual(TimeSpan.FromMinutes(10), afterIdle.StandRemaining, "Stand timer should reset to 10m when user stepped away");
}

static void TestSessionLockResetsAfterIdle()
{
    var scheduler = CreateScheduler(s =>
    {
        s.StandIntervalMinutes = 10;
        s.IdleResetMinutes = 5;
    });

    var now = new DateTimeOffset(2026, 12, 17, 15, 0, 0, TimeSpan.FromHours(8));
    scheduler.Tick(now, TimeSpan.Zero, false, false);
    AdvanceMinutes(scheduler, ref now, 7);

    // Lock screen for 6 minutes
    now = now.AddSeconds(10);
    scheduler.Tick(now, TimeSpan.Zero, false, isSessionLocked: true);
    now = now.AddMinutes(6);
    scheduler.Tick(now, TimeSpan.Zero, false, isSessionLocked: false);

    var snap = scheduler.GetSnapshot(now);
    AssertEqual(TimeSpan.FromMinutes(10), snap.StandRemaining, "Unlocking after >=5m lock should reset stand timer");
}

static void TestCompleteIncrementsAndResets()
{
    var scheduler = CreateScheduler();
    var now = new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.FromHours(8));
    scheduler.Tick(now, TimeSpan.Zero, false, false);

    var events = AdvanceMinutes(scheduler, ref now, 10);
    AssertEqual(1, events.Count, "Water reminder should trigger");

    scheduler.CompleteReminder(ReminderType.Water, now);
    var snap = scheduler.GetSnapshot(now);
    AssertEqual(1, snap.TodayWaterCount, "Water count should increment");
    AssertEqual(TimeSpan.FromMinutes(10), snap.WaterRemaining, "Water timer should reset");
}

static void TestSnoozeReschedules()
{
    var scheduler = CreateScheduler(s =>
    {
        s.WaterIntervalMinutes = 10;
        s.StandIntervalMinutes = 30;
        s.SnoozeMinutes = 5;
    });
    var now = new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.FromHours(8));
    scheduler.Tick(now, TimeSpan.Zero, false, false);

    AdvanceMinutes(scheduler, ref now, 10);
    scheduler.SnoozeReminder(ReminderType.Water);

    var after4Min = AdvanceMinutes(scheduler, ref now, 4);
    AssertEqual(0, after4Min.Count, "Should not fire before snooze finishes");

    var after5Min = AdvanceMinutes(scheduler, ref now, 1);
    AssertEqual(1, after5Min.Count, "Should fire again after 5m snooze");
    AssertEqual(ReminderType.Water, after5Min[0].Type, "Expected Water reminder after snooze");
}

static void TestSimultaneousExpiryMergesIntoBoth()
{
    var scheduler = CreateScheduler(s =>
    {
        s.WaterIntervalMinutes = 10;
        s.StandIntervalMinutes = 10;
    });
    var now = new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.FromHours(8));
    scheduler.Tick(now, TimeSpan.Zero, false, false);

    var events = AdvanceMinutes(scheduler, ref now, 10);
    AssertEqual(1, events.Count, "Simultaneous expiry should emit a single combined event");
    AssertEqual(ReminderType.Both, events[0].Type, "Simultaneous expiry should emit Both");

    scheduler.CompleteReminder(ReminderType.Both, now);
    var snap = scheduler.GetSnapshot(now);
    AssertEqual(1, snap.TodayWaterCount, "Completing Both should increment water count");
    AssertEqual(1, snap.TodayStandCount, "Completing Both should increment stand count");
    AssertEqual(TimeSpan.FromMinutes(10), snap.WaterRemaining, "Water timer should reset");
    AssertEqual(TimeSpan.FromMinutes(10), snap.StandRemaining, "Stand timer should reset");
}

static void TestCombinedReminderSchedule()
{
    var scheduler = CreateScheduler(s =>
    {
        s.EnableWaterReminder = false;
        s.EnableStandReminder = false;
        s.EnableCombinedReminder = true;
        s.CombinedIntervalMinutes = 12;
        s.SnoozeMinutes = 4;
    });
    var now = new DateTimeOffset(2026, 12, 17, 11, 0, 0, TimeSpan.FromHours(8));
    scheduler.Tick(now, TimeSpan.Zero, false, false);

    var beforeDue = AdvanceMinutes(scheduler, ref now, 11);
    AssertEqual(0, beforeDue.Count, "Should not fire before 12 minutes");

    var atDue = AdvanceMinutes(scheduler, ref now, 1);
    AssertEqual(1, atDue.Count, "Combined reminder should fire at 12 minutes");
    AssertEqual(ReminderType.Both, atDue[0].Type, "Combined reminder should have type Both");

    scheduler.SnoozeReminder(ReminderType.Both);
    var after3Min = AdvanceMinutes(scheduler, ref now, 3);
    AssertEqual(0, after3Min.Count, "Should not fire before 4m snooze expires");

    var after4Min = AdvanceMinutes(scheduler, ref now, 1);
    AssertEqual(1, after4Min.Count, "Should fire again after 4m snooze");
    AssertEqual(ReminderType.Both, after4Min[0].Type, "Snoozed reminder should be Both");
}

static void TestPauseForDuration()
{
    var scheduler = CreateScheduler(s => s.WaterIntervalMinutes = 2);
    var now = new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.FromHours(8));
    scheduler.Tick(now, TimeSpan.Zero, false, false);

    scheduler.PauseFor(TimeSpan.FromMinutes(10), now);
    var whilePaused = AdvanceMinutes(scheduler, ref now, 10);
    AssertEqual(0, whilePaused.Count, "No reminders should fire while paused");

    var afterResume = AdvanceMinutes(scheduler, ref now, 2);
    AssertEqual(1, afterResume.Count, "Reminder should fire 2m after pause expires");
}

static void TestWorkHoursFiltering()
{
    var scheduler = CreateScheduler(s =>
    {
        s.WaterIntervalMinutes = 2;
        s.WorkHoursEnabled = true;
        s.WorkStartHour = 9;
        s.WorkEndHour = 18;
    });

    var now = new DateTimeOffset(2026, 12, 17, 20, 0, 0, TimeSpan.FromHours(8));
    scheduler.Tick(now, TimeSpan.Zero, false, false);

    var outside = AdvanceMinutes(scheduler, ref now, 5);
    AssertEqual(0, outside.Count, "Should not fire outside work hours");
    AssertTrue(scheduler.GetSnapshot(now).IsOutsideWorkHours, "Snapshot should report outside work hours");
}

static void TestSettingsStoreRoundTrip()
{
    var tempFile = Path.Combine(Path.GetTempPath(), $"wsr-test-{Guid.NewGuid():N}.json");
    try
    {
        var store = new SettingsStore(tempFile);
        var state = new PersistedState
        {
            Settings = new AppSettings
            {
                WaterIntervalMinutes = 35,
                StandIntervalMinutes = 55,
                PlaySound = true,
                SoundName = "Pop",
                KeepCountingDuringFullscreen = true,
                LaunchAtStartup = false
            },
            Stats = new DailyStats
            {
                Date = DateOnly.FromDateTime(DateTime.Now).ToString("yyyy-MM-dd"),
                WaterCount = 4,
                StandCount = 3
            }
        };

        store.Save(state);
        var loaded = store.Load();
        AssertEqual(35, loaded.Settings.WaterIntervalMinutes, "WaterIntervalMinutes mismatch");
        AssertEqual(55, loaded.Settings.StandIntervalMinutes, "StandIntervalMinutes mismatch");
        AssertEqual(false, loaded.Settings.LaunchAtStartup, "LaunchAtStartup mismatch");
        AssertEqual(true, loaded.Settings.PlaySound, "PlaySound mismatch");
        AssertEqual("Pop", loaded.Settings.SoundName, "Selected sound was not saved");
        AssertEqual(4, loaded.Stats.WaterCount, "WaterCount mismatch");
        AssertEqual(3, loaded.Stats.StandCount, "StandCount mismatch");

        File.WriteAllText(tempFile, """{"Settings":{"PlaySound":true,"WaterIntervalMinutes":37}}""");
        var legacy = store.Load().Settings;
        AssertEqual("WaterDrop", legacy.SoundName, "Legacy settings should keep the original chime");
        AssertEqual(true, legacy.PlaySound, "Legacy sound preference changed");
        AssertEqual(37, legacy.WaterIntervalMinutes, "Legacy reminder interval changed");
    }
    finally
    {
        if (File.Exists(tempFile)) File.Delete(tempFile);
    }
}

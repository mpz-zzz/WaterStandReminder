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
    ("Separate timers stay separate on simultaneous expiry", TestSeparateReminders),
    ("Every selection and grouping covers each activity exactly once", TestAllSchedules),
    ("Changing groups keeps unaffected timers and ignores stale completions", TestRegroup),
    ("Legacy combined settings load and new groups round-trip", TestGroupPersistence),
    ("Combined reminder schedule fires Both and supports snooze", TestCombinedReminderSchedule),
    ("Eye break fires after 20 minutes and counts only completion", TestEyeBreakLifecycle),
    ("Eye breaks and combined reminders wait for a free popup", TestOverlappingReminders),
    ("Eye break timer respects settings, pause and time away", TestEyeBreakSettings),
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

static void TestSeparateReminders()
{
    var scheduler = CreateScheduler(s =>
    {
        s.WaterIntervalMinutes = 10;
        s.StandIntervalMinutes = 10;
    });
    var now = new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.FromHours(8));
    scheduler.Tick(now, TimeSpan.Zero, false, false);

    var events = AdvanceMinutes(scheduler, ref now, 10);
    AssertEqual(ReminderType.Water, events.Single().Type, "First separate event");
    scheduler.CompleteReminder(ReminderType.Water, now);
    AssertEqual(0, scheduler.Stats.StandCount, "Stand must still be awaiting its own popup");
    var next = scheduler.Tick(now.AddSeconds(1), TimeSpan.Zero, false, false).Single();
    AssertEqual(ReminderType.Stand, next.Type, "Second separate event");
    scheduler.CompleteReminder(next.Type, now);
    AssertEqual(1, scheduler.Stats.WaterCount, "Each timer should increment once");
    AssertEqual(1, scheduler.Stats.StandCount, "Stand count mismatch");
}

static void TestAllSchedules()
{
    var cases = 0;
    foreach (var enabled in Enum.GetValues<ReminderType>())
    foreach (var group in Enum.GetValues<ReminderType>())
    {
        if (group != ReminderType.None && (!group.IsGroup() || !enabled.HasFlag(group))) continue;
        cases++;
        var settings = new AppSettings
        {
            EnableWaterReminder = enabled.HasFlag(ReminderType.Water),
            EnableStandReminder = enabled.HasFlag(ReminderType.Stand),
            EnableEyeBreakReminder = enabled.HasFlag(ReminderType.EyeBreak),
            CombinedTypes = group,
            CombinedIntervalMinutes = 1, WaterIntervalMinutes = 1,
            StandIntervalMinutes = 1, EyeBreakIntervalMinutes = 1
        };
        var scheduler = new ReminderScheduler(settings);
        DateTimeOffset now = DateTime.Today.AddHours(10);
        scheduler.Tick(now, TimeSpan.Zero, false, false);
        now = now.AddMinutes(1);
        var seen = ReminderType.None;
        while (true)
        {
            var due = scheduler.Tick(now, TimeSpan.Zero, false, false);
            if (due.Count == 0) break;
            var type = due.Single().Type;
            AssertTrue((seen & type) == 0 && type != ReminderType.None, "Activity repeated");
            if (seen == ReminderType.None && group != ReminderType.None)
                AssertEqual(group, type, "Expected chosen group first");
            AssertTrue(!type.IsGroup() || type == group, "Unwanted grouping");
            seen |= type;
            scheduler.CompleteReminder(type, now);
            scheduler.CompleteReminder(type, now);
            AssertEqual(seen.HasFlag(ReminderType.Water) ? 1 : 0, scheduler.Stats.WaterCount, "Water count mismatch");
            AssertEqual(seen.HasFlag(ReminderType.Stand) ? 1 : 0, scheduler.Stats.StandCount, "Stand count mismatch");
            AssertEqual(seen.HasFlag(ReminderType.EyeBreak) ? 1 : 0, scheduler.Stats.EyeBreakCount, "Eye count mismatch");
        }
        AssertEqual(enabled, seen, "Missing or extra reminders");
    }
    AssertEqual(15, cases, "Expected all grouping cases, including all off");
}

static void TestRegroup()
{
    var scheduler = CreateScheduler(s =>
    {
        s.CombinedTypes = ReminderType.WaterEye;
        s.CombinedIntervalMinutes = 2;
    });
    DateTimeOffset now = DateTime.Today.AddHours(10);
    scheduler.Tick(now, TimeSpan.Zero, false, false);
    var due = AdvanceMinutes(scheduler, ref now, 2).Single();
    scheduler.SnoozeReminder(due.Type);
    AssertEqual(TimeSpan.FromMinutes(5), scheduler.GetSnapshot(now).CombinedRemaining, "Group snooze");
    AssertEqual(TimeSpan.FromMinutes(13), scheduler.GetSnapshot(now).StandRemaining, "Stand timer affected");
    var updated = scheduler.Settings.Clone();
    updated.CombinedTypes = ReminderType.None;
    scheduler.UpdateSettings(updated);
    scheduler.CompleteReminder(due.Type, now);
    var snap = scheduler.GetSnapshot(now);
    AssertEqual(0, snap.TodayWaterCount + snap.TodayEyeBreakCount, "Counted obsolete group");
    AssertEqual(TimeSpan.FromMinutes(13), snap.StandRemaining, "Lost unchanged stand progress");
    AssertEqual(TimeSpan.FromMinutes(10), snap.WaterRemaining, "Water interval not restored");
    AssertEqual(TimeSpan.FromMinutes(20), snap.EyeBreakRemaining, "Eye interval not restored");
}

static void TestGroupPersistence()
{
    var file = Path.Combine(Path.GetTempPath(), $"wsr-group-{Guid.NewGuid():N}.json");
    try
    {
        File.WriteAllText(file, """{"Settings":{"EnableWaterReminder":false,"EnableStandReminder":false,"EnableCombinedReminder":true,"CombinedIntervalMinutes":45}}""");
        var store = new SettingsStore(file);
        var state = store.Load();
        AssertTrue(state.Settings.GetSchedules().SequenceEqual([ReminderType.WaterStand, ReminderType.EyeBreak]), "Legacy group lost");
        AssertEqual(45, state.Settings.CombinedIntervalMinutes, "Legacy interval changed");
        state.Settings.CombinedTypes = ReminderType.StandEye;
        store.Save(state);
        AssertTrue(store.Load().Settings.GetSchedules().SequenceEqual([ReminderType.StandEye, ReminderType.Water]), "New group lost");
        state.Settings.EnableStandReminder = false;
        store.Save(state);
        AssertEqual(ReminderType.None, store.Load().Settings.CombinedTypes, "Group includes disabled activity");
    }
    finally { File.Delete(file); }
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
    AssertEqual(ReminderType.WaterStand, atDue[0].Type, "Combined reminder should have type Both");

    scheduler.SnoozeReminder(ReminderType.WaterStand);
    var after3Min = AdvanceMinutes(scheduler, ref now, 3);
    AssertEqual(0, after3Min.Count, "Should not fire before 4m snooze expires");

    var after4Min = AdvanceMinutes(scheduler, ref now, 1);
    AssertEqual(1, after4Min.Count, "Should fire again after 4m snooze");
    AssertEqual(ReminderType.WaterStand, after4Min[0].Type, "Snoozed reminder should be Both");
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

static void TestEyeBreakLifecycle()
{
    var scheduler = CreateScheduler(s => s.EnableWaterReminder = s.EnableStandReminder = false);
    var now = new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.FromHours(8));
    scheduler.Tick(now, TimeSpan.Zero, false, false);
    AssertEqual(0, AdvanceMinutes(scheduler, ref now, 19).Count, "Eye break fired early");
    var reminder = AdvanceMinutes(scheduler, ref now, 1).Single();
    AssertEqual(ReminderType.EyeBreak, reminder.Type, "Expected eye break");
    AssertEqual(0, AdvanceMinutes(scheduler, ref now, 1).Count, "Repeated while awaiting response");
    scheduler.SnoozeReminder(reminder.Type);
    AssertEqual(0, AdvanceMinutes(scheduler, ref now, 4).Count, "Snooze ended early");
    AssertEqual(reminder, AdvanceMinutes(scheduler, ref now, 1).Single(), "Snooze lost the reminder");
    scheduler.DismissReminder(reminder.Type);
    AssertEqual(0, scheduler.GetSnapshot(now).TodayEyeBreakCount, "Dismissal counted as a break");
    AssertEqual(TimeSpan.FromMinutes(20), scheduler.GetSnapshot(now).EyeBreakRemaining, "Dismiss should reset interval");
    var next = AdvanceMinutes(scheduler, ref now, 20).Single();
    scheduler.CompleteReminder(next.Type, now);
    var snap = scheduler.GetSnapshot(now);
    AssertEqual(1, snap.TodayEyeBreakCount, "Completed break was not counted");
    AssertEqual(0, snap.TodayStandCount + snap.TodayWaterCount, "Eye break counted as water or stand");
    AssertEqual(TimeSpan.FromMinutes(20), snap.EyeBreakRemaining, "Completion should reset interval");
    AssertEqual(0, scheduler.GetSnapshot(now.AddDays(1)).TodayEyeBreakCount, "Eye count should reset daily");
}

static void TestOverlappingReminders()
{
    var scheduler = CreateScheduler(s =>
    {
        s.EnableWaterReminder = s.EnableStandReminder = false;
        s.EnableCombinedReminder = true;
        s.CombinedIntervalMinutes = s.EyeBreakIntervalMinutes = 2;
    });
    DateTimeOffset tick = DateTime.Today.AddHours(10);
    scheduler.Tick(tick, TimeSpan.Zero, false, false);
    AssertEqual(ReminderType.WaterStand, AdvanceMinutes(scheduler, ref tick, 2).Single().Type, "Keep combined popup");
    tick = tick.AddSeconds(5);
    AssertEqual(0, scheduler.Tick(tick, TimeSpan.Zero, false, false, canShowReminder: false).Count, "Replaced a busy popup");
    scheduler.CompleteReminder(ReminderType.WaterStand, tick);
    tick = tick.AddSeconds(1);
    var eye = scheduler.Tick(tick, TimeSpan.Zero, false, false).Single();
    AssertEqual(ReminderType.EyeBreak, eye.Type, "Lost simultaneous eye break");
    tick = tick.AddSeconds(20);
    scheduler.Tick(tick, TimeSpan.Zero, false, false, canShowReminder: false);
    scheduler.CompleteReminder(eye.Type, tick);
    var snap = scheduler.GetSnapshot(tick);
    AssertEqual(TimeSpan.FromSeconds(99), snap.CombinedRemaining, "Combined countdown should continue during eye break");
    AssertEqual(1, snap.TodayWaterCount, "Unexpected water count");
    AssertEqual(1, snap.TodayStandCount, "Unexpected stand count");
    AssertEqual(1, snap.TodayEyeBreakCount, "Unexpected eye break count");
}

static void TestEyeBreakSettings()
{
    var scheduler = CreateScheduler(s =>
    {
        s.EnableWaterReminder = s.EnableStandReminder = s.EnableEyeBreakReminder = false;
        s.EyeBreakIntervalMinutes = 1;
    });
    DateTimeOffset now = DateTime.Today.AddHours(10);
    scheduler.Tick(now, TimeSpan.Zero, false, false);
    AssertEqual(0, AdvanceMinutes(scheduler, ref now, 2).Count, "Disabled eye timer fired");
    AssertTrue(scheduler.GetSnapshot(now).EyeBreakRemaining is null, "Disabled countdown visible");
    var settings = scheduler.Settings.Clone();
    settings.EnableEyeBreakReminder = true;
    settings.EyeBreakIntervalMinutes = 3;
    scheduler.UpdateSettings(settings);
    AdvanceMinutes(scheduler, ref now, 2);
    scheduler.PauseFor(null, now);
    AdvanceMinutes(scheduler, ref now, 2);
    AssertEqual(TimeSpan.FromMinutes(1), scheduler.GetSnapshot(now).EyeBreakRemaining, "Pause lost progress");
    scheduler.Resume();
    var idle = TimeSpan.FromMinutes(6);
    AdvanceMinutes(scheduler, ref now, 1, idle);
    AssertEqual(TimeSpan.FromMinutes(3), scheduler.GetSnapshot(now).EyeBreakRemaining, "Idle should reset eyes");
    AdvanceMinutes(scheduler, ref now, 2);
    AdvanceMinutes(scheduler, ref now, 6, isLocked: true);
    scheduler.Tick(now, TimeSpan.Zero, false, false);
    AssertEqual(TimeSpan.FromMinutes(3), scheduler.GetSnapshot(now).EyeBreakRemaining, "Long lock should reset eyes");
    var ev = AdvanceMinutes(scheduler, ref now, 3, idle, isFullscreen: true).Single();
    AssertEqual(ReminderType.EyeBreak, ev.Type, "Fullscreen should keep counting");
    scheduler.SnoozeReminder(ev.Type);
    settings.PlaySound = true;
    scheduler.UpdateSettings(settings);
    AssertEqual(TimeSpan.FromMinutes(5), scheduler.GetSnapshot(now).EyeBreakRemaining, "Unrelated settings lost snooze");
    settings.EyeBreakIntervalMinutes = 2;
    scheduler.UpdateSettings(settings);
    AssertEqual(TimeSpan.FromMinutes(2), scheduler.GetSnapshot(now).EyeBreakRemaining, "Interval change should restart");
    AdvanceMinutes(scheduler, ref now, 1);
    scheduler.ResetTimer(ReminderType.EyeBreak);
    AssertEqual(TimeSpan.FromMinutes(2), scheduler.GetSnapshot(now).EyeBreakRemaining, "Manual reset failed");
    settings.WorkHoursEnabled = true;
    settings.WorkStartHour = 14;
    scheduler.UpdateSettings(settings);
    AssertEqual(0, AdvanceMinutes(scheduler, ref now, 3).Count, "Eye break outside work hours");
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
                EnableEyeBreakReminder = false,
                EyeBreakIntervalMinutes = 25,
                PlaySound = true,
                SoundName = "Pop",
                KeepCountingDuringFullscreen = true,
                LaunchAtStartup = false
            },
            Stats = new DailyStats
            {
                Date = DateOnly.FromDateTime(DateTime.Now).ToString("yyyy-MM-dd"),
                WaterCount = 4,
                StandCount = 3,
                EyeBreakCount = 7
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
        AssertEqual(7, loaded.Stats.EyeBreakCount, "EyeBreakCount mismatch");
        AssertEqual(false, loaded.Settings.EnableEyeBreakReminder, "Eye break was re-enabled");
        AssertEqual(25, loaded.Settings.EyeBreakIntervalMinutes, "Eye break interval changed");

        File.WriteAllText(tempFile, """{"Settings":{"PlaySound":true,"WaterIntervalMinutes":37}}""");
        var legacy = store.Load().Settings;
        AssertEqual("WaterDrop", legacy.SoundName, "Legacy settings should keep the original chime");
        AssertEqual(true, legacy.PlaySound, "Legacy sound preference changed");
        AssertEqual(37, legacy.WaterIntervalMinutes, "Legacy reminder interval changed");
        AssertEqual(true, legacy.EnableEyeBreakReminder, "Missing eye break default");
        AssertEqual(20, legacy.EyeBreakIntervalMinutes, "Legacy settings should default to 20 minutes");
    }
    finally
    {
        if (File.Exists(tempFile)) File.Delete(tempFile);
    }
}

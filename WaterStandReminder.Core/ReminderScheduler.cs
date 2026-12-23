namespace WaterStandReminder.Core;

public sealed class ReminderScheduler
{
    private static readonly TimeSpan MaxTickDelta = TimeSpan.FromSeconds(60);

    private AppSettings _settings;
    private readonly DailyStats _stats;

    private sealed class TimerState(ReminderType type, int minutes)
    {
        public ReminderType Type { get; } = type;
        public TimeSpan Interval { get; } = TimeSpan.FromMinutes(minutes);
        public TimeSpan Remaining { get; set; } = TimeSpan.FromMinutes(minutes);
        public bool AwaitingResponse { get; set; }

        public void Reset(TimeSpan? delay = null)
        {
            AwaitingResponse = false;
            Remaining = delay ?? Interval;
        }
    }

    private TimerState[] _timers = [];

    private DateTimeOffset? _lastTickAt;
    private DateTimeOffset? _lockedSince;
    private bool _isPaused;
    private DateTimeOffset? _pausedUntil;

    public ReminderScheduler(AppSettings settings, DailyStats? stats = null)
    {
        _settings = settings;
        _stats = stats ?? new DailyStats();
        UpdateSettings(settings);
    }

    public DailyStats Stats => _stats;
    public AppSettings Settings => _settings;

    public IReadOnlyList<ReminderEvent> Tick(
        DateTimeOffset now,
        TimeSpan idleDuration,
        bool isFullscreen,
        bool isSessionLocked,
        bool canShowReminder = true)
    {
        SettingsStore.NormalizeStatsDate(_stats, DateOnly.FromDateTime(now.LocalDateTime));

        var elapsed = ComputeElapsed(now);
        _lastTickAt = now;

        if (_isPaused && _pausedUntil.HasValue && now >= _pausedUntil.Value)
        {
            _isPaused = false;
            _pausedUntil = null;
        }

        if (isSessionLocked)
        {
            _lockedSince ??= now;
            return Array.Empty<ReminderEvent>();
        }

        if (_lockedSince.HasValue)
        {
            var lockedDuration = now - _lockedSince.Value;
            _lockedSince = null;

            if (_settings.IdleResetMinutes > 0 &&
                lockedDuration >= TimeSpan.FromMinutes(_settings.IdleResetMinutes))
            {
                ResetAfterAway();
            }

            // Do not count the time spent locked against active timers on the unlock tick.
            return Array.Empty<ReminderEvent>();
        }

        if (_isPaused || !_settings.IsWithinWorkHours(now.LocalDateTime))
        {
            return Array.Empty<ReminderEvent>();
        }

        var idleThreshold = TimeSpan.FromMinutes(_settings.IdleResetMinutes);
        var shouldResetForIdle = _settings.IdleResetMinutes > 0
            && idleDuration >= idleThreshold
            && !(_settings.KeepCountingDuringFullscreen && isFullscreen);

        if (shouldResetForIdle)
        {
            ResetAfterAway();
            return Array.Empty<ReminderEvent>();
        }

        foreach (var timer in _timers)
        {
            if (timer.AwaitingResponse) continue;
            timer.Remaining = timer.Remaining > elapsed ? timer.Remaining - elapsed : TimeSpan.Zero;
        }

        // Independent schedules stay separate even at identical intervals.
        // They keep counting while a popup is visible and wait at zero in order.
        if (!canShowReminder || _timers.Any(t => t.AwaitingResponse)) return [];
        var due = _timers.FirstOrDefault(t => t.Remaining == TimeSpan.Zero);
        if (due is null) return [];

        due.AwaitingResponse = true;
        return [ReminderEvent.Create(due.Type)];
    }

    public void CompleteReminder(ReminderType type, DateTimeOffset now)
    {
        var timer = FindTimer(type);
        if (timer is not { AwaitingResponse: true }) return;
        SettingsStore.NormalizeStatsDate(_stats, DateOnly.FromDateTime(now.LocalDateTime));

        if (type.HasFlag(ReminderType.Water)) _stats.WaterCount++;
        if (type.HasFlag(ReminderType.Stand)) _stats.StandCount++;
        if (type.HasFlag(ReminderType.EyeBreak)) _stats.EyeBreakCount++;
        timer.Reset();
    }

    private TimerState? FindTimer(ReminderType type) => _timers.FirstOrDefault(t => t.Type == type);

    public void SnoozeReminder(ReminderType type)
    {
        if (FindTimer(type) is { AwaitingResponse: true } timer)
            timer.Reset(TimeSpan.FromMinutes(_settings.SnoozeMinutes));
    }

    public void DismissReminder(ReminderType type)
    {
        if (FindTimer(type) is { AwaitingResponse: true } timer) timer.Reset();
    }

    public void ResetTimer(ReminderType type) => FindTimer(type)?.Reset();

    public void PauseFor(TimeSpan? duration, DateTimeOffset now)
    {
        _isPaused = true;
        _pausedUntil = duration.HasValue ? now + duration.Value : null;
    }

    public void Resume()
    {
        _isPaused = false;
        _pausedUntil = null;
    }

    public void UpdateSettings(AppSettings newSettings)
    {
        ArgumentNullException.ThrowIfNull(newSettings);
        var normalized = newSettings.Clone();
        normalized.Normalize();

        // Reuse unchanged schedules so editing another group preserves snoozes and progress.
        _timers = normalized.GetSchedules().Select(type =>
        {
            var previous = FindTimer(type);
            var minutes = normalized.IntervalMinutes(type);
            return previous?.Interval == TimeSpan.FromMinutes(minutes)
                ? previous
                : new TimerState(type, minutes);
        }).ToArray();
        _settings = normalized;
    }

    public ReminderSnapshot GetSnapshot(DateTimeOffset now)
    {
        SettingsStore.NormalizeStatsDate(_stats, DateOnly.FromDateTime(now.LocalDateTime));

        var paused = _isPaused && (!_pausedUntil.HasValue || now < _pausedUntil.Value);
        return new ReminderSnapshot(
            _timers.Select(t => new Countdown(t.Type, t.Remaining)).ToArray(),
            paused,
            paused ? _pausedUntil : null,
            !_settings.IsWithinWorkHours(now.LocalDateTime),
            _stats.WaterCount,
            _stats.StandCount,
            _stats.EyeBreakCount);
    }

    private TimeSpan ComputeElapsed(DateTimeOffset now)
    {
        if (!_lastTickAt.HasValue)
        {
            return TimeSpan.Zero;
        }

        var delta = now - _lastTickAt.Value;
        if (delta <= TimeSpan.Zero)
        {
            return TimeSpan.Zero;
        }

        return delta > MaxTickDelta ? MaxTickDelta : delta;
    }

    private void ResetAfterAway()
    {
        foreach (var timer in _timers)
        {
            // Keep the original water-only behavior unless it would fire immediately.
            if (timer.Type != ReminderType.Water || timer.Remaining < TimeSpan.FromMinutes(1))
                timer.Reset();
        }
    }
}

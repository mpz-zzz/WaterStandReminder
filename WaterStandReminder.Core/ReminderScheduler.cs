namespace WaterStandReminder.Core;

public sealed class ReminderScheduler
{
    private static readonly TimeSpan MaxTickDelta = TimeSpan.FromSeconds(60);

    private AppSettings _settings;
    private readonly DailyStats _stats;

    private TimeSpan _waterRemaining;
    private TimeSpan _standRemaining;
    private TimeSpan _combinedRemaining;

    private DateTimeOffset? _lastTickAt;
    private DateTimeOffset? _lockedSince;
    private bool _isPaused;
    private DateTimeOffset? _pausedUntil;
    private bool _waterAwaitingResponse;
    private bool _standAwaitingResponse;
    private bool _combinedAwaitingResponse;

    public ReminderScheduler(AppSettings settings, DailyStats? stats = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings.Clone();
        _settings.Normalize();
        _stats = stats ?? new DailyStats();

        _waterRemaining = TimeSpan.FromMinutes(_settings.WaterIntervalMinutes);
        _standRemaining = TimeSpan.FromMinutes(_settings.StandIntervalMinutes);
        _combinedRemaining = TimeSpan.FromMinutes(_settings.CombinedIntervalMinutes);
    }

    public DailyStats Stats => _stats;
    public AppSettings Settings => _settings;

    public IReadOnlyList<ReminderEvent> Tick(
        DateTimeOffset now,
        TimeSpan idleDuration,
        bool isFullscreen,
        bool isSessionLocked)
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

        if (_settings.EnableWaterReminder && !_waterAwaitingResponse)
        {
            _waterRemaining -= elapsed;
            if (_waterRemaining < TimeSpan.Zero)
            {
                _waterRemaining = TimeSpan.Zero;
            }
        }

        if (_settings.EnableStandReminder && !_standAwaitingResponse)
        {
            _standRemaining -= elapsed;
            if (_standRemaining < TimeSpan.Zero)
            {
                _standRemaining = TimeSpan.Zero;
            }
        }

        if (_settings.EnableCombinedReminder && !_combinedAwaitingResponse)
        {
            _combinedRemaining -= elapsed;
            if (_combinedRemaining < TimeSpan.Zero)
            {
                _combinedRemaining = TimeSpan.Zero;
            }
        }

        var due = new List<ReminderEvent>(1);
        var waterDue = _settings.EnableWaterReminder && !_waterAwaitingResponse && _waterRemaining <= TimeSpan.Zero;
        var standDue = _settings.EnableStandReminder && !_standAwaitingResponse && _standRemaining <= TimeSpan.Zero;
        var combinedDue = _settings.EnableCombinedReminder && !_combinedAwaitingResponse && _combinedRemaining <= TimeSpan.Zero;

        if (combinedDue || (waterDue && standDue))
        {
            if (combinedDue)
            {
                _combinedAwaitingResponse = true;
            }
            if (waterDue)
            {
                _waterAwaitingResponse = true;
            }
            if (standDue)
            {
                _standAwaitingResponse = true;
            }

            var message = combinedDue
                ? $"距离上次提醒已过 {_settings.CombinedIntervalMinutes} 分钟，站起来伸展 1–2 分钟，顺便喝几口温水吧。"
                : "喝水和起身活动时间都到啦，站起来伸展 1–2 分钟，顺便喝几口温水吧。";

            due.Add(new ReminderEvent(
                ReminderType.Both,
                "该喝水并起身活动啦",
                message,
                "我已喝水并起身"));
        }
        else if (standDue)
        {
            _standAwaitingResponse = true;
            due.Add(new ReminderEvent(
                ReminderType.Stand,
                "起身活动一下",
                $"你已经连续坐了 {_settings.StandIntervalMinutes} 分钟，站起来伸展 1–2 分钟吧。",
                "我已起身活动"));
        }
        else if (waterDue)
        {
            _waterAwaitingResponse = true;
            due.Add(new ReminderEvent(
                ReminderType.Water,
                "该喝口水啦",
                $"距离上次喝水已过 {_settings.WaterIntervalMinutes} 分钟，补充几口温水吧。",
                "我已喝水"));
        }

        return due;
    }

    public void CompleteReminder(ReminderType type, DateTimeOffset now)
    {
        SettingsStore.NormalizeStatsDate(_stats, DateOnly.FromDateTime(now.LocalDateTime));

        switch (type)
        {
            case ReminderType.Water:
                _stats.WaterCount++;
                _waterAwaitingResponse = false;
                _waterRemaining = TimeSpan.FromMinutes(_settings.WaterIntervalMinutes);
                break;

            case ReminderType.Stand:
                _stats.StandCount++;
                _standAwaitingResponse = false;
                _standRemaining = TimeSpan.FromMinutes(_settings.StandIntervalMinutes);
                break;

            case ReminderType.Both:
                _stats.WaterCount++;
                _stats.StandCount++;
                _waterAwaitingResponse = false;
                _standAwaitingResponse = false;
                _combinedAwaitingResponse = false;
                _waterRemaining = TimeSpan.FromMinutes(_settings.WaterIntervalMinutes);
                _standRemaining = TimeSpan.FromMinutes(_settings.StandIntervalMinutes);
                _combinedRemaining = TimeSpan.FromMinutes(_settings.CombinedIntervalMinutes);
                break;
        }
    }

    public void SnoozeReminder(ReminderType type)
    {
        var snooze = TimeSpan.FromMinutes(_settings.SnoozeMinutes);
        switch (type)
        {
            case ReminderType.Water:
                _waterAwaitingResponse = false;
                _waterRemaining = snooze;
                break;

            case ReminderType.Stand:
                _standAwaitingResponse = false;
                _standRemaining = snooze;
                break;

            case ReminderType.Both:
                if (_combinedAwaitingResponse)
                {
                    _combinedAwaitingResponse = false;
                    _combinedRemaining = snooze;
                }
                if (_waterAwaitingResponse)
                {
                    _waterAwaitingResponse = false;
                    _waterRemaining = snooze;
                }
                if (_standAwaitingResponse)
                {
                    _standAwaitingResponse = false;
                    _standRemaining = snooze;
                }
                break;
        }
    }

    public void DismissReminder(ReminderType type)
    {
        switch (type)
        {
            case ReminderType.Water:
                _waterAwaitingResponse = false;
                _waterRemaining = TimeSpan.FromMinutes(_settings.WaterIntervalMinutes);
                break;

            case ReminderType.Stand:
                _standAwaitingResponse = false;
                _standRemaining = TimeSpan.FromMinutes(_settings.StandIntervalMinutes);
                break;

            case ReminderType.Both:
                if (_combinedAwaitingResponse)
                {
                    _combinedAwaitingResponse = false;
                    _combinedRemaining = TimeSpan.FromMinutes(_settings.CombinedIntervalMinutes);
                }
                if (_waterAwaitingResponse)
                {
                    _waterAwaitingResponse = false;
                    _waterRemaining = TimeSpan.FromMinutes(_settings.WaterIntervalMinutes);
                }
                if (_standAwaitingResponse)
                {
                    _standAwaitingResponse = false;
                    _standRemaining = TimeSpan.FromMinutes(_settings.StandIntervalMinutes);
                }
                break;
        }
    }

    public void ResetTimer(ReminderType type)
    {
        switch (type)
        {
            case ReminderType.Water:
                _waterAwaitingResponse = false;
                _waterRemaining = TimeSpan.FromMinutes(_settings.WaterIntervalMinutes);
                break;

            case ReminderType.Stand:
                _standAwaitingResponse = false;
                _standRemaining = TimeSpan.FromMinutes(_settings.StandIntervalMinutes);
                break;

            case ReminderType.Both:
                _combinedAwaitingResponse = false;
                _combinedRemaining = TimeSpan.FromMinutes(_settings.CombinedIntervalMinutes);
                break;
        }
    }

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

        var oldWaterMax = TimeSpan.FromMinutes(_settings.WaterIntervalMinutes);
        var oldStandMax = TimeSpan.FromMinutes(_settings.StandIntervalMinutes);
        var oldCombinedMax = TimeSpan.FromMinutes(_settings.CombinedIntervalMinutes);

        _settings = normalized;

        var newWaterMax = TimeSpan.FromMinutes(_settings.WaterIntervalMinutes);
        if (newWaterMax != oldWaterMax || _waterRemaining > newWaterMax)
        {
            _waterRemaining = newWaterMax;
            _waterAwaitingResponse = false;
        }

        var newStandMax = TimeSpan.FromMinutes(_settings.StandIntervalMinutes);
        if (newStandMax != oldStandMax || _standRemaining > newStandMax)
        {
            _standRemaining = newStandMax;
            _standAwaitingResponse = false;
        }

        var newCombinedMax = TimeSpan.FromMinutes(_settings.CombinedIntervalMinutes);
        if (newCombinedMax != oldCombinedMax || _combinedRemaining > newCombinedMax)
        {
            _combinedRemaining = newCombinedMax;
            _combinedAwaitingResponse = false;
        }
    }

    public ReminderSnapshot GetSnapshot(DateTimeOffset now)
    {
        SettingsStore.NormalizeStatsDate(_stats, DateOnly.FromDateTime(now.LocalDateTime));

        var paused = _isPaused && (!_pausedUntil.HasValue || now < _pausedUntil.Value);
        return new ReminderSnapshot(
            _settings.EnableWaterReminder ? _waterRemaining : null,
            _settings.EnableStandReminder ? _standRemaining : null,
            _settings.EnableCombinedReminder ? _combinedRemaining : null,
            paused,
            paused ? _pausedUntil : null,
            !_settings.IsWithinWorkHours(now.LocalDateTime),
            _stats.WaterCount,
            _stats.StandCount);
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
        _standAwaitingResponse = false;
        _standRemaining = TimeSpan.FromMinutes(_settings.StandIntervalMinutes);

        _combinedAwaitingResponse = false;
        _combinedRemaining = TimeSpan.FromMinutes(_settings.CombinedIntervalMinutes);

        // If water timer had less than a full interval left while the user was away,
        // avoid ambushing them the exact second they return to their desk.
        if (_waterAwaitingResponse || _waterRemaining < TimeSpan.FromMinutes(1))
        {
            _waterAwaitingResponse = false;
            _waterRemaining = TimeSpan.FromMinutes(_settings.WaterIntervalMinutes);
        }
    }
}

using System.Drawing;
using System.Windows.Forms;
using System.Windows.Threading;
using Microsoft.Win32;
using WaterStandReminder.App.Views;
using WaterStandReminder.Core;

namespace WaterStandReminder.App.Services;

internal sealed class TrayCoordinator : IDisposable
{
    private readonly SettingsStore _store;
    private readonly PersistedState _state;
    private readonly ReminderScheduler _scheduler;
    private readonly DispatcherTimer _tickTimer;
    private readonly NotifyIcon _trayIcon;
    private readonly Icon _icon;

    private readonly List<ToolStripMenuItem> _statusItems = [];
    private readonly ToolStripMenuItem _testMenu = new("测试提醒");
    private readonly ToolStripMenuItem _resetMenu = new("重置计时");
    private readonly ToolStripMenuItem _statsStatusItem;
    private readonly ToolStripMenuItem _pauseMenuItem;
    private readonly ToolStripMenuItem _resumeItem;

    private ReminderPopupWindow? _activePopup;
    private bool _isTestPopup;
    private SettingsWindow? _settingsWindow;
    private bool _isSessionLocked;
    private bool _disposed;

    public TrayCoordinator()
    {
        _store = new SettingsStore();
        _state = _store.Load();
        _scheduler = new ReminderScheduler(_state.Settings, _state.Stats);

        if (_state.Settings.LaunchAtStartup)
        {
            // Silently keep the HKCU Run path synchronized when running the compiled executable.
            StartupManager.SetEnabled(true);
        }

        _icon = TrayIconFactory.CreateWaterDropIcon();

        _statsStatusItem = new ToolStripMenuItem { Enabled = false };
        _resumeItem = new ToolStripMenuItem("恢复提醒", null, (_, _) => ResumeReminders());
        _pauseMenuItem = BuildPauseMenu();

        var menu = BuildContextMenu();
        _trayIcon = new NotifyIcon
        {
            Icon = _icon,
            Visible = true,
            Text = "喝水、起身与远眺提醒",
            ContextMenuStrip = menu
        };
        _trayIcon.DoubleClick += (_, _) => ShowSettings();
        menu.Opening += (_, _) => RefreshMenuAndTooltip();

        SystemEvents.SessionSwitch += OnSessionSwitch;

        _tickTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _tickTimer.Tick += OnTick;
        _tickTimer.Start();

        RefreshMenuAndTooltip();
    }

    public void ShowSettings()
    {
        if (_settingsWindow is { IsVisible: true })
        {
            if (_settingsWindow.WindowState == System.Windows.WindowState.Minimized)
            {
                _settingsWindow.WindowState = System.Windows.WindowState.Normal;
            }
            _settingsWindow.Topmost = true;
            _settingsWindow.Topmost = false;
            _settingsWindow.Activate();
            return;
        }

        _settingsWindow = new SettingsWindow(
            _scheduler.Settings,
            () => _scheduler.GetSnapshot(DateTimeOffset.Now),
            ApplyNewSettings,
            TriggerTestPopup);

        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
        _settingsWindow.Topmost = true;
        _settingsWindow.Topmost = false;
        _settingsWindow.Activate();
    }

    public void ShowBalloonTip(string title, string text)
    {
        _trayIcon.ShowBalloonTip(3000, title, text, ToolTipIcon.Info);
    }

    private ContextMenuStrip BuildContextMenu()
    {
        var menu = new ContextMenuStrip();
        for (var i = 0; i < 3; i++)
        {
            var status = new ToolStripMenuItem { Enabled = false };
            _statusItems.Add(status);
            menu.Items.Add(status);
        }
        menu.Items.Add(_statsStatusItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_testMenu);
        menu.Items.Add(_pauseMenuItem);
        menu.Items.Add(_resetMenu);
        BuildScheduleMenus();

        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("设置...", null, (_, _) => ShowSettings()));
        menu.Items.Add(new ToolStripMenuItem("退出", null, (_, _) => System.Windows.Application.Current.Shutdown()));
        return menu;
    }

    private void BuildScheduleMenus()
    {
        _testMenu.DropDownItems.Clear();
        _resetMenu.DropDownItems.Clear();
        foreach (var type in _scheduler.Settings.GetSchedules())
        {
            _testMenu.DropDownItems.Add(type.Label(), null, (_, _) => TriggerTestPopup(type));
            _resetMenu.DropDownItems.Add(type.Label(), null, (_, _) =>
            {
                if (_activePopup?.Type == type) _activePopup.ResolveAndClose(PopupOutcome.Dismissed);
                _scheduler.ResetTimer(type);
                RefreshMenuAndTooltip();
            });
        }
        _testMenu.Enabled = _resetMenu.Enabled = _testMenu.DropDownItems.Count > 0;
    }

    private ToolStripMenuItem BuildPauseMenu()
    {
        var pauseMenu = new ToolStripMenuItem("专注免打扰（暂停）");
        pauseMenu.DropDownItems.Add("暂停 30 分钟", null, (_, _) => PauseFor(TimeSpan.FromMinutes(30)));
        pauseMenu.DropDownItems.Add("暂停 1 小时", null, (_, _) => PauseFor(TimeSpan.FromHours(1)));
        pauseMenu.DropDownItems.Add("暂停 2 小时", null, (_, _) => PauseFor(TimeSpan.FromHours(2)));
        pauseMenu.DropDownItems.Add("暂停直至手动恢复", null, (_, _) => PauseFor(null));
        pauseMenu.DropDownItems.Add(new ToolStripSeparator());
        pauseMenu.DropDownItems.Add(_resumeItem);
        return pauseMenu;
    }

    private void PauseFor(TimeSpan? duration)
    {
        CloseEyeBreak();
        _scheduler.PauseFor(duration, DateTimeOffset.Now);
        RefreshMenuAndTooltip();
    }

    private void ResumeReminders()
    {
        _scheduler.Resume();
        RefreshMenuAndTooltip();
    }

    private void ApplyNewSettings(AppSettings updated)
    {
        updated.Normalize();
        if (_activePopup is { } popup && (_isTestPopup || !updated.GetSchedules().Contains(popup.Type)
            || updated.IntervalMinutes(popup.Type) != _scheduler.Settings.IntervalMinutes(popup.Type)))
        {
            popup.ResolveAndClose(PopupOutcome.Dismissed);
        }
        _state.Settings = updated;
        _scheduler.UpdateSettings(updated);
        BuildScheduleMenus();
        SaveState();
        RefreshMenuAndTooltip();
    }

    private void TriggerTestPopup(ReminderType type)
    {
        if (_activePopup is not null && !_isTestPopup)
        {
            ShowBalloonTip("正在提醒", "请先处理当前提醒，再测试浮窗。");
            return;
        }

        var ev = ReminderEvent.Create(type);
        ShowPopup(ev with { Title = ev.Title + "（测试）" }, isTest: true);
    }

    private void OnTick(object? sender, EventArgs e)
    {
        var now = DateTimeOffset.Now;
        var idle = SystemMonitor.GetIdleDuration();
        var isFullscreen = SystemMonitor.IsForegroundWindowFullscreen();

        var dueEvents = _scheduler.Tick(now, idle, isFullscreen, _isSessionLocked, canShowReminder: _activePopup is null);
        foreach (var ev in dueEvents)
        {
            ShowPopup(ev, isTest: false);
        }

        if (now.Second % 5 == 0)
        {
            RefreshMenuAndTooltip();
        }
    }

    private void CloseEyeBreak()
    {
        if (_activePopup?.Type.HasFlag(ReminderType.EyeBreak) == true)
        {
            _activePopup.ResolveAndClose(PopupOutcome.Dismissed);
        }
    }

    private void ShowPopup(ReminderEvent ev, bool isTest)
    {
        _activePopup?.ResolveAndClose(PopupOutcome.Dismissed);

        if (_scheduler.Settings.PlaySound)
        {
            _ = ReminderChime.PlayAsync(_scheduler.Settings.SoundName);
        }

        var popup = new ReminderPopupWindow(
            ev,
            _scheduler.Settings.SnoozeMinutes,
            _scheduler.Settings.PopupDurationSeconds,
            outcome =>
            {
                if (!isTest)
                {
                    var now = DateTimeOffset.Now;
                    switch (outcome)
                    {
                        case PopupOutcome.Completed:
                            _scheduler.CompleteReminder(ev.Type, now);
                            SaveState();
                            break;
                        case PopupOutcome.Snoozed:
                            _scheduler.SnoozeReminder(ev.Type);
                            break;
                        default:
                            _scheduler.DismissReminder(ev.Type);
                            break;
                    }
                }

                if (ev.Type.HasFlag(ReminderType.EyeBreak) && outcome == PopupOutcome.Completed && _scheduler.Settings.PlaySound)
                {
                    _ = ReminderChime.PlayAsync(_scheduler.Settings.SoundName);
                }

                RefreshMenuAndTooltip();
            });

        _activePopup = popup;
        _isTestPopup = isTest;
        popup.Closed += (_, _) =>
        {
            if (ReferenceEquals(_activePopup, popup))
            {
                _activePopup = null;
            }
        };
        popup.Show();
    }

    private void RefreshMenuAndTooltip()
    {
        var snap = _scheduler.GetSnapshot(DateTimeOffset.Now);

        for (var i = 0; i < _statusItems.Count; i++)
        {
            var item = _statusItems[i];
            item.Visible = i < snap.Countdowns.Count;
            if (i >= snap.Countdowns.Count) continue;
            var countdown = snap.Countdowns[i];
            item.Text = $"{countdown.Type.Label()}  {FormatDuration(countdown.Remaining)}";
        }

        _statsStatusItem.Text = $"今日: 喝水 {snap.TodayWaterCount} 次 · 起身 {snap.TodayStandCount} 次 · 远眺 {snap.TodayEyeBreakCount} 次";
        _resumeItem.Enabled = snap.IsPaused;

        string tooltip;
        if (snap.IsPaused)
        {
            tooltip = snap.PausedUntil.HasValue
                ? $"提醒已暂停至 {snap.PausedUntil.Value.LocalDateTime:HH:mm}"
                : "提醒已暂停";
        }
        else if (snap.IsOutsideWorkHours)
        {
            tooltip = "当前处于非提醒时段";
        }
        else
        {
            tooltip = snap.Countdowns.Count == 0
                ? "当前未开启任何提醒"
                : string.Join(" | ", snap.Countdowns.Select(c => $"{c.Type.Label()} {Math.Ceiling(c.Remaining.TotalMinutes)} 分钟"));
        }

        // NotifyIcon.Text has a hard 63-char limit on older Windows / 127-char limit on Win10+.
        _trayIcon.Text = tooltip.Length > 63 ? tooltip[..63] : tooltip;
    }

    private static string FormatDuration(TimeSpan ts)
    {
        if (ts < TimeSpan.Zero) ts = TimeSpan.Zero;
        return $"{(int)ts.TotalMinutes:D2}分{ts.Seconds:D2}秒";
    }

    private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason == SessionSwitchReason.SessionLock)
        {
            _isSessionLocked = true;
            _tickTimer.Dispatcher.BeginInvoke(CloseEyeBreak);
        }
        else if (e.Reason == SessionSwitchReason.SessionUnlock)
        {
            _isSessionLocked = false;
        }
    }

    private void SaveState()
    {
        try
        {
            _store.Save(_state);
        }
        catch
        {
            // Keep running even if disk write temporarily fails.
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _tickTimer.Stop();
        SystemEvents.SessionSwitch -= OnSessionSwitch;

        _activePopup?.Close();
        _settingsWindow?.Close();

        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _icon.Dispose();
        SaveState();
    }
}

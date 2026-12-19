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

    private readonly ToolStripMenuItem _waterStatusItem;
    private readonly ToolStripMenuItem _standStatusItem;
    private readonly ToolStripMenuItem _combinedStatusItem;
    private readonly ToolStripMenuItem _statsStatusItem;
    private readonly ToolStripMenuItem _pauseMenuItem;
    private readonly ToolStripMenuItem _resumeItem;

    private ReminderPopupWindow? _activePopup;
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

        _waterStatusItem = new ToolStripMenuItem("💧 喝水: --") { Enabled = false };
        _standStatusItem = new ToolStripMenuItem("🚶 久坐: --") { Enabled = false };
        _combinedStatusItem = new ToolStripMenuItem("💧🚶 同时: --") { Enabled = false };
        _statsStatusItem = new ToolStripMenuItem("今日: 喝水 0 次 · 起身 0 次") { Enabled = false };
        _resumeItem = new ToolStripMenuItem("恢复提醒", null, (_, _) => ResumeReminders());
        _pauseMenuItem = BuildPauseMenu();

        var menu = BuildContextMenu();
        _trayIcon = new NotifyIcon
        {
            Icon = _icon,
            Visible = true,
            Text = "喝水与防久坐提醒",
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
        menu.Items.Add(_waterStatusItem);
        menu.Items.Add(_standStatusItem);
        menu.Items.Add(_combinedStatusItem);
        menu.Items.Add(_statsStatusItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("立即测试喝水提醒", null, (_, _) => TriggerTestPopup(ReminderType.Water)));
        menu.Items.Add(new ToolStripMenuItem("立即测试久坐提醒", null, (_, _) => TriggerTestPopup(ReminderType.Stand)));
        menu.Items.Add(new ToolStripMenuItem("立即测试同时提醒（喝水+起立）", null, (_, _) => TriggerTestPopup(ReminderType.Both)));
        menu.Items.Add(_pauseMenuItem);

        var resetMenu = new ToolStripMenuItem("重置计时");
        resetMenu.DropDownItems.Add("重置喝水计时", null, (_, _) =>
        {
            _scheduler.ResetTimer(ReminderType.Water);
            RefreshMenuAndTooltip();
        });
        resetMenu.DropDownItems.Add("重置久坐计时", null, (_, _) =>
        {
            _scheduler.ResetTimer(ReminderType.Stand);
            RefreshMenuAndTooltip();
        });
        resetMenu.DropDownItems.Add("重置同时提醒计时", null, (_, _) =>
        {
            _scheduler.ResetTimer(ReminderType.Both);
            RefreshMenuAndTooltip();
        });
        menu.Items.Add(resetMenu);

        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("设置...", null, (_, _) => ShowSettings()));
        menu.Items.Add(new ToolStripMenuItem("退出", null, (_, _) => System.Windows.Application.Current.Shutdown()));
        return menu;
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
        _state.Settings = updated;
        _scheduler.UpdateSettings(updated);
        SaveState();
        RefreshMenuAndTooltip();
    }

    private void TriggerTestPopup(ReminderType type)
    {
        var ev = type switch
        {
            ReminderType.Water => new ReminderEvent(ReminderType.Water, "该喝口水啦（测试）", "喝几口温水，无焦点浮窗不会打断当前操作。", "我已喝水"),
            ReminderType.Stand => new ReminderEvent(ReminderType.Stand, "起身活动一下（测试）", "站起来伸展 1–2 分钟，全屏看视频时也会正常弹出。", "我已起身活动"),
            _ => new ReminderEvent(ReminderType.Both, "该喝水并起身活动啦（测试）", "站起来伸展 1–2 分钟，顺便喝几口温水补充水分。", "我已喝水并起身")
        };

        ShowPopup(ev, isTest: true);
    }

    private void OnTick(object? sender, EventArgs e)
    {
        var now = DateTimeOffset.Now;
        var idle = SystemMonitor.GetIdleDuration();
        var isFullscreen = SystemMonitor.IsForegroundWindowFullscreen();

        var dueEvents = _scheduler.Tick(now, idle, isFullscreen, _isSessionLocked);
        foreach (var ev in dueEvents)
        {
            ShowPopup(ev, isTest: false);
        }

        if (now.Second % 5 == 0)
        {
            RefreshMenuAndTooltip();
        }
    }

    private void ShowPopup(ReminderEvent ev, bool isTest)
    {
        _activePopup?.ResolveAndClose(PopupOutcome.Dismissed);

        if (_scheduler.Settings.PlaySound)
        {
            _ = ReminderChime.PlayAsync(_scheduler.Settings.SoundName);
        }

        ReminderPopupWindow? popup = null;
        popup = new ReminderPopupWindow(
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
                else if (outcome == PopupOutcome.Completed)
                {
                    _scheduler.CompleteReminder(ev.Type, DateTimeOffset.Now);
                    SaveState();
                }

                if (ReferenceEquals(_activePopup, popup))
                {
                    _activePopup = null;
                }

                RefreshMenuAndTooltip();
            });

        _activePopup = popup;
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

        _waterStatusItem.Text = snap.WaterRemaining.HasValue
            ? $"💧 喝水倒计时: {FormatDuration(snap.WaterRemaining.Value)}"
            : "💧 喝水提醒: 已关闭";

        _standStatusItem.Text = snap.StandRemaining.HasValue
            ? $"🚶 久坐倒计时: {FormatDuration(snap.StandRemaining.Value)}"
            : "🚶 久坐提醒: 已关闭";

        _combinedStatusItem.Text = snap.CombinedRemaining.HasValue
            ? $"💧🚶 同时提醒倒计时: {FormatDuration(snap.CombinedRemaining.Value)}"
            : "💧🚶 同时提醒: 已关闭";

        _statsStatusItem.Text = $"今日: 喝水 {snap.TodayWaterCount} 次 · 起身 {snap.TodayStandCount} 次";
        _resumeItem.Enabled = snap.IsPaused;

        string tooltip;
        if (snap.IsPaused)
        {
            tooltip = snap.PausedUntil.HasValue
                ? $"喝水久坐提醒 - 已暂停至 {snap.PausedUntil.Value.LocalDateTime:HH:mm}"
                : "喝水久坐提醒 - 已暂停";
        }
        else if (snap.IsOutsideWorkHours)
        {
            tooltip = "喝水久坐提醒 - 非提醒时段";
        }
        else
        {
            var items = new List<string>(3);
            if (snap.WaterRemaining.HasValue) items.Add($"水{(int)Math.Ceiling(snap.WaterRemaining.Value.TotalMinutes)}m");
            if (snap.StandRemaining.HasValue) items.Add($"坐{(int)Math.Ceiling(snap.StandRemaining.Value.TotalMinutes)}m");
            if (snap.CombinedRemaining.HasValue) items.Add($"双{(int)Math.Ceiling(snap.CombinedRemaining.Value.TotalMinutes)}m");
            tooltip = items.Count > 0 ? string.Join(" | ", items) : "喝水久坐提醒 - 未开启";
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

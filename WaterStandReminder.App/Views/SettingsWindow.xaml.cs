using System.Globalization;
using System.Windows;
using System.Windows.Threading;
using WaterStandReminder.App.Services;
using WaterStandReminder.Core;
using MessageBox = System.Windows.MessageBox;

namespace WaterStandReminder.App.Views;

public partial class SettingsWindow : Window
{
    private readonly Func<ReminderSnapshot> _getSnapshot;
    private readonly Action<AppSettings> _onSave;
    private readonly Action<ReminderType, double> _onTestPopup;
    private readonly DispatcherTimer _refreshTimer;

    private sealed record Mode(ReminderType Group, string Label);

    private sealed class ScheduleRow(ReminderType type, int minutes)
    {
        public ReminderType Type { get; } = type;
        public string Label => Type.Label();
        public string PreviewLabel => $"测试{Label}";
        public string IntervalLabel => $"{Label}间隔（分钟）";
        public string Minutes { get; set; } = minutes.ToString(CultureInfo.InvariantCulture);
    }

    private readonly AppSettings _draft;
    private readonly Dictionary<ReminderType, ScheduleRow> _rows = new();

    public SettingsWindow(
        AppSettings currentSettings,
        Func<ReminderSnapshot> getSnapshot,
        Action<AppSettings> onSave,
        Action<ReminderType, double> onTestPopup)
    {
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height - 16;

        _getSnapshot = getSnapshot;
        _onSave = onSave;
        _onTestPopup = onTestPopup;

        _draft = currentSettings.Clone();
        LoadFromSettings(_draft);
        foreach (var check in new[] { EnableWaterCheck, EnableStandCheck, EnableEyeBreakCheck })
        {
            check.Checked += Activities_Changed;
            check.Unchecked += Activities_Changed;
        }
        RefreshSummary();

        _refreshTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _refreshTimer.Tick += (_, _) => RefreshSummary();
        _refreshTimer.Start();

        Closed += (_, _) => _refreshTimer.Stop();
    }

    private void LoadFromSettings(AppSettings s)
    {
        EnableWaterCheck.IsChecked = s.EnableWaterReminder;
        EnableStandCheck.IsChecked = s.EnableStandReminder;
        EnableEyeBreakCheck.IsChecked = s.EnableEyeBreakReminder;
        RefreshModes();

        PopupDurationBox.Text = s.PopupDurationSeconds.ToString(CultureInfo.InvariantCulture);
        SnoozeMinutesBox.Text = s.SnoozeMinutes.ToString(CultureInfo.InvariantCulture);
        IdleResetBox.Text = s.IdleResetMinutes.ToString(CultureInfo.InvariantCulture);

        KeepFullscreenCheck.IsChecked = s.KeepCountingDuringFullscreen;
        PlaySoundCheck.IsChecked = s.PlaySound;
        ToneCombo.ItemsSource = ReminderChime.Tones;
        ToneCombo.SelectedValue = ReminderChime.Resolve(s.SoundName);

        WorkHoursCheck.IsChecked = s.WorkHoursEnabled;
        WorkStartBox.Text = $"{s.WorkStartHour:D2}:{s.WorkStartMinute:D2}";
        WorkEndBox.Text = $"{s.WorkEndHour:D2}:{s.WorkEndMinute:D2}";

        LaunchAtStartupCheck.IsChecked = s.LaunchAtStartup || StartupManager.IsEnabled();
    }

    private void RefreshSummary()
    {
        var snap = _getSnapshot();

        if (snap.IsPaused)
        {
            CountdownBannerText.Text = snap.PausedUntil.HasValue
                ? $"当前已暂停提醒（将于 {snap.PausedUntil.Value.LocalDateTime:HH:mm} 自动恢复）"
                : "当前已手动暂停提醒";
            return;
        }

        if (snap.IsOutsideWorkHours)
        {
            CountdownBannerText.Text = "当前处于非提醒时段";
            return;
        }

        CountdownBannerText.Text = snap.Countdowns.Count > 0
            ? "当前倒计时：" + string.Join("  |  ", snap.Countdowns.Select(c => $"{c.Type.Label()} {FormatCountdown(c.Remaining)}"))
            : "当前未开启任何提醒";
    }

    private static string FormatCountdown(TimeSpan ts)
    {
        if (ts < TimeSpan.Zero) ts = TimeSpan.Zero;
        return $"{(int)ts.TotalMinutes:D2}:{ts.Seconds:D2}";
    }

    private async void PreviewSound_Click(object sender, RoutedEventArgs e)
    {
        PreviewSoundButton.IsEnabled = false;
        try
        {
            await ReminderChime.PlayAsync((string)ToneCombo.SelectedValue);
        }
        finally
        {
            PreviewSoundButton.IsEnabled = true;
        }
    }

    private void Activities_Changed(object sender, RoutedEventArgs e)
    {
        _draft.EnableWaterReminder = EnableWaterCheck.IsChecked == true;
        _draft.EnableStandReminder = EnableStandCheck.IsChecked == true;
        _draft.EnableEyeBreakReminder = EnableEyeBreakCheck.IsChecked == true;
        RefreshModes();
    }

    private void RefreshModes()
    {
        var enabled = _draft.EnabledTypes;
        var selected = _draft.CombinedTypes & enabled;
        var modes = new List<Mode>();
        if (enabled.IsGroup())
        {
            modes.Add(new(ReminderType.None, "分开提醒"));
            modes.Add(new(enabled, "全部同时提醒"));
            if (enabled == ReminderType.All)
            {
                foreach (var pair in new[] { ReminderType.WaterStand, ReminderType.WaterEye, ReminderType.StandEye })
                    modes.Add(new(pair, $"{pair.Label()} 同时提醒，{(enabled ^ pair).Label()}单独提醒"));
            }
        }
        else
        {
            modes.Add(new(ReminderType.None, enabled == ReminderType.None ? "未开启提醒" : "单独提醒"));
        }

        ModeCombo.IsEnabled = modes.Count > 1;
        ModeCombo.ItemsSource = modes;
        ModeCombo.SelectedValue = selected.IsGroup() ? selected : ReminderType.None;
    }

    private void ModeCombo_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (ModeCombo.SelectedItem is Mode mode)
        {
            _draft.CombinedTypes = mode.Group;
            RefreshSchedules();
        }
    }

    private void RefreshSchedules()
    {
        var rows = new List<ScheduleRow>();
        foreach (var type in _draft.GetSchedules())
        {
            if (!_rows.TryGetValue(type, out var row))
            {
                row = new ScheduleRow(type, _draft.IntervalMinutes(type));
                _rows.Add(type, row);
            }
            rows.Add(row);
        }
        Schedules.ItemsSource = rows;
        ScheduleHint.Text = rows.Count switch
        {
            0 => "保存后将关闭所有提醒。",
            _ when _draft.CombinedTypes.HasFlag(ReminderType.EyeBreak) => "同一组只弹一次，远眺 20 秒后浮窗自动关闭。",
            _ when _draft.EnableEyeBreakReminder => "远眺时看向 6 米外的物体，让双眼休息 20 秒。",
            1 => "提醒间隔可设为 1–480 分钟。",
            _ => "各自计时，同一时间到期也会分别弹出。"
        };
    }

    private void TestSchedule_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: ScheduleRow row } && TryReadPopupSeconds(out var seconds))
            _onTestPopup(row.Type, seconds);
    }

    private bool TryReadPopupSeconds(out double seconds)
    {
        if (AppSettings.TryParsePopupSeconds(PopupDurationBox.Text, out seconds)) return true;

        MessageBox.Show(this, "浮窗时长请填写 0.1 到 60 之间的秒数，例如 0.5 或 1.25。",
            "输入校验", MessageBoxButton.OK, MessageBoxImage.Warning);
        PopupDurationBox.Focus();
        PopupDurationBox.SelectAll();
        return false;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        foreach (var type in _draft.GetSchedules())
        {
            if (!TryParsePositiveInt(_rows[type].Minutes, 1, 480, type.Label() + "间隔", out var minutes))
                return;
            switch (type)
            {
                case ReminderType.Water: _draft.WaterIntervalMinutes = minutes; break;
                case ReminderType.Stand: _draft.StandIntervalMinutes = minutes; break;
                case ReminderType.EyeBreak: _draft.EyeBreakIntervalMinutes = minutes; break;
                default: _draft.CombinedIntervalMinutes = minutes; break;
            }
        }

        if (!TryReadPopupSeconds(out var popupSec) ||
            !TryParsePositiveInt(SnoozeMinutesBox.Text, 1, 60, "延后时间", out var snoozeMin) ||
            !TryParsePositiveInt(IdleResetBox.Text, 0, 120, "无操作重置时间", out var idleMin))
        {
            return;
        }

        if (!TryParseTime(WorkStartBox.Text, out var startHour, out var startMinute) ||
            !TryParseTime(WorkEndBox.Text, out var endHour, out var endMinute))
        {
            MessageBox.Show(this, "工作时段格式请填写为 HH:mm，例如 09:00。", "格式提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var updated = _draft;
        updated.PopupDurationSeconds = popupSec;
        updated.SnoozeMinutes = snoozeMin;
        updated.IdleResetMinutes = idleMin;
        updated.KeepCountingDuringFullscreen = KeepFullscreenCheck.IsChecked == true;
        updated.PlaySound = PlaySoundCheck.IsChecked == true;
        updated.SoundName = (string)ToneCombo.SelectedValue;
        updated.WorkHoursEnabled = WorkHoursCheck.IsChecked == true;
        updated.WorkStartHour = startHour;
        updated.WorkStartMinute = startMinute;
        updated.WorkEndHour = endHour;
        updated.WorkEndMinute = endMinute;
        updated.LaunchAtStartup = LaunchAtStartupCheck.IsChecked == true;

        var startupResult = StartupManager.SetEnabled(updated.LaunchAtStartup);
        if (!startupResult.Success && !string.IsNullOrEmpty(startupResult.ErrorMessage))
        {
            MessageBox.Show(this, startupResult.ErrorMessage, "开机自启动提示", MessageBoxButton.OK, MessageBoxImage.Information);
            if (updated.LaunchAtStartup)
            {
                updated.LaunchAtStartup = StartupManager.IsEnabled();
            }
        }

        _onSave(updated);
        Close();
    }

    private bool TryParsePositiveInt(string text, int min, int max, string fieldName, out int value)
    {
        if (!int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value) ||
            value < min || value > max)
        {
            MessageBox.Show(this, $"{fieldName}需为 {min} 到 {max} 之间的整数。", "输入校验", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        return true;
    }

    private static bool TryParseTime(string text, out int hour, out int minute)
    {
        hour = 0;
        minute = 0;
        if (TimeOnly.TryParseExact(text.Trim(), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ||
            TimeOnly.TryParseExact(text.Trim(), "H:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed))
        {
            hour = parsed.Hour;
            minute = parsed.Minute;
            return true;
        }

        return false;
    }
}

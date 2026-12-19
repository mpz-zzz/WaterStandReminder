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
    private readonly Action<ReminderType> _onTestPopup;
    private readonly DispatcherTimer _refreshTimer;

    public SettingsWindow(
        AppSettings currentSettings,
        Func<ReminderSnapshot> getSnapshot,
        Action<AppSettings> onSave,
        Action<ReminderType> onTestPopup)
    {
        InitializeComponent();

        _getSnapshot = getSnapshot;
        _onSave = onSave;
        _onTestPopup = onTestPopup;

        LoadFromSettings(currentSettings);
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
        WaterIntervalBox.Text = s.WaterIntervalMinutes.ToString(CultureInfo.InvariantCulture);

        EnableStandCheck.IsChecked = s.EnableStandReminder;
        StandIntervalBox.Text = s.StandIntervalMinutes.ToString(CultureInfo.InvariantCulture);

        EnableCombinedCheck.IsChecked = s.EnableCombinedReminder;
        CombinedIntervalBox.Text = s.CombinedIntervalMinutes.ToString(CultureInfo.InvariantCulture);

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
        StatsBannerText.Text = $"今日完成：喝水 {snap.TodayWaterCount} 次 · 起身活动 {snap.TodayStandCount} 次";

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

        var parts = new List<string>(3);
        if (snap.WaterRemaining.HasValue)
        {
            parts.Add($"喝水 {FormatCountdown(snap.WaterRemaining.Value)}");
        }
        if (snap.StandRemaining.HasValue)
        {
            parts.Add($"起身 {FormatCountdown(snap.StandRemaining.Value)}");
        }
        if (snap.CombinedRemaining.HasValue)
        {
            parts.Add($"同时 {FormatCountdown(snap.CombinedRemaining.Value)}");
        }

        CountdownBannerText.Text = parts.Count > 0
            ? $"距离下次提醒：{string.Join("  |  ", parts)}"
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

    private void TestWater_Click(object sender, RoutedEventArgs e)
        => _onTestPopup(ReminderType.Water);

    private void TestStand_Click(object sender, RoutedEventArgs e)
        => _onTestPopup(ReminderType.Stand);

    private void TestBoth_Click(object sender, RoutedEventArgs e)
        => _onTestPopup(ReminderType.Both);

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!TryParsePositiveInt(WaterIntervalBox.Text, 1, 480, "喝水间隔", out var waterMin) ||
            !TryParsePositiveInt(StandIntervalBox.Text, 1, 480, "久坐间隔", out var standMin) ||
            !TryParsePositiveInt(CombinedIntervalBox.Text, 1, 480, "同时提醒间隔", out var combinedMin) ||
            !TryParsePositiveInt(PopupDurationBox.Text, 3, 60, "浮窗停留时长", out var popupSec) ||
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

        var updated = new AppSettings
        {
            EnableWaterReminder = EnableWaterCheck.IsChecked == true,
            WaterIntervalMinutes = waterMin,
            EnableStandReminder = EnableStandCheck.IsChecked == true,
            StandIntervalMinutes = standMin,
            EnableCombinedReminder = EnableCombinedCheck.IsChecked == true,
            CombinedIntervalMinutes = combinedMin,
            PopupDurationSeconds = popupSec,
            SnoozeMinutes = snoozeMin,
            IdleResetMinutes = idleMin,
            KeepCountingDuringFullscreen = KeepFullscreenCheck.IsChecked == true,
            PlaySound = PlaySoundCheck.IsChecked == true,
            SoundName = (string)ToneCombo.SelectedValue,
            WorkHoursEnabled = WorkHoursCheck.IsChecked == true,
            WorkStartHour = startHour,
            WorkStartMinute = startMinute,
            WorkEndHour = endHour,
            WorkEndMinute = endMinute,
            LaunchAtStartup = LaunchAtStartupCheck.IsChecked == true
        };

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

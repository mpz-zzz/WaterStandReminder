using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using WaterStandReminder.App.Services;
using WaterStandReminder.Core;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using Screen = System.Windows.Forms.Screen;

namespace WaterStandReminder.App.Views;

public enum PopupOutcome
{
    Dismissed,
    Completed,
    Snoozed
}

public partial class ReminderPopupWindow : Window
{
    private readonly ReminderEvent _reminder;
    private readonly int _durationSeconds;
    private readonly DispatcherTimer _autoCloseTimer;
    private readonly Action<PopupOutcome> _onResolved;

    private TimeSpan _remaining;
    private bool _isHovered;
    private bool _isResolved;
    private bool _isClosingAnimated;

    public ReminderPopupWindow(
        ReminderEvent reminder,
        int snoozeMinutes,
        int durationSeconds,
        Action<PopupOutcome> onResolved)
    {
        InitializeComponent();

        _reminder = reminder;
        _durationSeconds = Math.Clamp(durationSeconds, 3, 60);
        _remaining = TimeSpan.FromSeconds(_durationSeconds);
        _onResolved = onResolved;

        ApplyVisualTheme(reminder, snoozeMinutes);

        _autoCloseTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(50)
        };
        _autoCloseTimer.Tick += AutoCloseTimer_Tick;

        Loaded += ReminderPopupWindow_Loaded;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        // Prevent this window from ever taking focus or appearing in Alt+Tab.
        var exStyle = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
        exStyle |= NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW;
        NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE, new IntPtr(exStyle));

        HwndSource.FromHwnd(hwnd)?.AddHook(WndProc);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_MOUSEACTIVATE)
        {
            handled = true;
            return new IntPtr(NativeMethods.MA_NOACTIVATE);
        }

        return IntPtr.Zero;
    }

    private void ApplyVisualTheme(ReminderEvent reminder, int snoozeMinutes)
    {
        TitleText.Text = reminder.Title;
        MessageText.Text = reminder.Message;
        CompleteButton.Content = reminder.CompleteActionText;
        SnoozeButton.Content = $"延后 {snoozeMinutes} 分钟";

        switch (reminder.Type)
        {
            case ReminderType.Water:
                IconGlyph.Text = "💧";
                IconGlyph.FontSize = 19;
                IconBadge.Background = CreateBrush(34, 56, 189, 248);
                CompleteButton.Background = CreateBrush(255, 14, 165, 233);
                ProgressFill.Fill = CreateBrush(255, 56, 189, 248);
                break;

            case ReminderType.Stand:
                IconGlyph.Text = "🚶";
                IconGlyph.FontSize = 19;
                IconBadge.Background = CreateBrush(34, 52, 211, 153);
                CompleteButton.Background = CreateBrush(255, 16, 185, 129);
                ProgressFill.Fill = CreateBrush(255, 52, 211, 153);
                break;

            case ReminderType.Both:
                IconGlyph.Text = "💧🚶";
                IconGlyph.FontSize = 13.5;
                IconBadge.Background = CreateBrush(34, 45, 212, 191);
                CompleteButton.Background = CreateBrush(255, 13, 148, 136);
                ProgressFill.Fill = CreateBrush(255, 45, 212, 191);
                break;
        }
    }

    private static Brush CreateBrush(byte a, byte r, byte g, byte b)
        => new SolidColorBrush(Color.FromArgb(a, r, g, b));

    private void ReminderPopupWindow_Loaded(object sender, RoutedEventArgs e)
    {
        PositionOnActiveMonitorBottomRight();
        EnsureTopMostNoActivate();
        PlayShowAnimation();
        _autoCloseTimer.Start();
    }

    private void PositionOnActiveMonitorBottomRight()
    {
        var foreground = NativeMethods.GetForegroundWindow();
        var screen = foreground != IntPtr.Zero
            ? Screen.FromHandle(foreground)
            : Screen.PrimaryScreen ?? Screen.AllScreens[0];

        var workArea = screen.WorkingArea;
        var source = PresentationSource.FromVisual(this);
        var transform = source?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;

        var bottomRightDip = transform.Transform(new System.Windows.Point(workArea.Right, workArea.Bottom));
        const double margin = 12;

        Left = bottomRightDip.X - ActualWidth - margin;
        Top = bottomRightDip.Y - ActualHeight - margin;
    }

    private void EnsureTopMostNoActivate()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        // Re-assert topmost without activating so it floats over fullscreen video windows.
        NativeMethods.SetWindowPos(
            hwnd,
            NativeMethods.HWND_TOPMOST,
            0, 0, 0, 0,
            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
    }

    private void PlayShowAnimation()
    {
        var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        var slide = new DoubleAnimation(16, 0, TimeSpan.FromMilliseconds(220))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };

        RootCard.BeginAnimation(OpacityProperty, fade);
        CardTranslate.BeginAnimation(TranslateTransform.YProperty, slide);
    }

    private void AutoCloseTimer_Tick(object? sender, EventArgs e)
    {
        if (_isHovered || _isClosingAnimated)
        {
            return;
        }

        _remaining -= _autoCloseTimer.Interval;
        if (_remaining <= TimeSpan.Zero)
        {
            ProgressFill.Width = 0;
            ResolveAndClose(PopupOutcome.Dismissed);
            return;
        }

        var ratio = Math.Clamp(_remaining.TotalSeconds / _durationSeconds, 0, 1);
        ProgressFill.Width = Math.Max(0, (ActualWidth - 16) * ratio);
    }

    private void RootCard_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
        => _isHovered = true;

    private void RootCard_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
        => _isHovered = false;

    private void CompleteButton_Click(object sender, RoutedEventArgs e)
        => ResolveAndClose(PopupOutcome.Completed);

    private void SnoozeButton_Click(object sender, RoutedEventArgs e)
        => ResolveAndClose(PopupOutcome.Snoozed);

    private void CloseButton_Click(object sender, RoutedEventArgs e)
        => ResolveAndClose(PopupOutcome.Dismissed);

    public void ResolveAndClose(PopupOutcome outcome)
    {
        if (_isClosingAnimated)
        {
            return;
        }

        _isClosingAnimated = true;
        _autoCloseTimer.Stop();

        if (!_isResolved)
        {
            _isResolved = true;
            _onResolved(outcome);
        }

        var fadeOut = new DoubleAnimation(RootCard.Opacity, 0, TimeSpan.FromMilliseconds(160));
        fadeOut.Completed += (_, _) => Close();
        RootCard.BeginAnimation(OpacityProperty, fadeOut);
    }
}

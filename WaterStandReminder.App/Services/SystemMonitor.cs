using System.Runtime.InteropServices;

namespace WaterStandReminder.App.Services;

internal static class SystemMonitor
{
    private static readonly int CurrentProcessId = Environment.ProcessId;

    public static TimeSpan GetIdleDuration()
    {
        var info = new NativeMethods.LASTINPUTINFO
        {
            cbSize = (uint)Marshal.SizeOf<NativeMethods.LASTINPUTINFO>()
        };

        if (!NativeMethods.GetLastInputInfo(ref info))
        {
            return TimeSpan.Zero;
        }

        uint elapsedMs = unchecked((uint)Environment.TickCount - info.dwTime);
        return TimeSpan.FromMilliseconds(elapsedMs);
    }

    public static bool IsForegroundWindowFullscreen()
    {
        var hwnd = NativeMethods.GetForegroundWindow();
        if (hwnd == IntPtr.Zero ||
            hwnd == NativeMethods.GetShellWindow() ||
            hwnd == NativeMethods.GetDesktopWindow())
        {
            return false;
        }

        if (!NativeMethods.IsWindowVisible(hwnd) || NativeMethods.IsIconic(hwnd))
        {
            return false;
        }

        NativeMethods.GetWindowThreadProcessId(hwnd, out var pid);
        if (pid == CurrentProcessId)
        {
            return false;
        }

        if (!TryGetWindowBounds(hwnd, out var windowRect))
        {
            return false;
        }

        var monitor = NativeMethods.MonitorFromWindow(hwnd, NativeMethods.MONITOR_DEFAULTTONEAREST);
        if (monitor == IntPtr.Zero)
        {
            return false;
        }

        var monitorInfo = new NativeMethods.MONITORINFO
        {
            cbSize = Marshal.SizeOf<NativeMethods.MONITORINFO>()
        };
        if (!NativeMethods.GetMonitorInfo(monitor, ref monitorInfo))
        {
            return false;
        }

        var screen = monitorInfo.rcMonitor;
        const int tolerance = 2;
        return windowRect.Left <= screen.Left + tolerance
            && windowRect.Top <= screen.Top + tolerance
            && windowRect.Right >= screen.Right - tolerance
            && windowRect.Bottom >= screen.Bottom - tolerance;
    }

    private static bool TryGetWindowBounds(IntPtr hwnd, out NativeMethods.RECT rect)
    {
        var hr = NativeMethods.DwmGetWindowAttribute(
            hwnd,
            NativeMethods.DWMWA_EXTENDED_FRAME_BOUNDS,
            out rect,
            Marshal.SizeOf<NativeMethods.RECT>());

        if (hr == 0)
        {
            return true;
        }

        return NativeMethods.GetWindowRect(hwnd, out rect);
    }
}

using System.IO;
using Microsoft.Win32;

namespace WaterStandReminder.App.Services;

internal static class StartupManager
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string AppValueName = "WaterStandReminder";

    public static bool IsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
            var value = key?.GetValue(AppValueName) as string;
            return !string.IsNullOrWhiteSpace(value);
        }
        catch
        {
            return false;
        }
    }

    public static (bool Success, string? ErrorMessage) SetEnabled(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true)
                ?? Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);

            if (key is null)
            {
                return (false, "无法打开当前用户的启动项注册表。");
            }

            if (enabled)
            {
                var exePath = Environment.ProcessPath;
                if (string.IsNullOrWhiteSpace(exePath))
                {
                    return (false, "无法定位当前程序路径。");
                }

                // Do not register `dotnet.exe` if someone runs via `dotnet run`.
                if (Path.GetFileName(exePath).Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase))
                {
                    return (false, "当前通过 dotnet CLI 启动，请发布或直接运行 WaterStandReminder.exe 后再开启自启动。");
                }

                key.SetValue(AppValueName, $"\"{exePath}\" --silent");
            }
            else
            {
                key.DeleteValue(AppValueName, throwOnMissingValue: false);
            }

            return (true, null);
        }
        catch (Exception ex)
        {
            return (false, $"设置开机自启动失败: {ex.Message}");
        }
    }
}

using System.IO;
using System.Threading;
using System.Windows;
using WaterStandReminder.App.Services;

namespace WaterStandReminder.App;

public partial class App : System.Windows.Application
{
    private const string MutexName = @"Local\WaterStandReminder_SingleInstance_Mutex";
    private const string ShowSettingsEventName = @"Local\WaterStandReminder_ShowSettings_Event";

    private Mutex? _instanceMutex;
    private EventWaitHandle? _showSettingsEvent;
    private RegisteredWaitHandle? _registeredWait;
    private TrayCoordinator? _coordinator;

    private static void LogError(string context, object exception)
    {
        try
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WaterStandReminder");
            Directory.CreateDirectory(dir);
            File.AppendAllText(
                Path.Combine(dir, "error.log"),
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {context}: {exception}{Environment.NewLine}");
        }
        catch
        {
            // Ignore logging errors.
        }
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += (_, args) =>
        {
            LogError("DispatcherUnhandledException", args.Exception);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            LogError("UnhandledException", args.ExceptionObject);
        };

        base.OnStartup(e);

        _instanceMutex = new Mutex(initiallyOwned: true, MutexName, out var isFirstInstance);
        if (!isFirstInstance)
        {
            // Signal the running instance to open its Settings window, then exit cleanly.
            if (EventWaitHandle.TryOpenExisting(ShowSettingsEventName, out var existingEvent))
            {
                using (existingEvent)
                {
                    existingEvent.Set();
                }
            }

            Shutdown(0);
            return;
        }

        _showSettingsEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowSettingsEventName);
        _registeredWait = ThreadPool.RegisterWaitForSingleObject(
            _showSettingsEvent,
            (_, _) => Dispatcher.BeginInvoke(() => _coordinator?.ShowSettings()),
            state: null,
            millisecondsTimeOutInterval: -1,
            executeOnlyOnce: false);

        _coordinator = new TrayCoordinator();

        var isSilentStartup = e.Args.Any(a => a.Equals("--silent", StringComparison.OrdinalIgnoreCase));
        if (!isSilentStartup)
        {
            // Show the settings/status window on manual launch so double-clicking gives immediate feedback.
            _coordinator.ShowSettings();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _registeredWait?.Unregister(null);
        _showSettingsEvent?.Dispose();
        _coordinator?.Dispose();
        _instanceMutex?.Dispose();
        base.OnExit(e);
    }
}

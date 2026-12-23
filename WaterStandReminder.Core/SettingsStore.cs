using System.Text.Json;

namespace WaterStandReminder.Core;

public sealed class DailyStats
{
    public string Date { get; set; } = DateOnly.FromDateTime(DateTime.Now).ToString("yyyy-MM-dd");
    public int WaterCount { get; set; }
    public int StandCount { get; set; }
    public int EyeBreakCount { get; set; }
}

public sealed class PersistedState
{
    public AppSettings Settings { get; set; } = new();
    public DailyStats Stats { get; set; } = new();
}

public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public string FilePath { get; }

    public SettingsStore(string? filePath = null)
    {
        if (!string.IsNullOrWhiteSpace(filePath))
        {
            FilePath = filePath;
        }
        else
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WaterStandReminder");
            FilePath = Path.Combine(dir, "state.json");
        }
    }

    public PersistedState Load()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return CreateDefaultState();
            }

            var json = File.ReadAllText(FilePath);
            var state = JsonSerializer.Deserialize<PersistedState>(json, JsonOptions);
            if (state is null)
            {
                return CreateDefaultState();
            }

            state.Settings ??= new AppSettings();
            state.Settings.Normalize();
            state.Stats ??= new DailyStats();
            NormalizeStatsDate(state.Stats, DateOnly.FromDateTime(DateTime.Now));
            return state;
        }
        catch
        {
            return CreateDefaultState();
        }
    }

    public void Save(PersistedState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        state.Settings.Normalize();

        var dir = Path.GetDirectoryName(FilePath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var json = JsonSerializer.Serialize(state, JsonOptions);
        var tempPath = FilePath + ".tmp";
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, FilePath, overwrite: true);
    }

    private static PersistedState CreateDefaultState()
    {
        var state = new PersistedState();
        state.Settings.Normalize();
        return state;
    }

    internal static void NormalizeStatsDate(DailyStats stats, DateOnly today)
    {
        var todayText = today.ToString("yyyy-MM-dd");
        if (!string.Equals(stats.Date, todayText, StringComparison.Ordinal))
        {
            stats.Date = todayText;
            stats.WaterCount = 0;
            stats.StandCount = 0;
            stats.EyeBreakCount = 0;
        }
    }
}

using System.Text.Json;

namespace WaterStandReminder.Core;

public sealed class PersistedState
{
    public AppSettings Settings { get; set; } = new();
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
        // Keep first-run preferences separate from defaults for missing legacy fields.
        return new PersistedState
        {
            Settings = new AppSettings
            {
                CombinedTypes = ReminderType.All,
                CombinedIntervalMinutes = 45,
                StandIntervalMinutes = 45,
                PopupDurationSeconds = 1,
                PlaySound = true,
                SoundName = "Wood"
            }
        };
    }
}

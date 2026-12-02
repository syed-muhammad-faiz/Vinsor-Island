using System.Text.Json;
using System.Text.Json.Serialization;
using VinsorIsland.Core.Abstractions;
using VinsorIsland.Core.Diagnostics;
using VinsorIsland.Core.Settings;

namespace VinsorIsland.Settings;

public sealed class SettingsService : ISettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly object _gate = new();
    private AppSettings _current;
    private AppSettings? _pending;
    private System.Threading.Timer? _saveTimer;

    public SettingsService(string? filePath = null)
    {
        FilePath = filePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VinsorIsland", "settings.json");
        _current = Load();
    }

    public AppSettings Current
    {
        get { lock (_gate) return _current; }
    }

    public string FilePath { get; }

    public event EventHandler<AppSettings>? Changed;

    public void Update(Action<AppSettings> mutate)
    {
        AppSettings snapshot;
        lock (_gate)
        {
            mutate(_current);
            _current.Normalize();
            snapshot = _current.Clone();
            _pending = snapshot;
            _saveTimer ??= new System.Threading.Timer(_ => FlushPending(), null,
                System.Threading.Timeout.Infinite, System.Threading.Timeout.Infinite);
            _saveTimer.Change(400, System.Threading.Timeout.Infinite);
        }

        Changed?.Invoke(this, snapshot);
    }

    public void Reset()
    {
        AppSettings snapshot;
        lock (_gate)
        {
            _current = new AppSettings();
            _pending = null;
            snapshot = _current.Clone();
        }
        Save(snapshot);
        Changed?.Invoke(this, snapshot);
    }

    public AppSettings Reload()
    {
        AppSettings snapshot;
        lock (_gate)
        {
            _current = Load();
            snapshot = _current.Clone();
        }
        Changed?.Invoke(this, snapshot);
        return snapshot;
    }

    public void Flush()
    {
        AppSettings? snapshot;
        lock (_gate)
        {
            _saveTimer?.Change(System.Threading.Timeout.Infinite, System.Threading.Timeout.Infinite);
            snapshot = _pending ?? _current.Clone();
            _pending = null;
        }
        Save(snapshot);
    }

    private void FlushPending()
    {
        AppSettings? snapshot;
        lock (_gate)
        {
            snapshot = _pending;
            _pending = null;
        }
        if (snapshot != null) Save(snapshot);
    }

    private AppSettings Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return new AppSettings();
            var json = File.ReadAllText(FilePath);
            var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
            if (loaded == null) return new AppSettings();
            loaded.Normalize();
            return loaded;
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Settings file could not be read, using defaults: {ex.Message}");
            TryBackupCorruptFile();
            return new AppSettings();
        }
    }

    private void Save(AppSettings settings)
    {
        try
        {
            var dir = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var temp = FilePath + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(settings, JsonOptions));
            File.Move(temp, FilePath, true);
        }
        catch (Exception ex)
        {
            AppLog.Error("Failed to persist settings.", ex);
        }
    }

    private void TryBackupCorruptFile()
    {
        try
        {
            if (!File.Exists(FilePath)) return;
            File.Copy(FilePath, FilePath + ".corrupt", true);
        }
        catch
        {
        }
    }
}

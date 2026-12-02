using VinsorIsland.Core.Models;
using VinsorIsland.Core.Settings;

namespace VinsorIsland.Core.Abstractions;

public interface ISettingsService
{
    AppSettings Current { get; }
    string FilePath { get; }
    event EventHandler<AppSettings>? Changed;
    void Update(Action<AppSettings> mutate);
    void Reset();
    AppSettings Reload();
    void Flush();
}

public interface IMediaService : IDisposable
{
    bool IsAvailable { get; }
    MediaInfo? Current { get; }
    IReadOnlyList<MediaInfo> Sessions { get; }
    event EventHandler<MediaInfo?>? MediaChanged;
    event EventHandler? SessionsChanged;
    string PreferredAppId { get; set; }
    Task InitializeAsync();
    Task PlayPauseAsync();
    Task NextAsync();
    Task PreviousAsync();
    Task CycleSessionAsync();
}

public interface ISystemMonitorService : IDisposable
{
    SystemSnapshot Current { get; }
    event EventHandler<SystemSnapshot>? Updated;
    void Start();
    void Stop();
    SystemSnapshot Refresh();
}

public interface IVolumeService : IDisposable
{
    bool IsAvailable { get; }
    VolumeState Current { get; }
    event EventHandler<VolumeState>? VolumeChanged;
    void Start();
    void Stop();
    void SetLevel(double level);
    void ToggleMute();
    void Refresh();
}

public interface IWeatherService : IDisposable
{
    WeatherInfo? Current { get; }
    bool IsAvailable { get; }
    string Location { get; set; }
    event EventHandler<WeatherInfo?>? Updated;
    Task RefreshAsync(bool force = false);
    void Start();
    void Stop();
}

public interface IClipboardService : IDisposable
{
    bool IsMonitoring { get; set; }
    event EventHandler<ClipboardPreviewInfo>? TextCopied;
    void Start();
    void Stop();
}

public interface INotificationService : IDisposable
{
    bool IsSupported { get; }
    bool IsListening { get; }
    bool PreviewsEnabled { get; set; }
    event EventHandler<NotificationInfo>? NotificationArrived;
    event EventHandler? AvailabilityChanged;
    Task InitializeAsync();
    void Start();
    void Stop();
}

public interface IBrightnessService
{
    bool IsSupported { get; }
    int Current { get; }
    event EventHandler<int>? BrightnessChanged;
    Task InitializeAsync();
    void Set(int percent);
}

public interface IConnectivityService : IDisposable
{
    bool WifiAvailable { get; }
    bool BluetoothAvailable { get; }
    bool WifiEnabled { get; }
    bool BluetoothEnabled { get; }
    event EventHandler? StateChanged;
    Task InitializeAsync();
    Task ToggleWifiAsync();
    Task ToggleBluetoothAsync();
}

public interface IFocusTimerService : IDisposable
{
    FocusSnapshot Current { get; }
    bool IsActive { get; }
    event EventHandler<FocusSnapshot>? Updated;
    event EventHandler<FocusSnapshot>? PhaseCompleted;
    void Start();
    void Pause();
    void Resume();
    void Reset();
    void ApplyDurations(int workMinutes, int breakMinutes);
}

public interface IAutoStartService
{
    bool IsEnabled { get; }
    void SetEnabled(bool enabled);
}

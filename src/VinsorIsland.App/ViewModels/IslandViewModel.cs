using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using VinsorIsland.Core.Abstractions;
using VinsorIsland.Core.Diagnostics;
using VinsorIsland.Core.Models;
using VinsorIsland.Core.Mvvm;
using VinsorIsland.Core.Settings;
using VinsorIsland.Services.Weather;
using Application = System.Windows.Application;

namespace VinsorIsland.App.ViewModels;

public sealed class IslandViewModel : ObservableObject, IDisposable
{
    private static readonly TimeSpan NotificationDuration = TimeSpan.FromSeconds(5.2);
    private static readonly TimeSpan MusicDuration = TimeSpan.FromSeconds(6.5);
    private static readonly TimeSpan VolumeDuration = TimeSpan.FromSeconds(2.2);
    private static readonly TimeSpan ClipboardDuration = TimeSpan.FromSeconds(3.4);
    private static readonly TimeSpan FocusDuration = TimeSpan.FromSeconds(3.0);

    private readonly ISettingsService _settings;
    private readonly IMediaService _media;
    private readonly ISystemMonitorService _system;
    private readonly IVolumeService _volume;
    private readonly IWeatherService _weather;
    private readonly IClipboardService _clipboard;
    private readonly INotificationService _notifications;
    private readonly IFocusTimerService _focus;
    private readonly IBrightnessService _brightness;
    private readonly IConnectivityService _connectivity;
    private readonly Action _openSettings;
    private readonly Action<string> _openUri;

    private readonly DispatcherTimer _clockTimer;
    private readonly DispatcherTimer _transientTimer;
    private readonly DispatcherTimer _collapseTimer;

    private readonly IslandStatePriority _priority = new();

    private IslandState _baseState = IslandState.Compact;
    private IslandState? _transientState;
    private DateTime _transientUntil;
    private IslandState _effectiveState = IslandState.Compact;
    private bool _hovering;

    private MediaInfo? _mediaInfo;
    private string _mediaTrackKey = "";
    private bool _mediaPrimed;
    private readonly DateTime _startedAt = DateTime.UtcNow;
    private TimeSpan _position;
    private TimeSpan _duration;

    private SystemSnapshot _systemSnapshot = SystemSnapshot.Empty;
    private bool _moduleBattery = true;
    private bool _lowBatteryNotified;

    private bool _volumePrimed;
    private bool _suppressVolumeApply;
    private DateTime _volumeUiUntil;
    private double _volumeValue;
    private string _volumeText = "—";
    private double _brightnessValue;
    private int _brightnessInt = 50;

    private bool _hasClipboard;
    private string _clipboardPreview = "";
    private string _clipboardMeta = "";

    private NotificationInfo? _lastNotification;

    private string _notificationApp = "";
    private string _notificationTitle = "";
    private string _notificationBody = "";
    private string _notificationGlyph = "\uE7E7";
    private string _notificationTimeText = "";

    private FocusSnapshot _focusSnapshot = FocusSnapshot.Idle;
    private WeatherInfo? _weatherInfo;
    private string _lastWeatherLocation = "";
    private string _lastFocusDurations = "";
    private AppSettings _settingsSnapshot;

    public IslandViewModel(
        ISettingsService settings,
        IMediaService media,
        ISystemMonitorService system,
        IVolumeService volume,
        IWeatherService weather,
        IClipboardService clipboard,
        INotificationService notifications,
        IFocusTimerService focus,
        IBrightnessService brightness,
        IConnectivityService connectivity,
        Action openSettings,
        Action<string> openUri)
    {
        _settings = settings;
        _media = media;
        _system = system;
        _volume = volume;
        _weather = weather;
        _clipboard = clipboard;
        _notifications = notifications;
        _focus = focus;
        _brightness = brightness;
        _connectivity = connectivity;
        _openSettings = openSettings;
        _openUri = openUri;
        _settingsSnapshot = settings.Current;

        PlayPauseCommand = new RelayCommand(async () => await SafeAsync(_media.PlayPauseAsync));
        NextCommand = new RelayCommand(async () => await SafeAsync(_media.NextAsync));
        PreviousCommand = new RelayCommand(async () => await SafeAsync(_media.PreviousAsync));
        CycleSessionCommand = new RelayCommand(async () =>
        {
            await SafeAsync(_media.CycleSessionAsync);
            var preferred = _media.Current?.AppId;
            if (!string.IsNullOrEmpty(preferred))
            {
                _settings.Update(s => s.PreferredMediaAppId = preferred!);
                _media.PreferredAppId = preferred!;
            }
        });
        MuteCommand = new RelayCommand(() =>
        {
            _volumeUiUntil = DateTime.UtcNow.AddSeconds(1.6);
            _volume.ToggleMute();
        });
        OpenSettingsCommand = new RelayCommand(() => { Collapse(); _openSettings(); });
        OpenSoundSettingsCommand = new RelayCommand(() => _openUri("ms-settings:sound"));
        CollapseCommand = new RelayCommand(Collapse);
        ToggleFocusCommand = new RelayCommand(ToggleFocus);
        ResetFocusCommand = new RelayCommand(() => _focus.Reset());
        ClearClipboardCommand = new RelayCommand(ClearClipboardPreview);
        ToggleWifiCommand = new RelayCommand(async () =>
        {
            // Unpackaged apps cannot always control radios; fall back to Windows settings.
            if (!_connectivity.WifiAvailable)
            {
                _openUri("ms-settings:network-wifi");
                return;
            }
            await SafeAsync(_connectivity.ToggleWifiAsync);
        });
        ToggleBluetoothCommand = new RelayCommand(async () =>
        {
            if (!_connectivity.BluetoothAvailable)
            {
                _openUri("ms-settings:bluetooth");
                return;
            }
            await SafeAsync(_connectivity.ToggleBluetoothAsync);
        });

        _clockTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
        _clockTimer.Tick += (_, _) => OnClockTick();

        _transientTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(200) };
        _transientTimer.Tick += (_, _) => CheckTransient();

        _collapseTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(2600) };
        _collapseTimer.Tick += (_, _) =>
        {
            _collapseTimer.Stop();
            if (_hovering) return;
            if (_baseState == IslandState.Expanded)
            {
                _baseState = IslandState.Compact;
                RecomputeState();
            }
        };

        UpdateClock(force: true);
        ApplySettings(settings.Current);
        LoadInitialState();
        Subscribe();
        _clockTimer.Start();
    }

    public event EventHandler? StateChangedExternally;

    // ------------------------------- Commands -------------------------------
    public RelayCommand PlayPauseCommand { get; }
    public RelayCommand NextCommand { get; }
    public RelayCommand PreviousCommand { get; }
    public RelayCommand CycleSessionCommand { get; }
    public RelayCommand MuteCommand { get; }
    public RelayCommand OpenSettingsCommand { get; }
    public RelayCommand OpenSoundSettingsCommand { get; }
    public RelayCommand CollapseCommand { get; }
    public RelayCommand ToggleFocusCommand { get; }
    public RelayCommand ResetFocusCommand { get; }
    public RelayCommand ClearClipboardCommand { get; }
    public RelayCommand ToggleWifiCommand { get; }
    public RelayCommand ToggleBluetoothCommand { get; }

    // -------------------------------- State --------------------------------
    public IslandState EffectiveState
    {
        get => _effectiveState;
        private set => SetProperty(ref _effectiveState, value);
    }

    public bool IsExpanded => _effectiveState == IslandState.Expanded;

    public string ClockTime { get; private set; } = "";
    public string DayText { get; private set; } = "";
    public string DateText { get; private set; } = "";

    // ------------------------------ Modules -------------------------------
    private bool _showMusic = true;
    private bool _showWeather;
    private bool _showPerformance = true;
    private bool _showFocus = true;
    private bool _showClipboard = true;
    private bool _showNotifications = true;
    private bool _showVolumeOverlay = true;
    private bool _showClock = true;
    private bool _showStatusDot = true;

    public bool ShowMusic { get => _showMusic; private set { if (SetProperty(ref _showMusic, value)) OnPropertyChanged(nameof(ShowMediaChip)); } }
    public bool ShowWeather { get => _showWeather; private set => SetProperty(ref _showWeather, value); }
    public bool ShowPerformance { get => _showPerformance; private set => SetProperty(ref _showPerformance, value); }
    public bool ShowFocus { get => _showFocus; private set => SetProperty(ref _showFocus, value); }
    public bool ShowClipboard { get => _showClipboard; private set => SetProperty(ref _showClipboard, value); }
    public bool ShowClock { get => _showClock; private set => SetProperty(ref _showClock, value); }
    public bool ShowStatusDot { get => _showStatusDot; private set => SetProperty(ref _showStatusDot, value); }

    // ------------------------------- Media --------------------------------
    private string _mediaTitle = "";
    private string _mediaArtist = "";
    private string _mediaAlbum = "";
    private string _mediaAppName = "Media";
    private byte[]? _artworkBytes;
    private bool _isPlaying;
    private bool _hasMedia;
    private bool _hasMultipleSessions;
    private string _positionText = "0:00";
    private string _durationText = "--:--";

    public string MediaTitle { get => _mediaTitle; private set => SetProperty(ref _mediaTitle, value); }
    public string MediaArtist { get => _mediaArtist; private set => SetProperty(ref _mediaArtist, value); }
    public string MediaAlbum { get => _mediaAlbum; private set => SetProperty(ref _mediaAlbum, value); }
    public string MediaAppName { get => _mediaAppName; private set => SetProperty(ref _mediaAppName, value); }
    public byte[]? ArtworkBytes { get => _artworkBytes; private set => SetProperty(ref _artworkBytes, value); }
    public bool IsPlaying { get => _isPlaying; private set { if (SetProperty(ref _isPlaying, value)) OnPropertyChanged(nameof(PlayPauseGlyph), nameof(PlaybackStateText)); } }
    public bool HasMedia { get => _hasMedia; private set { if (SetProperty(ref _hasMedia, value)) OnPropertyChanged(nameof(ShowMediaChip)); } }
    public bool ShowMediaChip => HasMedia && ShowMusic;
    public bool HasMultipleSessions { get => _hasMultipleSessions; private set => SetProperty(ref _hasMultipleSessions, value); }
    public string PositionText { get => _positionText; private set => SetProperty(ref _positionText, value); }
    public string DurationText { get => _durationText; private set => SetProperty(ref _durationText, value); }
    public string PlayPauseGlyph => IsPlaying ? "\uE769" : "\uE768";
    public string PlaybackStateText => IsPlaying ? "Playing" : HasMedia ? "Paused" : "Idle";

    // ------------------------------- System -------------------------------
    private string _cpuText = "—";
    private string _ramText = "—";
    private double _cpuPercent;
    private double _ramPercent;
    private int _batteryPercent = -1;
    private string _batteryText = "—";
    private bool _isCharging;
    private bool _batteryVisible;
    private bool _isInternet = true;
    private string _wifiText = "";
    private bool _wifiAvailable;
    private bool _wifiEnabled;
    private bool _bluetoothAvailable;
    private bool _bluetoothEnabled;

    public string CpuText { get => _cpuText; private set => SetProperty(ref _cpuText, value); }
    public string RamText { get => _ramText; private set => SetProperty(ref _ramText, value); }
    public double CpuPercent { get => _cpuPercent; private set => SetProperty(ref _cpuPercent, value); }
    public double RamPercent { get => _ramPercent; private set => SetProperty(ref _ramPercent, value); }
    public int BatteryPercent { get => _batteryPercent; private set => SetProperty(ref _batteryPercent, value); }
    public string BatteryText { get => _batteryText; private set => SetProperty(ref _batteryText, value); }
    public bool IsCharging { get => _isCharging; private set => SetProperty(ref _isCharging, value); }
    public bool BatteryVisible { get => _batteryVisible; private set => SetProperty(ref _batteryVisible, value); }
    public bool IsInternet { get => _isInternet; private set => SetProperty(ref _isInternet, value); }
    public string WifiText { get => _wifiText; private set => SetProperty(ref _wifiText, value); }
    public bool WifiAvailable { get => _wifiAvailable; private set => SetProperty(ref _wifiAvailable, value); }
    public bool WifiEnabled { get => _wifiEnabled; private set => SetProperty(ref _wifiEnabled, value); }
    public bool BluetoothAvailable { get => _bluetoothAvailable; private set => SetProperty(ref _bluetoothAvailable, value); }
    public bool BluetoothEnabled { get => _bluetoothEnabled; private set => SetProperty(ref _bluetoothEnabled, value); }

    // ------------------------------- Weather ------------------------------
    private string _weatherText = "";
    private string _weatherGlyph = "\uE706";

    public string WeatherText { get => _weatherText; private set => SetProperty(ref _weatherText, value); }
    public string WeatherGlyph { get => _weatherGlyph; private set => SetProperty(ref _weatherGlyph, value); }
    public bool WeatherVisible { get; private set; }

    // ------------------------------- Volume -------------------------------
    public double VolumeValue
    {
        get => _volumeValue;
        set
        {
            if (!SetProperty(ref _volumeValue, value)) return;
            VolumeText = ((int)Math.Round(value)).ToString();
            if (_suppressVolumeApply) return;
            // Changes made from the island's own slider must not pop the volume overlay,
            // which would replace (and shrink) the panel the user is adjusting.
            _volumeUiUntil = DateTime.UtcNow.AddSeconds(1.6);
            _volume.SetLevel(value / 100.0);
        }
    }

    public string VolumeText { get => _volumeText; private set => SetProperty(ref _volumeText, value); }
    public bool IsMuted { get; private set; }
    public string VolumeGlyph => IsMuted || VolumeValue <= 0.5 ? "\uE74F" : "\uE767";
    public string VolumeLabel => IsMuted ? "MUTED" : "VOLUME";

    // ------------------------------ Brightness ----------------------------
    public double BrightnessValue
    {
        get => _brightnessValue;
        set
        {
            if (!SetProperty(ref _brightnessValue, value)) return;
            BrightnessText = ((int)Math.Round(value)).ToString();
            var percent = (int)Math.Round(value);
            if (percent != _brightnessInt)
            {
                _brightnessInt = percent;
                _brightness.Set(percent);
            }
        }
    }

    private string _brightnessText = "";
    public string BrightnessText { get => _brightnessText; private set => SetProperty(ref _brightnessText, value); }
    public bool BrightnessVisible { get; private set; }

    // ------------------------------- Focus --------------------------------
    public string FocusTimeText
    {
        get
        {
            var remaining = _focusSnapshot.Remaining;
            if (remaining < TimeSpan.Zero) remaining = TimeSpan.Zero;
            return remaining.TotalHours >= 1
                ? $"{(int)remaining.TotalHours}:{remaining.Minutes:00}:{remaining.Seconds:00}"
                : $"{remaining.Minutes:00}:{remaining.Seconds:00}";
        }
    }

    public string FocusPhaseLabel => _focusSnapshot.Phase switch
    {
        FocusPhase.Work => "FOCUS",
        FocusPhase.Break => "BREAK",
        _ => "READY"
    };

    public double FocusProgress => _focusSnapshot.Progress;
    public bool IsFocusActive => _focusSnapshot.Phase != FocusPhase.Idle;
    public bool IsFocusRunning => _focusSnapshot.IsRunning;
    public string FocusStartGlyph => _focusSnapshot.IsRunning ? "\uE769" : "\uE768";
    public string FocusSessionsText => _focusSnapshot.CompletedWorkSessions switch
    {
        0 => "No sessions completed",
        1 => "1 session completed",
        var n => $"{n} sessions completed"
    };

    // ------------------------------ Clipboard -----------------------------
    public bool HasClipboard { get => _hasClipboard; private set => SetProperty(ref _hasClipboard, value); }
    public string ClipboardPreview { get => _clipboardPreview; private set => SetProperty(ref _clipboardPreview, value); }
    public string ClipboardMeta { get => _clipboardMeta; private set => SetProperty(ref _clipboardMeta, value); }

    // ---------------------------- Notification ----------------------------
    public string NotificationApp { get => _notificationApp; private set => SetProperty(ref _notificationApp, value); }
    public string NotificationTitle { get => _notificationTitle; private set => SetProperty(ref _notificationTitle, value); }
    public string NotificationBody { get => _notificationBody; private set => SetProperty(ref _notificationBody, value); }
    public string NotificationGlyph { get => _notificationGlyph; private set => SetProperty(ref _notificationGlyph, value); }
    public string NotificationTimeText { get => _notificationTimeText; private set => SetProperty(ref _notificationTimeText, value); }

    public string NotificationSupportText => _notifications.IsSupported
        ? "Windows notification listener is active."
        : "Windows notification listener access is unavailable for this session.";

    // ------------------------------ Public API ----------------------------
    public void NotifyPointerEnter()
    {
        _hovering = true;
        _collapseTimer.Stop();
        if (_baseState == IslandState.Compact)
        {
            _baseState = IslandState.Hover;
            RecomputeState();
        }
    }

    public void NotifyPointerLeave()
    {
        _hovering = false;
        if (_baseState == IslandState.Hover)
        {
            _baseState = IslandState.Compact;
            RecomputeState();
        }
        else if (_baseState == IslandState.Expanded)
        {
            _collapseTimer.Stop();
            _collapseTimer.Start();
        }
    }

    public void ToggleExpanded()
    {
        _collapseTimer.Stop();
        if (_baseState == IslandState.Expanded)
        {
            _baseState = _hovering ? IslandState.Hover : IslandState.Compact;
            ClearTransient();
        }
        else
        {
            _baseState = IslandState.Expanded;
            ClearTransient();
        }
        RecomputeState();
    }

    public void Collapse()
    {
        _baseState = _hovering ? IslandState.Hover : IslandState.Compact;
        ClearTransient();
        RecomputeState();
    }

    public void ShowNotification(NotificationInfo info)
    {
        if (!_showNotifications) return;
        Dispatch(() =>
        {
            _lastNotification = info;
            NotificationApp = string.IsNullOrWhiteSpace(info.AppName) ? "Notification" : info.AppName;
            NotificationTitle = string.IsNullOrWhiteSpace(info.Title) ? info.AppName : info.Title;
            NotificationBody = info.Body;
            NotificationGlyph = string.IsNullOrWhiteSpace(info.Glyph) ? "\uE7E7" : info.Glyph;
            NotificationTimeText = info.Timestamp == default
                ? "now"
                : FormatRelative(info.Timestamp);
            ShowTransient(IslandState.Notification, NotificationDuration, 5);
        });
    }

    public void ShowLocalNotification(string title, string body, string glyph = "\uE946")
    {
        ShowNotification(new NotificationInfo
        {
            AppName = "VINSOR",
            Title = title,
            Body = body,
            Glyph = glyph,
            Timestamp = DateTime.Now
        });
    }

    public void ShowTransient(IslandState state, TimeSpan duration, int priority)
    {
        if (_transientState != null && !_priority.Allows(_transientState.Value, priority)) return;
        _transientState = state;
        _transientUntil = DateTime.UtcNow + duration;
        if (!_transientTimer.IsEnabled) _transientTimer.Start();
        RecomputeState();
    }

    private void CheckTransient()
    {
        if (_transientState == null)
        {
            _transientTimer.Stop();
            return;
        }

        if (DateTime.UtcNow >= _transientUntil)
        {
            ClearTransient();
            RecomputeState();
        }
    }

    private void ClearTransient()
    {
        _transientState = null;
        _transientTimer.Stop();
    }

    private void RecomputeState()
    {
        var next = _transientState ?? _baseState;
        if (next == _effectiveState) return;
        EffectiveState = next;
        OnPropertyChanged(nameof(IsExpanded));
        StateChangedExternally?.Invoke(this, EventArgs.Empty);
    }

    // ------------------------------- Settings -----------------------------
    public void ApplySettings(AppSettings settings)
    {
        _settingsSnapshot = settings.Clone();
        ShowMusic = settings.MusicModule && _media.IsAvailable;
        ShowPerformance = settings.PerformanceModule;
        _moduleBattery = settings.BatteryModule;
        ShowFocus = settings.FocusModule;
        ShowClipboard = settings.ClipboardModule && settings.ClipboardMonitoring;
        _showNotifications = settings.NotificationsModule;
        _showVolumeOverlay = settings.VolumeOverlayModule;
        ShowClock = settings.ClockModule;
        ShowStatusDot = settings.ShowStatusDot;
        WeatherVisible = settings.WeatherModule && _weatherInfo != null;
        OnPropertyChanged(nameof(WeatherVisible));
        if (settings.WeatherModule && _weatherInfo == null) _ = _weather.RefreshAsync(true);

        BatteryVisible = _moduleBattery && _systemSnapshot.HasBattery;
        _clipboard.IsMonitoring = settings.ClipboardModule && settings.ClipboardMonitoring;
        _notifications.PreviewsEnabled = settings.NotificationPreviews;

        var durations = $"{settings.FocusWorkMinutes}/{settings.FocusBreakMinutes}";
        if (durations != _lastFocusDurations)
        {
            _lastFocusDurations = durations;
            _focus.ApplyDurations(settings.FocusWorkMinutes, settings.FocusBreakMinutes);
        }

        if (!string.Equals(_lastWeatherLocation, settings.WeatherLocation, StringComparison.OrdinalIgnoreCase))
        {
            _lastWeatherLocation = settings.WeatherLocation;
            _weather.Location = settings.WeatherLocation;
            if (settings.WeatherModule) _ = _weather.RefreshAsync(true);
        }

        OnPropertyChanged(nameof(ClockTime), nameof(DayText), nameof(DateText));
        UpdateClock(force: true);
    }

    public void RefreshWeather() => _ = _weather.RefreshAsync(true);

    public void ClearClipboardPreview()
    {
        HasClipboard = false;
        ClipboardPreview = "";
        ClipboardMeta = "";
        if (_effectiveState == IslandState.Clipboard) { ClearTransient(); RecomputeState(); }
    }

    // ------------------------------ Internals -----------------------------
    private EventHandler<MediaInfo?>? _onMediaChanged;
    private EventHandler? _onSessionsChanged;
    private EventHandler<SystemSnapshot>? _onSystemUpdated;
    private EventHandler<VolumeState>? _onVolumeChanged;
    private EventHandler<WeatherInfo?>? _onWeatherUpdated;
    private EventHandler<ClipboardPreviewInfo>? _onTextCopied;
    private EventHandler<NotificationInfo>? _onNotification;
    private EventHandler? _onAvailability;
    private EventHandler<FocusSnapshot>? _onFocusUpdated;
    private EventHandler<FocusSnapshot>? _onFocusPhase;
    private EventHandler<int>? _onBrightness;
    private EventHandler? _onConnectivity;

    private void Subscribe()
    {
        _onMediaChanged = (_, info) => Dispatch(() => ApplyMedia(info));
        _onSessionsChanged = (_, _) => Dispatch(UpdateSessionCount);
        _onSystemUpdated = (_, snapshot) => Dispatch(() => ApplySystem(snapshot));
        _onVolumeChanged = (_, state) => Dispatch(() => ApplyVolume(state));
        _onWeatherUpdated = (_, info) => Dispatch(() => ApplyWeather(info));
        _onTextCopied = (_, info) => Dispatch(() => ApplyClipboard(info));
        _onNotification = (_, info) => ShowNotification(info);
        _onAvailability = (_, _) => Dispatch(() => OnPropertyChanged(nameof(NotificationSupportText)));
        _onFocusUpdated = (_, snapshot) => Dispatch(() => ApplyFocus(snapshot));
        _onFocusPhase = (_, snapshot) => Dispatch(() => OnFocusPhaseCompleted(snapshot));
        _onBrightness = (_, value) => Dispatch(() => ApplyBrightness(value));
        _onConnectivity = (_, _) => Dispatch(UpdateConnectivity);

        _media.MediaChanged += _onMediaChanged;
        _media.SessionsChanged += _onSessionsChanged;
        _system.Updated += _onSystemUpdated;
        _volume.VolumeChanged += _onVolumeChanged;
        _weather.Updated += _onWeatherUpdated;
        _clipboard.TextCopied += _onTextCopied;
        _notifications.NotificationArrived += _onNotification;
        _notifications.AvailabilityChanged += _onAvailability;
        _focus.Updated += _onFocusUpdated;
        _focus.PhaseCompleted += _onFocusPhase;
        _brightness.BrightnessChanged += _onBrightness;
        _connectivity.StateChanged += _onConnectivity;
    }

    private void LoadInitialState()
    {
        ApplyMedia(_media.Current, primed: true);
        ApplySystem(_system.Current);
        ApplyVolume(_volume.Current, primed: true);
        ApplyWeather(_weather.Current);
        ApplyFocus(_focus.Current);
        ApplyClipboard(null);
        UpdateSessionCount();
        UpdateConnectivity();

        if (_brightness.IsSupported)
        {
            BrightnessVisible = true;
            _brightnessInt = _brightness.Current;
            _suppressVolumeApply = true;
            BrightnessValue = _brightness.Current;
            _suppressVolumeApply = false;
            BrightnessText = _brightness.Current.ToString();
        }
        else
        {
            BrightnessVisible = false;
        }
    }

    private void ApplyMedia(MediaInfo? info, bool primed = false)
    {
        var wasPrimed = _mediaPrimed;
        _mediaPrimed = true;
        _mediaInfo = info;

        var trackChanged = !string.Equals(info?.TrackKey ?? "", _mediaTrackKey, StringComparison.Ordinal);
        if (trackChanged)
        {
            _mediaTrackKey = info?.TrackKey ?? "";
            ArtworkBytes = info?.Artwork;
            _position = info?.Position ?? TimeSpan.Zero;
            _duration = info?.Duration ?? TimeSpan.Zero;
            UpdateTimelineText();
            if (!primed && wasPrimed && info is { IsPlaying: true } && ShowMusic &&
                _settingsSnapshot.MusicModule && _effectiveState != IslandState.Expanded)
            {
                ShowTransient(IslandState.Music, MusicDuration, 2);
            }
        }

        HasMedia = info != null && info.HasTrack;
        IsPlaying = info?.IsPlaying ?? false;
        MediaTitle = info?.Title ?? "";
        MediaArtist = info?.Artist ?? "";
        MediaAlbum = info?.Album ?? "";
        MediaAppName = info?.AppName ?? "Media";

        if (info != null && info.Duration > TimeSpan.Zero) _duration = info.Duration;
        UpdateTimelineText();
        UpdateSessionCount();
    }

    private void UpdateTimelineText()
    {
        PositionText = FormatTime(_position);
        DurationText = _duration > TimeSpan.Zero ? FormatTime(_duration) : "--:--";
    }

    private void UpdateSessionCount()
    {
        HasMultipleSessions = _media.Sessions.Count > 1;
    }

    private void ApplySystem(SystemSnapshot snapshot)
    {
        _systemSnapshot = snapshot;
        CpuPercent = snapshot.CpuPercent;
        RamPercent = snapshot.MemoryPercent;
        CpuText = $"{snapshot.CpuPercent:0}%";
        RamText = $"{snapshot.MemoryPercent:0}%";
        BatteryPercent = snapshot.BatteryPercent;
        BatteryText = snapshot.HasBattery ? $"{snapshot.BatteryPercent}%" : "";
        IsCharging = snapshot.IsCharging;
        BatteryVisible = _moduleBattery && snapshot.HasBattery;
        IsInternet = snapshot.IsInternetAvailable;
        WifiText = snapshot.IsInternetAvailable
            ? snapshot.IsWifiConnected
                ? string.IsNullOrWhiteSpace(snapshot.WifiName) ? "Wi-Fi" : snapshot.WifiName
                : "Online"
            : "Offline";

        if (snapshot.HasBattery && !snapshot.IsCharging && snapshot.BatteryPercent <= 15 && !_lowBatteryNotified)
        {
            _lowBatteryNotified = true;
            ShowLocalNotification("Battery low", $"{snapshot.BatteryPercent}% remaining — connect a charger.", "\uE83F");
        }
        else if (!snapshot.HasBattery || snapshot.IsCharging || snapshot.BatteryPercent > 25)
        {
            _lowBatteryNotified = false;
        }
    }

    private void ApplyVolume(VolumeState state, bool primed = false)
    {
        if (_volumePrimed && primed) return;
        var shouldNotify = _volumePrimed && !primed;
        _volumePrimed = true;

        IsMuted = state.IsMuted;
        _suppressVolumeApply = true;
        VolumeValue = state.Percent;
        _suppressVolumeApply = false;
        VolumeText = state.Percent.ToString();
        OnPropertyChanged(nameof(VolumeGlyph), nameof(VolumeLabel));

        if (shouldNotify && _showVolumeOverlay && DateTime.UtcNow >= _volumeUiUntil &&
            (DateTime.UtcNow - _startedAt).TotalSeconds > 3)
        {
            ShowTransient(IslandState.Volume, VolumeDuration, 4);
        }
    }

    private void ApplyWeather(WeatherInfo? info)
    {
        _weatherInfo = info;
        if (info == null)
        {
            WeatherText = "";
            WeatherVisible = false;
            OnPropertyChanged(nameof(WeatherVisible));
            return;
        }

        var temp = _settingsSnapshot.WeatherFahrenheit
            ? info.TemperatureC * 9 / 5 + 32
            : info.TemperatureC;
        WeatherText = $"{Math.Round(temp)}{(_settingsSnapshot.WeatherFahrenheit ? "°F" : "°")}";
        WeatherGlyph = WeatherService.Glyph(info.Code);
        WeatherVisible = _settingsSnapshot.WeatherModule;
        OnPropertyChanged(nameof(WeatherVisible));
    }

    private void ApplyFocus(FocusSnapshot snapshot)
    {
        _focusSnapshot = snapshot;
        OnPropertyChanged(nameof(FocusTimeText), nameof(FocusPhaseLabel), nameof(FocusProgress),
            nameof(IsFocusActive), nameof(IsFocusRunning), nameof(FocusStartGlyph), nameof(FocusSessionsText));
    }

    private void OnFocusPhaseCompleted(FocusSnapshot completed)
    {
        var description = completed.Phase == FocusPhase.Work
            ? $"Great work. Take a {_settingsSnapshot.FocusBreakMinutes}-minute break."
            : "Break finished. Ready for another focus session?";
        ShowLocalNotification(
            completed.Phase == FocusPhase.Work ? "Focus session complete" : "Break complete",
            description,
            "\uE916");
    }

    private void ApplyClipboard(ClipboardPreviewInfo? info)
    {
        if (info == null) return;
        HasClipboard = true;
        ClipboardPreview = info.Text.Replace('\r', ' ').Replace('\n', ' ');
        ClipboardMeta = $"{info.CharacterCount} characters · kept in memory only";
        if (ShowClipboard && _settingsSnapshot.ClipboardModule)
        {
            ShowTransient(IslandState.Clipboard, ClipboardDuration, 3);
        }
    }

    private void ApplyBrightness(int value)
    {
        _suppressVolumeApply = true;
        BrightnessValue = value;
        _suppressVolumeApply = false;
        BrightnessText = value.ToString();
        _brightnessInt = value;
        BrightnessVisible = true;
    }

    private void UpdateConnectivity()
    {
        WifiAvailable = _connectivity.WifiAvailable;
        WifiEnabled = _connectivity.WifiEnabled;
        BluetoothAvailable = _connectivity.BluetoothAvailable;
        BluetoothEnabled = _connectivity.BluetoothEnabled;
    }

    private void ToggleFocus()
    {
        if (_focus.Current.IsRunning)
        {
            _focus.Pause();
        }
        else if (_focus.Current.Phase == FocusPhase.Idle)
        {
            _focus.Start();
            ShowTransient(IslandState.Focus, FocusDuration, 3);
        }
        else
        {
            _focus.Resume();
            ShowTransient(IslandState.Focus, FocusDuration, 3);
        }
    }

    private void OnClockTick()
    {
        UpdateClock();

        if (IsPlaying && HasMedia && _duration > TimeSpan.Zero)
        {
            _position += TimeSpan.FromSeconds(1);
            if (_position > _duration) _position = _duration;
            UpdateTimelineText();
        }
    }

    private void UpdateClock(bool force = false)
    {
        var now = DateTime.Now;
        var seconds = _settingsSnapshot.ShowSecondsInClock;
        // 12-hour clock with AM/PM, e.g. "9:42 PM" instead of "21:42".
        var time = seconds ? now.ToString("h:mm:ss tt") : now.ToString("h:mm tt");
        var day = now.ToString("ddd, MMM d");
        var date = now.ToString("dddd, MMMM d");

        if (force || time != ClockTime)
        {
            ClockTime = time;
            OnPropertyChanged(nameof(ClockTime));
        }
        if (force || day != DayText)
        {
            DayText = day;
            OnPropertyChanged(nameof(DayText));
        }
        if (force || date != DateText)
        {
            DateText = date;
            OnPropertyChanged(nameof(DateText));
        }
    }

    private void Dispatch(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null) return;
        if (dispatcher.CheckAccess()) action();
        else dispatcher.BeginInvoke(action, DispatcherPriority.DataBind);
    }

    private static string FormatTime(TimeSpan time)
    {
        if (time < TimeSpan.Zero) time = TimeSpan.Zero;
        return time.TotalHours >= 1
            ? $"{(int)time.TotalHours}:{time.Minutes:00}:{time.Seconds:00}"
            : $"{time.Minutes}:{time.Seconds:00}";
    }

    private static string FormatRelative(DateTime when)
    {
        var delta = DateTime.Now - when;
        if (delta.TotalSeconds < 45) return "now";
        if (delta.TotalMinutes < 60) return $"{(int)delta.TotalMinutes}m";
        if (delta.TotalHours < 24) return $"{(int)delta.TotalHours}h";
        return $"{(int)delta.TotalDays}d";
    }

    private static async Task SafeAsync(Func<Task> action)
    {
        try
        {
            await action().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Command failed: {ex.Message}");
        }
    }

    public void Dispose()
    {
        _clockTimer.Stop();
        _transientTimer.Stop();
        _collapseTimer.Stop();

        if (_onMediaChanged != null) _media.MediaChanged -= _onMediaChanged;
        if (_onSessionsChanged != null) _media.SessionsChanged -= _onSessionsChanged;
        if (_onSystemUpdated != null) _system.Updated -= _onSystemUpdated;
        if (_onVolumeChanged != null) _volume.VolumeChanged -= _onVolumeChanged;
        if (_onWeatherUpdated != null) _weather.Updated -= _onWeatherUpdated;
        if (_onTextCopied != null) _clipboard.TextCopied -= _onTextCopied;
        if (_onNotification != null) _notifications.NotificationArrived -= _onNotification;
        if (_onAvailability != null) _notifications.AvailabilityChanged -= _onAvailability;
        if (_onFocusUpdated != null) _focus.Updated -= _onFocusUpdated;
        if (_onFocusPhase != null) _focus.PhaseCompleted -= _onFocusPhase;
        if (_onBrightness != null) _brightness.BrightnessChanged -= _onBrightness;
        if (_onConnectivity != null) _connectivity.StateChanged -= _onConnectivity;
    }

    private sealed class IslandStatePriority
    {
        public bool Allows(IslandState current, int incoming)
        {
            var currentPriority = current switch
            {
                IslandState.Notification => 5,
                IslandState.Volume => 4,
                IslandState.Clipboard => 3,
                IslandState.Focus => 3,
                IslandState.Music => 2,
                _ => 0
            };
            return incoming >= currentPriority;
        }
    }
}

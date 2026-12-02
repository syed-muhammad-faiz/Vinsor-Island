using System.Diagnostics;
using System.IO;
using System.Windows;
using VinsorIsland.Core.Abstractions;
using VinsorIsland.Core.Mvvm;
using VinsorIsland.Core.Settings;
using WinForms = System.Windows.Forms;

namespace VinsorIsland.App.ViewModels;

public sealed class SettingsViewModel : ObservableObject
{
    private readonly ISettingsService _settings;
    private readonly IWeatherService _weather;
    private readonly Action _close;

    private bool _startWithWindows;
    private bool _startHidden;
    private bool _islandVisible = true;
    private bool _loading;
    private bool _alwaysOnTop;
    private bool _hideInFullscreen;
    private bool _showSeconds;
    private int _selectedMonitor;

    private int _selectedTheme;
    private int _selectedAccent;
    private bool _liquidGlass;
    private double _islandScale;
    private double _cornerRadius;
    private double _surfaceOpacity;
    private double _topOffset;
    private int _selectedAlignment;
    private double _horizontalOffset;
    private double _compactWidth;
    private bool _hoverExpand;
    private double _hoverHeight;
    private double _expandedWidth;
    private double _expandedHeight;
    private double _shadowIntensity;
    private bool _showStatusDot;

    private double _animationSpeed;
    private double _bounceIntensity;
    private bool _springEffect;
    private bool _floatingEffect;
    private bool _reducedMotion;

    private bool _musicModule;
    private bool _clockModule;
    private bool _weatherModule;
    private bool _notificationsModule;
    private bool _batteryModule;
    private bool _performanceModule;
    private bool _clipboardModule;
    private bool _focusModule;
    private bool _volumeOverlayModule;

    private string _weatherLocation = "";
    private bool _weatherFahrenheit;
    private double _focusWorkMinutes;
    private double _focusBreakMinutes;
    private bool _clipboardMonitoring;
    private bool _notificationPreviews;

    public SettingsViewModel(ISettingsService settings, IWeatherService weather, Action close)
    {
        _settings = settings;
        _weather = weather;
        _close = close;
        ThemeOptions = new[] { "AMOLED Black", "Graphite Grey" };
        AccentOptions = new[] { "Aurora (lime)", "Cyan", "Iris", "Ember", "Frost", "Mono (silver)" };
        AlignmentOptions = new[] { "Center", "Left", "Right" };

        var monitors = new List<string> { "Primary monitor" };
        foreach (var screen in WinForms.Screen.AllScreens)
        {
            monitors.Add(string.IsNullOrEmpty(screen.DeviceName) ? "Display" : screen.DeviceName);
        }
        Monitors = monitors;

        ApplyCommand = new RelayCommand(Apply);
        CancelCommand = new RelayCommand(() => _close());
        ResetCommand = new RelayCommand(ResetAll);
        OpenDataFolderCommand = new RelayCommand(OpenDataFolder);
        RefreshWeatherCommand = new RelayCommand(async () => await _weather.RefreshAsync(true));
        LoadFrom(settings.Current);
    }

    public RelayCommand ApplyCommand { get; }
    public RelayCommand CancelCommand { get; }
    public RelayCommand ResetCommand { get; }
    public RelayCommand OpenDataFolderCommand { get; }
    public RelayCommand RefreshWeatherCommand { get; }

    public string[] ThemeOptions { get; }
    public string[] AccentOptions { get; }
    public string[] AlignmentOptions { get; }
    public IReadOnlyList<string> Monitors { get; }

    public bool StartWithWindows { get => _startWithWindows; set => SetProperty(ref _startWithWindows, value); }
    public bool StartHidden { get => _startHidden; set => SetProperty(ref _startHidden, value); }

    // The master switch applies instantly so turning the island on/off can be
    // confirmed without pressing Apply.
    public bool IslandVisible
    {
        get => _islandVisible;
        set
        {
            if (!SetProperty(ref _islandVisible, value) || _loading) return;
            _settings.Update(s => s.IslandVisible = value);
        }
    }

    public bool AlwaysOnTop { get => _alwaysOnTop; set => SetProperty(ref _alwaysOnTop, value); }
    public bool HideInFullscreen { get => _hideInFullscreen; set => SetProperty(ref _hideInFullscreen, value); }
    public bool ShowSeconds { get => _showSeconds; set => SetProperty(ref _showSeconds, value); }

    public int SelectedMonitor
    {
        get => _selectedMonitor;
        set => SetProperty(ref _selectedMonitor, value);
    }

    public int SelectedTheme { get => _selectedTheme; set => SetProperty(ref _selectedTheme, value); }
    public int SelectedAccent { get => _selectedAccent; set => SetProperty(ref _selectedAccent, value); }
    public bool LiquidGlass { get => _liquidGlass; set => SetProperty(ref _liquidGlass, value); }

    public double IslandScale
    {
        get => _islandScale;
        set { if (SetProperty(ref _islandScale, value)) OnPropertyChanged(nameof(IslandScalePercentText)); }
    }

    public string IslandScalePercentText => $"{Math.Round(_islandScale * 100)}%";

    public double CornerRadius { get => _cornerRadius; set => SetProperty(ref _cornerRadius, value); }
    public double SurfaceOpacity { get => _surfaceOpacity; set => SetProperty(ref _surfaceOpacity, value); }
    public double TopOffset { get => _topOffset; set => SetProperty(ref _topOffset, value); }

    public int SelectedAlignment { get => _selectedAlignment; set => SetProperty(ref _selectedAlignment, value); }
    public double HorizontalOffset { get => _horizontalOffset; set => SetProperty(ref _horizontalOffset, value); }
    public double CompactWidth { get => _compactWidth; set => SetProperty(ref _compactWidth, value); }
    public bool HoverExpand { get => _hoverExpand; set => SetProperty(ref _hoverExpand, value); }
    public double HoverHeight { get => _hoverHeight; set => SetProperty(ref _hoverHeight, value); }
    public double ExpandedWidth { get => _expandedWidth; set => SetProperty(ref _expandedWidth, value); }
    public double ExpandedHeight { get => _expandedHeight; set => SetProperty(ref _expandedHeight, value); }
    public double ShadowIntensity { get => _shadowIntensity; set => SetProperty(ref _shadowIntensity, value); }
    public bool ShowStatusDot { get => _showStatusDot; set => SetProperty(ref _showStatusDot, value); }

    public double AnimationSpeed { get => _animationSpeed; set => SetProperty(ref _animationSpeed, value); }
    public double BounceIntensity { get => _bounceIntensity; set => SetProperty(ref _bounceIntensity, value); }
    public bool SpringEffect { get => _springEffect; set => SetProperty(ref _springEffect, value); }
    public bool FloatingEffect { get => _floatingEffect; set => SetProperty(ref _floatingEffect, value); }
    public bool ReducedMotion { get => _reducedMotion; set => SetProperty(ref _reducedMotion, value); }

    public bool MusicModule { get => _musicModule; set => SetProperty(ref _musicModule, value); }
    public bool ClockModule { get => _clockModule; set => SetProperty(ref _clockModule, value); }
    public bool WeatherModule { get => _weatherModule; set => SetProperty(ref _weatherModule, value); }
    public bool NotificationsModule { get => _notificationsModule; set => SetProperty(ref _notificationsModule, value); }
    public bool BatteryModule { get => _batteryModule; set => SetProperty(ref _batteryModule, value); }
    public bool PerformanceModule { get => _performanceModule; set => SetProperty(ref _performanceModule, value); }
    public bool ClipboardModule { get => _clipboardModule; set => SetProperty(ref _clipboardModule, value); }
    public bool FocusModule { get => _focusModule; set => SetProperty(ref _focusModule, value); }
    public bool VolumeOverlayModule { get => _volumeOverlayModule; set => SetProperty(ref _volumeOverlayModule, value); }

    public string WeatherLocation { get => _weatherLocation; set => SetProperty(ref _weatherLocation, value); }
    public bool WeatherFahrenheit { get => _weatherFahrenheit; set => SetProperty(ref _weatherFahrenheit, value); }
    public double FocusWorkMinutes { get => _focusWorkMinutes; set => SetProperty(ref _focusWorkMinutes, value); }
    public double FocusBreakMinutes { get => _focusBreakMinutes; set => SetProperty(ref _focusBreakMinutes, value); }
    public bool ClipboardMonitoring { get => _clipboardMonitoring; set => SetProperty(ref _clipboardMonitoring, value); }
    public bool NotificationPreviews { get => _notificationPreviews; set => SetProperty(ref _notificationPreviews, value); }

    public string SettingsPath => _settings.FilePath;

    public void LoadFrom(AppSettings s)
    {
        _loading = true;
        try
        {
            IslandVisible = s.IslandVisible;
            StartWithWindows = s.StartWithWindows;
        StartHidden = s.StartHidden;
        AlwaysOnTop = s.AlwaysOnTop;
        HideInFullscreen = s.HideInFullscreen;
        ShowSeconds = s.ShowSecondsInClock;
        SelectedMonitor = ResolveMonitorIndex(s.MonitorDeviceName);

        SelectedTheme = (int)s.Theme;
        SelectedAccent = (int)s.Accent;
        LiquidGlass = s.LiquidGlass;
        IslandScale = s.IslandScale;
        CornerRadius = s.CornerRadius;
        SurfaceOpacity = s.SurfaceOpacity;
        TopOffset = s.TopOffset;
        SelectedAlignment = (int)s.Alignment;
        HorizontalOffset = s.HorizontalOffset;
        CompactWidth = s.CompactWidth;
        HoverExpand = s.HoverExpand;
        HoverHeight = s.HoverHeight;
        ExpandedWidth = s.ExpandedWidth;
        ExpandedHeight = s.ExpandedHeight;
        ShadowIntensity = s.ShadowIntensity;
        ShowStatusDot = s.ShowStatusDot;

        AnimationSpeed = s.AnimationSpeed;
        BounceIntensity = s.BounceIntensity;
        SpringEffect = s.SpringEffect;
        FloatingEffect = s.FloatingEffect;
        ReducedMotion = s.ReducedMotion;

        MusicModule = s.MusicModule;
        ClockModule = s.ClockModule;
        WeatherModule = s.WeatherModule;
        NotificationsModule = s.NotificationsModule;
        BatteryModule = s.BatteryModule;
        PerformanceModule = s.PerformanceModule;
        ClipboardModule = s.ClipboardModule;
        FocusModule = s.FocusModule;
        VolumeOverlayModule = s.VolumeOverlayModule;

        WeatherLocation = s.WeatherLocation;
        WeatherFahrenheit = s.WeatherFahrenheit;
        FocusWorkMinutes = s.FocusWorkMinutes;
        FocusBreakMinutes = s.FocusBreakMinutes;
        ClipboardMonitoring = s.ClipboardMonitoring;
        NotificationPreviews = s.NotificationPreviews;
        }
        finally
        {
            _loading = false;
        }
    }

    private void Apply()
    {
        _settings.Update(s =>
        {
            s.IslandVisible = IslandVisible;
            s.StartWithWindows = StartWithWindows;
            s.StartHidden = StartHidden;
            s.AlwaysOnTop = AlwaysOnTop;
            s.HideInFullscreen = HideInFullscreen;
            s.ShowSecondsInClock = ShowSeconds;
            s.MonitorDeviceName = SelectedMonitor <= 0 ? "" : Monitors[SelectedMonitor];

            s.Theme = (ThemeMode)Math.Clamp(SelectedTheme, 0, 1);
            s.Accent = (AccentPreset)Math.Clamp(SelectedAccent, 0, 5);
            s.LiquidGlass = LiquidGlass;
            s.IslandScale = Math.Round(IslandScale, 2);
            s.CornerRadius = Math.Round(CornerRadius, 0);
            s.SurfaceOpacity = Math.Round(SurfaceOpacity, 2);
            s.TopOffset = Math.Round(TopOffset, 0);
            s.Alignment = (IslandAlignment)Math.Clamp(SelectedAlignment, 0, 2);
            s.HorizontalOffset = Math.Round(HorizontalOffset, 0);
            s.CompactWidth = Math.Round(CompactWidth, 0);
            s.HoverExpand = HoverExpand;
            s.HoverHeight = Math.Round(HoverHeight, 0);
            s.ExpandedWidth = Math.Round(ExpandedWidth, 0);
            s.ExpandedHeight = Math.Round(ExpandedHeight, 0);
            s.ShadowIntensity = Math.Round(ShadowIntensity, 2);
            s.ShowStatusDot = ShowStatusDot;

            s.AnimationSpeed = Math.Round(AnimationSpeed, 2);
            s.BounceIntensity = Math.Round(BounceIntensity, 2);
            s.SpringEffect = SpringEffect;
            s.FloatingEffect = FloatingEffect;
            s.ReducedMotion = ReducedMotion;

            s.MusicModule = MusicModule;
            s.ClockModule = ClockModule;
            s.WeatherModule = WeatherModule;
            s.NotificationsModule = NotificationsModule;
            s.BatteryModule = BatteryModule;
            s.PerformanceModule = PerformanceModule;
            s.ClipboardModule = ClipboardModule;
            s.FocusModule = FocusModule;
            s.VolumeOverlayModule = VolumeOverlayModule;

            s.WeatherLocation = string.IsNullOrWhiteSpace(WeatherLocation) ? "London" : WeatherLocation.Trim();
            s.WeatherFahrenheit = WeatherFahrenheit;
            s.FocusWorkMinutes = (int)Math.Round(FocusWorkMinutes);
            s.FocusBreakMinutes = (int)Math.Round(FocusBreakMinutes);
            s.ClipboardMonitoring = ClipboardMonitoring;
            s.NotificationPreviews = NotificationPreviews;
        });

        _close();
    }

    private void ResetAll()
    {
        var answer = System.Windows.MessageBox.Show(
            "Reset every setting — appearance, island geometry, modules and privacy — back to factory defaults?",
            "VINSOR Island",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question,
            MessageBoxResult.No);
        if (answer != MessageBoxResult.Yes) return;

        _settings.Reset();
        LoadFrom(_settings.Current);
    }

    private static void OpenDataFolder()
    {
        try
        {
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VinsorIsland");
            Directory.CreateDirectory(folder);
            Process.Start(new ProcessStartInfo("explorer.exe", folder) { UseShellExecute = true });
        }
        catch
        {
        }
    }

    private int ResolveMonitorIndex(string deviceName)
    {
        if (string.IsNullOrWhiteSpace(deviceName)) return 0;
        for (var i = 0; i < Monitors.Count; i++)
        {
            if (string.Equals(Monitors[i], deviceName, StringComparison.OrdinalIgnoreCase)) return i;
        }
        return 0;
    }
}

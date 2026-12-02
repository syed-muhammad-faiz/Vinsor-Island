namespace VinsorIsland.Core.Settings;

public enum ThemeMode
{
    Amoled,
    Dark
}

public enum AccentPreset
{
    Aurora,
    Cyan,
    Iris,
    Ember,
    Frost,
    Monochrome
}

public enum IslandAlignment
{
    Center,
    Left,
    Right
}

public sealed class AppSettings
{
    // General
    public bool StartWithWindows { get; set; }
    public bool StartHidden { get; set; }
    public bool AlwaysOnTop { get; set; } = true;
    public bool IslandVisible { get; set; } = true;
    public string MonitorDeviceName { get; set; } = "";
    public double TopOffset { get; set; } = 8;
    public IslandAlignment Alignment { get; set; } = IslandAlignment.Center;
    public double HorizontalOffset { get; set; }
    public bool HideInFullscreen { get; set; } = true;

    // Island geometry
    public double CompactWidth { get; set; } = 300;
    public bool HoverExpand { get; set; } = true;
    public double HoverHeight { get; set; } = 64;
    public double ExpandedWidth { get; set; } = 680;
    public double ExpandedHeight { get; set; } = 340;
    public double ShadowIntensity { get; set; } = 0.5;
    public bool ShowStatusDot { get; set; } = true;

    // Appearance
    public ThemeMode Theme { get; set; } = ThemeMode.Dark;
    public bool LiquidGlass { get; set; }
    public AccentPreset Accent { get; set; } = AccentPreset.Monochrome;
    public double IslandScale { get; set; } = 1.0;
    public double CornerRadius { get; set; } = 26;
    public double SurfaceOpacity { get; set; } = 0.98;
    public string FontFamily { get; set; } = "Segoe UI Variable Display";
    public bool ShowSecondsInClock { get; set; }

    // Animations
    public double AnimationSpeed { get; set; } = 1.0;
    public double BounceIntensity { get; set; } = 0.6;
    public bool SpringEffect { get; set; } = true;
    public bool FloatingEffect { get; set; } = true;
    public bool ReducedMotion { get; set; }

    // Modules
    public bool MusicModule { get; set; } = true;
    public bool ClockModule { get; set; } = true;
    public bool WeatherModule { get; set; } = true;
    public bool NotificationsModule { get; set; } = true;
    public bool BatteryModule { get; set; } = true;
    public bool PerformanceModule { get; set; } = true;
    public bool ClipboardModule { get; set; } = true;
    public bool FocusModule { get; set; } = true;
    public bool VolumeOverlayModule { get; set; } = true;

    // Weather
    public string WeatherLocation { get; set; } = "London";
    public bool WeatherFahrenheit { get; set; }

    // Focus
    public int FocusWorkMinutes { get; set; } = 25;
    public int FocusBreakMinutes { get; set; } = 5;

    // Privacy
    public bool ClipboardMonitoring { get; set; } = true;
    public bool NotificationPreviews { get; set; } = true;

    // Internal memory (persisted for convenience, not secrets)
    public string PreferredMediaAppId { get; set; } = "";

    public AppSettings Clone() => (AppSettings)MemberwiseClone();

    public void Normalize()
    {
        IslandScale = Math.Clamp(IslandScale, 0.8, 1.25);
        CornerRadius = Math.Clamp(CornerRadius, 8, 34);
        SurfaceOpacity = Math.Clamp(SurfaceOpacity, 0.6, 1.0);
        AnimationSpeed = Math.Clamp(AnimationSpeed, 0.5, 2.0);
        BounceIntensity = Math.Clamp(BounceIntensity, 0, 1);
        FocusWorkMinutes = Math.Clamp(FocusWorkMinutes, 1, 180);
        FocusBreakMinutes = Math.Clamp(FocusBreakMinutes, 1, 60);
        TopOffset = Math.Clamp(TopOffset, 0, 200);
        HorizontalOffset = Math.Clamp(HorizontalOffset, -600, 600);
        CompactWidth = Math.Clamp(CompactWidth, 260, 420);
        HoverHeight = Math.Clamp(HoverHeight, 56, 140);
        ExpandedWidth = Math.Clamp(ExpandedWidth, 640, 960);
        ExpandedHeight = Math.Clamp(ExpandedHeight, 300, 560);
        ShadowIntensity = Math.Clamp(ShadowIntensity, 0, 1);
        if (string.IsNullOrWhiteSpace(FontFamily)) FontFamily = "Segoe UI Variable Display";
        if (string.IsNullOrWhiteSpace(WeatherLocation)) WeatherLocation = "London";
    }
}

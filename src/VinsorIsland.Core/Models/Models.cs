namespace VinsorIsland.Core.Models;

public enum IslandState
{
    Compact,
    Hover,
    Expanded,
    Music,
    Notification,
    Focus,
    Volume,
    Clipboard
}

public enum FocusPhase
{
    Idle,
    Work,
    Break
}

public sealed record MediaInfo
{
    public string Title { get; init; } = "";
    public string Artist { get; init; } = "";
    public string Album { get; init; } = "";
    public string AppName { get; init; } = "";
    public string AppId { get; init; } = "";
    public bool IsPlaying { get; init; }
    public bool CanPlayPause { get; init; }
    public bool CanNext { get; init; }
    public bool CanPrevious { get; init; }
    public byte[]? Artwork { get; init; }
    public TimeSpan Position { get; init; }
    public TimeSpan Duration { get; init; }

    public string TrackKey => $"{AppId}|{Title}|{Artist}";
    public bool HasTrack => !string.IsNullOrWhiteSpace(Title);
}

public sealed record SystemSnapshot
{
    public double CpuPercent { get; init; }
    public double MemoryPercent { get; init; }
    public double MemoryUsedGb { get; init; }
    public double MemoryTotalGb { get; init; }
    public int BatteryPercent { get; init; } = -1;
    public bool IsCharging { get; init; }
    public bool HasBattery { get; init; }
    public bool IsWifiConnected { get; init; }
    public bool IsInternetAvailable { get; init; }
    public string WifiName { get; init; } = "";
    public DateTime CapturedAt { get; init; } = DateTime.Now;

    public static SystemSnapshot Empty { get; } = new() { HasBattery = false };
}

public sealed record WeatherInfo
{
    public string Location { get; init; } = "";
    public double TemperatureC { get; init; }
    public int Code { get; init; }
    public string Condition { get; init; } = "";
    public DateTime UpdatedAt { get; init; } = DateTime.Now;
}

public sealed record FocusSnapshot
{
    public FocusPhase Phase { get; init; } = FocusPhase.Idle;
    public bool IsRunning { get; init; }
    public TimeSpan Remaining { get; init; }
    public TimeSpan PhaseDuration { get; init; }
    public int CompletedWorkSessions { get; init; }

    public double Progress => PhaseDuration.TotalSeconds <= 0
        ? 0
        : 1.0 - Math.Clamp(Remaining.TotalSeconds / PhaseDuration.TotalSeconds, 0, 1);

    public static FocusSnapshot Idle { get; } = new();
}

public sealed record NotificationInfo
{
    public string AppName { get; init; } = "Notification";
    public string Title { get; init; } = "";
    public string Body { get; init; } = "";
    public DateTime Timestamp { get; init; } = DateTime.Now;
    public string Kind { get; init; } = "toast";
    public string Glyph { get; init; } = "\uE7E7";
}

public sealed record ClipboardPreviewInfo
{
    public string Text { get; init; } = "";
    public int CharacterCount { get; init; }
    public DateTime Timestamp { get; init; } = DateTime.Now;
}

public sealed record VolumeState
{
    public double Level { get; init; }
    public bool IsMuted { get; init; }

    public int Percent => (int)Math.Round(Level * 100);

    public static VolumeState Unknown { get; } = new() { Level = 0, IsMuted = false };
}

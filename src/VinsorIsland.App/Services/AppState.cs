namespace VinsorIsland.App.Services;

/// <summary>Small process-wide flags shared by the island, tray and settings dialogs.</summary>
public static class AppState
{
    private static bool _animationsPaused;

    public static bool AnimationsPaused
    {
        get => _animationsPaused;
        set
        {
            if (_animationsPaused == value) return;
            _animationsPaused = value;
            PausedChanged?.Invoke(null, EventArgs.Empty);
        }
    }

    public static event EventHandler? PausedChanged;

    public static bool IsShuttingDown { get; set; }
}

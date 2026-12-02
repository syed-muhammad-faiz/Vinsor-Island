using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using VinsorIsland.App.Services;
using VinsorIsland.App.ViewModels;
using VinsorIsland.Core.Diagnostics;
using VinsorIsland.Core.Settings;
using VinsorIsland.Infrastructure.Diagnostics;
using VinsorIsland.Infrastructure.Startup;
using VinsorIsland.Services.Clipboard;
using VinsorIsland.Services.Devices;
using VinsorIsland.Services.Focus;
using VinsorIsland.Services.Machine;
using VinsorIsland.Services.Media;
using VinsorIsland.Services.Notifications;
using VinsorIsland.Services.Weather;
using VinsorIsland.Settings;

namespace VinsorIsland.App;

public partial class App : System.Windows.Application
{
    private readonly SingleInstance _instance;
    private SettingsService _settings = null!;
    private MediaService _media = null!;
    private SystemMonitorService _system = null!;
    private VolumeService _volume = null!;
    private WeatherService _weather = null!;
    private ClipboardService _clipboard = null!;
    private NotificationService _notifications = null!;
    private FocusTimerService _focus = null!;
    private BrightnessService _brightness = null!;
    private ConnectivityService _connectivity = null!;
    private AutoStartService _autoStart = null!;
    private IslandViewModel _vm = null!;
    private MainWindow _island = null!;
    private TrayService? _tray;
    private SettingsWindow? _settingsWindow;
    private bool _cleanedUp;

    public App()
        : this(new SingleInstance())
    {
    }

    public App(SingleInstance instance)
    {
        _instance = instance;
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        AppLog.Attach(new FileLogger());
        AppLog.Info("VINSOR Island starting.");

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            AppLog.Error($"Unhandled: {(args.ExceptionObject as Exception)?.Message ?? "unknown"}");
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            AppLog.Warn($"Unobserved task: {args.Exception.Message}");
            args.SetObserved();
        };

        _settings = new SettingsService();
        var firstRun = !File.Exists(_settings.FilePath);
        AppLog.Info("Settings loaded.");
        if (_settings.Current.StartHidden && _settings.Current.IslandVisible)
        {
            _settings.Update(s => s.IslandVisible = false);
        }

        ThemeManager.Apply(_settings.Current);
        AppLog.Info("Theme applied.");

        _media = new MediaService { PreferredAppId = _settings.Current.PreferredMediaAppId };
        _system = new SystemMonitorService();
        _volume = new VolumeService();
        _weather = new WeatherService { Location = _settings.Current.WeatherLocation };
        _clipboard = new ClipboardService();
        _notifications = new NotificationService { PreviewsEnabled = _settings.Current.NotificationPreviews };
        _focus = new FocusTimerService();
        _brightness = new BrightnessService();
        _connectivity = new ConnectivityService();
        _autoStart = new AutoStartService();
        AppLog.Info("Services constructed.");

        _vm = new IslandViewModel(_settings, _media, _system, _volume, _weather, _clipboard,
            _notifications, _focus, _brightness, _connectivity, ShowSettings, OpenUri);
        AppLog.Info("View model ready.");

        _island = new MainWindow(_vm, _settings);
        AppLog.Info("Island window constructed.");
        _island.Show();
        AppLog.Info("Island window shown.");

        _settings.Changed += OnSettingsChanged;
        _settings.Changed += (_, s) => _media.PreferredAppId = s.PreferredMediaAppId;

        _tray = new TrayService(_settings, ShowSettings, ToggleIsland, RestartApp, ExitApp);
        AppLog.Info("Tray ready.");

        _instance.StartServer(command => Dispatcher.BeginInvoke(new Action(() => HandleCommand(command))));

        _autoStart.SetEnabled(_settings.Current.StartWithWindows);
        StartServices();

        if (firstRun)
        {
            // Fresh install: open the settings window so the island (and its master
            // switch) is discoverable right away.
            Dispatcher.BeginInvoke(new Action(ShowSettings), DispatcherPriority.ApplicationIdle);
        }
    }

    private void StartServices()
    {
        Safe(() => _system.Start(), "system monitor");
        Safe(() => _volume.Start(), "volume");
        Safe(() => _clipboard.Start(), "clipboard");
        Safe(() => _weather.Start(), "weather");
        if (_settings.Current.WeatherModule) _ = _weather.RefreshAsync(true);

        _ = InitializeAsync("media", _media.InitializeAsync);
        _ = InitializeAsync("connectivity", _connectivity.InitializeAsync);
        _ = InitializeAsync("brightness", _brightness.InitializeAsync);
        _ = InitializeNotificationsAsync();
    }

    private async Task InitializeAsync(string name, Func<Task> action)
    {
        try
        {
            await action().ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            AppLog.Warn($"{name} initialization failed: {ex.Message}");
        }
    }

    private async Task InitializeNotificationsAsync()
    {
        try
        {
            await _notifications.InitializeAsync().ConfigureAwait(true);
            if (_settings.Current.NotificationsModule && _notifications.IsSupported)
            {
                _notifications.Start();
            }
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Notification listener unavailable: {ex.Message}");
        }
    }

    private void OnSettingsChanged(object? sender, AppSettings s)
    {
        _vm.ApplySettings(s);
        ThemeManager.Apply(s);
        _autoStart.SetEnabled(s.StartWithWindows);

        if (s.NotificationsModule && _notifications.IsSupported && !_notifications.IsListening)
            _notifications.Start();
        else if (!s.NotificationsModule && _notifications.IsListening)
            _notifications.Stop();

        if (s.WeatherModule) _weather.Start();
        else _weather.Stop();
    }

    private void HandleCommand(string command)
    {
        switch (command.ToUpperInvariant())
        {
            case "SHOW_SETTINGS":
                ShowSettings();
                break;
            case "TOGGLE_ISLAND":
                ToggleIsland();
                break;
            case "EXIT":
                ExitApp();
                break;
        }
    }

    private void ShowSettings()
    {
        try
        {
            _vm.Collapse();
            if (_settingsWindow is { IsLoaded: true })
            {
                var wasMinimized = _settingsWindow.WindowState == WindowState.Minimized;
                BringToFront(_settingsWindow);
                if (wasMinimized) _settingsWindow.PlayOpenAnimation();
                return;
            }

            _settingsWindow = new SettingsWindow(_settings, _weather);
            _settingsWindow.Closed += (_, _) => _settingsWindow = null;
            _settingsWindow.Show();
            BringToFront(_settingsWindow);
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Settings window failed: {ex.Message}");
        }
    }

    private void ToggleIsland()
    {
        _settings.Update(s => s.IslandVisible = !s.IslandVisible);
    }

    private static void BringToFront(Window window)
    {
        if (window.WindowState == WindowState.Minimized)
            window.WindowState = WindowState.Normal;

        var hwnd = new WindowInteropHelper(window).Handle;
        var foreground = GetForegroundWindow();
        var foregroundThread = foreground == IntPtr.Zero ? 0 : GetWindowThreadProcessId(foreground, out _);
        var currentThread = GetCurrentThreadId();

        // A background-launched process (tray/second instance) is normally denied
        // SetForegroundWindow; attaching to the foreground thread's input queue
        // is the standard way to lift the window above whatever is open.
        var attached = foregroundThread != 0 && foregroundThread != currentThread &&
                       AttachThreadInput(currentThread, foregroundThread, true);
        try
        {
            SetForegroundWindow(hwnd);
            window.Activate();
        }
        finally
        {
            if (attached) AttachThreadInput(currentThread, foregroundThread, false);
        }

        if (!window.IsActive)
        {
            window.Topmost = true;
            window.Topmost = false;
            window.Activate();
        }
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    private static extern bool AttachThreadInput(uint attachTo, uint attachFrom, bool attach);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hwnd);

    private static void OpenUri(string uri)
    {
        try
        {
            Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Could not open {uri}: {ex.Message}");
        }
    }

    private void RestartApp()
    {
        try
        {
            _settings.Flush();
            var exe = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(exe))
            {
                Process.Start(new ProcessStartInfo(exe, "--restart") { UseShellExecute = true });
            }
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Restart failed: {ex.Message}");
        }

        ExitApp();
    }

    private void ExitApp()
    {
        if (AppState.IsShuttingDown) return;
        AppState.IsShuttingDown = true;
        try { _settings.Flush(); } catch { }
        try { _settingsWindow?.Close(); } catch { }
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Cleanup();
        AppLog.Info("VINSOR Island stopped.");
        base.OnExit(e);
    }

    private void Cleanup()
    {
        if (_cleanedUp) return;
        _cleanedUp = true;

        try { _settings.Changed -= OnSettingsChanged; } catch { }
        try { _settings.Flush(); } catch { }

        Safe(() => _vm.Dispose(), "view model");
        Safe(() => _tray?.Dispose(), "tray");
        Safe(() => _media.Dispose(), "media");
        Safe(() => _system.Dispose(), "system monitor");
        Safe(() => _volume.Dispose(), "volume");
        Safe(() => _weather.Dispose(), "weather");
        Safe(() => _clipboard.Dispose(), "clipboard");
        Safe(() => _notifications.Dispose(), "notifications");
        Safe(() => _focus.Dispose(), "focus");
        Safe(() => _brightness.Dispose(), "brightness");
        Safe(() => _connectivity.Dispose(), "connectivity");
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        AppLog.Error($"UI exception: {e.Exception}");
        e.Handled = true;
    }

    private static void Safe(Action action, string name)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            AppLog.Warn($"{name} cleanup failed: {ex.Message}");
        }
    }
}

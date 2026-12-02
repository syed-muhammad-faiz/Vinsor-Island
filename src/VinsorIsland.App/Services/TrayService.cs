using System.Drawing;
using VinsorIsland.Core.Abstractions;
using VinsorIsland.Core.Settings;
using WinForms = System.Windows.Forms;

namespace VinsorIsland.App.Services;

/// <summary>System tray icon and context menu.</summary>
public sealed class TrayService : IDisposable
{
    private readonly ISettingsService _settings;
    private readonly Action _showSettings;
    private readonly Action _toggleIsland;
    private readonly Action _restart;
    private readonly Action _exit;
    private readonly WinForms.NotifyIcon _icon;
    private readonly WinForms.ToolStripMenuItem _islandItem;
    private readonly WinForms.ToolStripMenuItem _pauseItem;
    private bool _disposed;

    public TrayService(ISettingsService settings, Action showSettings, Action toggleIsland, Action restart, Action exit)
    {
        _settings = settings;
        _showSettings = showSettings;
        _toggleIsland = toggleIsland;
        _restart = restart;
        _exit = exit;

        var menu = new WinForms.ContextMenuStrip
        {
            ShowImageMargin = false,
            Font = new Font("Segoe UI", 9f)
        };

        var settingsItem = new WinForms.ToolStripMenuItem("VINSOR settings…", null, (_, _) => _showSettings());
        _islandItem = new WinForms.ToolStripMenuItem("Hide island", null, (_, _) => _toggleIsland());
        _pauseItem = new WinForms.ToolStripMenuItem("Pause animations", null, (_, _) => AppState.AnimationsPaused = !AppState.AnimationsPaused);
        var restartItem = new WinForms.ToolStripMenuItem("Restart island", null, (_, _) => _restart());
        var exitItem = new WinForms.ToolStripMenuItem("Exit", null, (_, _) => _exit());

        menu.Items.Add(settingsItem);
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(_islandItem);
        menu.Items.Add(_pauseItem);
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(restartItem);
        menu.Items.Add(exitItem);
        menu.Opening += (_, _) => SyncState();

        Icon? icon = null;
        try
        {
            var path = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(path)) icon = Icon.ExtractAssociatedIcon(path);
        }
        catch
        {
        }

        _icon = new WinForms.NotifyIcon
        {
            Icon = icon ?? SystemIcons.Application,
            Text = "VINSOR Island",
            Visible = true,
            ContextMenuStrip = menu
        };
        _icon.DoubleClick += (_, _) => _showSettings();
    }

    private void SyncState()
    {
        var s = _settings.Current;
        _islandItem.Text = s.IslandVisible ? "Hide island" : "Show island";
        _pauseItem.Checked = AppState.AnimationsPaused;
        _pauseItem.Text = AppState.AnimationsPaused ? "Resume animations" : "Pause animations";
    }

    public void ShowBalloon(string title, string text)
    {
        try
        {
            _icon.ShowBalloonTip(2500, title, text, WinForms.ToolTipIcon.Info);
        }
        catch
        {
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try
        {
            _icon.Visible = false;
            _icon.Dispose();
        }
        catch
        {
        }
    }
}

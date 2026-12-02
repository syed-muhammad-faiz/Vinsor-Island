using System.Runtime.InteropServices;
using VinsorIsland.Infrastructure.Win32;

namespace VinsorIsland.Infrastructure.Windows;

public static class IslandWindowPlacement
{
    /// <summary>Marks the window as a tool window that never appears in Alt+Tab.</summary>
    public static void ApplyIslandStyles(IntPtr hwnd)
    {
        try
        {
            var ex = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE);
            ex |= NativeMethods.WS_EX_TOOLWINDOW;
            ex &= ~NativeMethods.WS_EX_NOACTIVATE;
            NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE, ex);
        }
        catch
        {
        }
    }

    public static void KeepTopmost(IntPtr hwnd)
    {
        try
        {
            NativeMethods.SetWindowPos(hwnd, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0,
                NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
        }
        catch
        {
        }
    }

    /// <summary>Moves the overlay window to an absolute screen position without resizing it.</summary>
    public static void PositionAt(IntPtr hwnd, int x, int yPixels)
    {
        NativeMethods.SetWindowPos(hwnd, NativeMethods.HWND_TOPMOST, x, yPixels, 0, 0,
            NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
    }
}

public sealed class FullscreenWatcher : IDisposable
{
    private readonly NativeMethods.WinEventDelegate _callback;
    private readonly IntPtr _ownHwnd;
    private IntPtr _hook;
    private bool _isFullscreen;
    private bool _disposed;

    public FullscreenWatcher(IntPtr ownHwnd)
    {
        _ownHwnd = ownHwnd;
        _callback = OnWinEvent;
        try
        {
            _hook = NativeMethods.SetWinEventHook(
                NativeMethods.EVENT_SYSTEM_FOREGROUND, NativeMethods.EVENT_SYSTEM_FOREGROUND,
                IntPtr.Zero, _callback, 0, 0, NativeMethods.WINEVENT_OUTOFCONTEXT);
        }
        catch
        {
            _hook = IntPtr.Zero;
        }

        Evaluate();
    }

    public event EventHandler<bool>? FullscreenChanged;

    public bool IsFullscreen => _isFullscreen;

    private void OnWinEvent(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild,
        uint dwEventThread, uint dwmsEventTime) => Evaluate();

    private void Evaluate()
    {
        if (_disposed) return;
        var fullscreen = NativeMethods.IsForegroundFullscreen(_ownHwnd);
        if (fullscreen == _isFullscreen) return;
        _isFullscreen = fullscreen;
        FullscreenChanged?.Invoke(this, fullscreen);
    }

    public void Dispose()
    {
        _disposed = true;
        if (_hook == IntPtr.Zero) return;
        try { NativeMethods.UnhookWinEvent(_hook); } catch { }
        _hook = IntPtr.Zero;
    }
}

using System.Windows;
using System.Windows.Interop;
using VinsorIsland.Core.Abstractions;
using VinsorIsland.Core.Diagnostics;
using VinsorIsland.Core.Models;
using VinsorIsland.Infrastructure.Win32;

namespace VinsorIsland.Services.Clipboard;

/// <summary>
/// Clipboard change listener via WM_CLIPBOARDUPDATE on a hidden message window.
/// Content is never persisted; only a bounded preview is held in memory.
/// </summary>
public sealed class ClipboardService : IClipboardService
{
    private HwndSource? _source;
    private bool _started;
    private bool _monitoring = true;
    private bool _disposed;
    private int _readPending;

    public bool IsMonitoring
    {
        get => _monitoring;
        set => _monitoring = value;
    }

    public event EventHandler<ClipboardPreviewInfo>? TextCopied;

    public void Start()
    {
        if (_started || _disposed) return;
        try
        {
            var parameters = new HwndSourceParameters("VinsorIslandClipboard")
            {
                Width = 0,
                Height = 0,
                WindowStyle = unchecked((int)0x80000000), // WS_POPUP
                ExtendedWindowStyle = 0x00000080,         // WS_EX_TOOLWINDOW
                ParentWindow = new IntPtr(-3)              // HWND_MESSAGE
            };

            _source = new HwndSource(parameters);
            _source.AddHook(WndProc);
            _started = NativeMethods.AddClipboardFormatListener(_source.Handle);
            AppLog.Info(_started ? "Clipboard listener started." : "Clipboard listener registration failed.");
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Clipboard listener unavailable: {ex.Message}");
        }
    }

    public void Stop()
    {
        if (!_started || _source == null) return;
        try
        {
            NativeMethods.RemoveClipboardFormatListener(_source.Handle);
            _source.RemoveHook(WndProc);
            _source.Dispose();
        }
        catch
        {
        }
        _source = null;
        _started = false;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_CLIPBOARDUPDATE && _monitoring && !_disposed)
        {
            _ = ReadClipboardAsync();
        }
        return IntPtr.Zero;
    }

    private async Task ReadClipboardAsync()
    {
        if (Interlocked.Exchange(ref _readPending, 1) == 1) return;
        try
        {
            // Clipboard may be locked by the source app for a few milliseconds.
            for (var attempt = 0; attempt < 4; attempt++)
            {
                await Task.Delay(70 * (attempt + 1)).ConfigureAwait(true);
                try
                {
                    if (!System.Windows.Clipboard.ContainsText()) return;
                    var text = System.Windows.Clipboard.GetText();
                    if (string.IsNullOrWhiteSpace(text)) return;

                    var trimmed = text.Trim();
                    var preview = trimmed.Length > 160 ? trimmed[..160] : trimmed;
                    TextCopied?.Invoke(this, new ClipboardPreviewInfo
                    {
                        Text = preview,
                        CharacterCount = trimmed.Length,
                        Timestamp = DateTime.Now
                    });
                    return;
                }
                catch (System.Runtime.InteropServices.COMException)
                {
                    // Clipboard busy; retry.
                }
            }
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Clipboard read failed: {ex.Message}");
        }
        finally
        {
            Interlocked.Exchange(ref _readPending, 0);
        }
    }

    public void Dispose()
    {
        _disposed = true;
        Stop();
    }
}

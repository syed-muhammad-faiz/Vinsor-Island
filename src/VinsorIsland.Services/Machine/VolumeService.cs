using NAudio.CoreAudioApi;
using VinsorIsland.Core.Abstractions;
using VinsorIsland.Core.Diagnostics;
using VinsorIsland.Core.Models;

namespace VinsorIsland.Services.Machine;

/// <summary>System master volume via CoreAudio (NAudio). Polling is intentionally cheap (600 ms).</summary>
public sealed class VolumeService : IVolumeService
{
    private readonly object _gate = new();
    private MMDeviceEnumerator? _enumerator;
    private MMDevice? _device;
    private AudioEndpointVolume? _volume;
    private System.Threading.Timer? _timer;
    private bool _disposed;
    private double _lastLevel = -1;
    private bool _lastMute;

    public bool IsAvailable { get; private set; }
    public VolumeState Current { get; private set; } = VolumeState.Unknown;

    public event EventHandler<VolumeState>? VolumeChanged;

    public void Start()
    {
        if (_disposed) return;
        TryInitialize();
        _timer ??= new System.Threading.Timer(_ => Poll(), null, 0, 600);
    }

    public void Stop()
    {
        _timer?.Dispose();
        _timer = null;
    }

    private void TryInitialize()
    {
        lock (_gate)
        {
            if (_volume != null) return;
            try
            {
                _enumerator = new MMDeviceEnumerator();
                _device = _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                _volume = _device.AudioEndpointVolume;
                IsAvailable = true;
            }
            catch (Exception ex)
            {
                IsAvailable = false;
                AppLog.Warn($"Audio endpoint unavailable: {ex.Message}");
            }
        }
    }

    private void Poll()
    {
        if (_disposed) return;
        try
        {
            lock (_gate)
            {
                if (_volume == null)
                {
                    TryInitialize();
                    if (_volume == null) return;
                }

                var level = Math.Clamp(_volume.MasterVolumeLevelScalar, 0, 1);
                var mute = _volume.Mute;
                Current = new VolumeState { Level = level, IsMuted = mute };

                if (Math.Abs(level - _lastLevel) > 0.004 || mute != _lastMute)
                {
                    _lastLevel = level;
                    _lastMute = mute;
                    VolumeChanged?.Invoke(this, Current);
                }
            }
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Volume poll failed, reinitializing: {ex.Message}");
            lock (_gate)
            {
                _volume = null;
                _device = null;
                _enumerator = null;
                IsAvailable = false;
            }
        }
    }

    public void SetLevel(double level)
    {
        try
        {
            lock (_gate)
            {
                if (_volume == null) return;
                _volume.MasterVolumeLevelScalar = (float)Math.Clamp(level, 0, 1);
            }
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Set volume failed: {ex.Message}");
        }
    }

    public void ToggleMute()
    {
        try
        {
            lock (_gate)
            {
                if (_volume == null) return;
                _volume.Mute = !_volume.Mute;
            }
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Mute toggle failed: {ex.Message}");
        }
    }

    public void Refresh() => Poll();

    public void Dispose()
    {
        _disposed = true;
        Stop();
        lock (_gate)
        {
            try { _device?.Dispose(); } catch { }
            try { _enumerator?.Dispose(); } catch { }
            _volume = null;
            _device = null;
            _enumerator = null;
        }
    }
}

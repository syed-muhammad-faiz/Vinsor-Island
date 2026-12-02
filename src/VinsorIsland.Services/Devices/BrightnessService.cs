using System.Management;
using VinsorIsland.Core.Abstractions;
using VinsorIsland.Core.Diagnostics;

namespace VinsorIsland.Services.Devices;

/// <summary>Internal-panel brightness via WMI (laptops / supported panels only).</summary>
public sealed class BrightnessService : IBrightnessService
{
    private bool _initializing;
    private bool _disposed;

    public bool IsSupported { get; private set; }
    public int Current { get; private set; }

    public event EventHandler<int>? BrightnessChanged;

    public Task InitializeAsync()
    {
        if (_initializing) return Task.CompletedTask;
        _initializing = true;
        return Task.Run(() =>
        {
            try
            {
                using var searcher = new ManagementObjectSearcher(@"root\WMI",
                    "SELECT CurrentBrightness FROM WmiMonitorBrightness");
                foreach (var obj in searcher.Get())
                {
                    using var mo = (ManagementObject)obj;
                    if (mo["CurrentBrightness"] is byte brightness)
                    {
                        Current = brightness;
                        IsSupported = true;
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                IsSupported = false;
                AppLog.Warn($"Brightness control unavailable: {ex.Message}");
            }
            finally
            {
                _initializing = false;
            }
        });
    }

    public void Set(int percent)
    {
        if (!IsSupported || _disposed) return;
        var value = Math.Clamp(percent, 0, 100);
        _ = Task.Run(() =>
        {
            try
            {
                using var methods = new ManagementClass(@"root\WMI", "WmiMonitorBrightnessMethods", null);
                foreach (var obj in methods.GetInstances())
                {
                    using var mo = (ManagementObject)obj;
                    mo.InvokeMethod("WmiSetBrightness", new object[] { 0u, (byte)value });
                    break;
                }

                Current = value;
                BrightnessChanged?.Invoke(this, value);
            }
            catch (Exception ex)
            {
                AppLog.Warn($"Set brightness failed: {ex.Message}");
            }
        });
    }

    public void Dispose() => _disposed = true;
}

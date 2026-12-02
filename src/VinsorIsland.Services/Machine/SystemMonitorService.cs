using System.Runtime.InteropServices;
using VinsorIsland.Core.Abstractions;
using VinsorIsland.Core.Diagnostics;
using VinsorIsland.Core.Models;
using VinsorIsland.Infrastructure.Win32;
using Windows.Networking.Connectivity;

namespace VinsorIsland.Services.Machine;

/// <summary>Event-driven-ish system sampler (2s cadence). CPU via GetSystemTimes, RAM via GlobalMemoryStatusEx.</summary>
public sealed class SystemMonitorService : ISystemMonitorService
{
    private readonly object _gate = new();
    private System.Threading.Timer? _timer;
    private bool _busy;
    private bool _hasCpuSample;
    private ulong _prevIdle, _prevKernel, _prevUser;
    private bool _networkBusy;
    private DateTime _networkStamp = DateTime.MinValue;
    private bool _isInternet;
    private bool _isWifi;
    private string _wifiName = "";
    private bool _disposed;

    public SystemSnapshot Current { get; private set; } = SystemSnapshot.Empty;

    public event EventHandler<SystemSnapshot>? Updated;

    public void Start()
    {
        if (_timer != null || _disposed) return;
        SampleCpu();
        _timer = new System.Threading.Timer(_ => Tick(), null, 1200, 2000);
        AppLog.Info("System monitor started.");
    }

    public void Stop()
    {
        _timer?.Dispose();
        _timer = null;
    }

    private void Tick()
    {
        if (_busy || _disposed) return;
        _busy = true;
        try
        {
            if ((DateTime.UtcNow - _networkStamp).TotalSeconds > 8) _ = RefreshNetworkAsync();
            var snapshot = Refresh();
            Updated?.Invoke(this, snapshot);
        }
        catch (Exception ex)
        {
            AppLog.Warn($"System sample failed: {ex.Message}");
        }
        finally
        {
            _busy = false;
        }
    }

    public SystemSnapshot Refresh()
    {
        var cpu = SampleCpu();
        var mem = NativeMethods.MEMORYSTATUSEX.Create();
        NativeMethods.GlobalMemoryStatusEx(ref mem);
        var totalGb = mem.ullTotalPhys / 1024d / 1024d / 1024d;
        var usedGb = (mem.ullTotalPhys - mem.ullAvailPhys) / 1024d / 1024d / 1024d;

        var batteryPercent = -1;
        var charging = false;
        var hasBattery = false;
        if (NativeMethods.GetSystemPowerStatus(out var power))
        {
            hasBattery = power.BatteryLifePercent != 255 && (power.BatteryFlag & 128) == 0;
            if (hasBattery)
            {
                batteryPercent = Math.Min(100, (int)power.BatteryLifePercent);
                charging = power.ACLineStatus == 1;
            }
        }

        var snapshot = new SystemSnapshot
        {
            CpuPercent = Math.Round(cpu, 1),
            MemoryPercent = Math.Round((double)mem.dwMemoryLoad, 1),
            MemoryUsedGb = Math.Round(usedGb, 1),
            MemoryTotalGb = Math.Round(totalGb, 1),
            BatteryPercent = batteryPercent,
            IsCharging = charging,
            HasBattery = hasBattery,
            IsWifiConnected = _isWifi,
            IsInternetAvailable = _isInternet,
            WifiName = _wifiName,
            CapturedAt = DateTime.Now
        };

        Current = snapshot;
        return snapshot;
    }

    private double SampleCpu()
    {
        if (!NativeMethods.GetSystemTimes(out var idle, out var kernel, out var user)) return 0;
        var idleT = idle.ToUInt64();
        var kernelT = kernel.ToUInt64();
        var userT = user.ToUInt64();

        if (!_hasCpuSample)
        {
            _prevIdle = idleT;
            _prevKernel = kernelT;
            _prevUser = userT;
            _hasCpuSample = true;
            return 0;
        }

        var idleDelta = idleT - _prevIdle;
        var kernelDelta = kernelT - _prevKernel;
        var userDelta = userT - _prevUser;
        _prevIdle = idleT;
        _prevKernel = kernelT;
        _prevUser = userT;

        var total = kernelDelta + userDelta;
        if (total == 0) return 0;
        var busy = total > idleDelta ? total - idleDelta : 0;
        return Math.Clamp(busy * 100.0 / total, 0, 100);
    }

    private Task RefreshNetworkAsync()
    {
        if (_networkBusy) return Task.CompletedTask;
        _networkBusy = true;
        try
        {
            var profile = NetworkInformation.GetInternetConnectionProfile();
            var internet = false;
            var wifi = false;
            var ssid = "";
            if (profile != null)
            {
                var level = profile.GetNetworkConnectivityLevel();
                internet = level is NetworkConnectivityLevel.InternetAccess or NetworkConnectivityLevel.ConstrainedInternetAccess;
                wifi = profile.IsWlanConnectionProfile;
                if (wifi)
                {
                    try { ssid = profile.WlanConnectionProfileDetails?.GetConnectedSsid() ?? ""; }
                    catch { ssid = ""; }
                }
            }

            _isInternet = internet;
            _isWifi = wifi;
            _wifiName = ssid;
            _networkStamp = DateTime.UtcNow;
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Network probe failed: {ex.Message}");
            _networkStamp = DateTime.UtcNow;
        }
        finally
        {
            _networkBusy = false;
        }

        return Task.CompletedTask;
    }

    public void Dispose()
    {
        _disposed = true;
        Stop();
    }
}

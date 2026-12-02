using System.Diagnostics;
using VinsorIsland.Core.Abstractions;
using VinsorIsland.Core.Diagnostics;
using Windows.Devices.Radios;

namespace VinsorIsland.Services.Devices;

/// <summary>
/// Wi-Fi and Bluetooth radios. Reading state generally works; toggling may be
/// restricted by Windows for unpackaged desktop apps, so every write is guarded.
/// </summary>
public sealed class ConnectivityService : IConnectivityService
{
    private Radio? _wifi;
    private Radio? _bluetooth;
    private bool _disposed;

    public bool WifiAvailable => _wifi != null;
    public bool BluetoothAvailable => _bluetooth != null;
    public bool WifiEnabled => _wifi?.State == RadioState.On;
    public bool BluetoothEnabled => _bluetooth?.State == RadioState.On;

    public event EventHandler? StateChanged;

    public async Task InitializeAsync()
    {
        try
        {
            var radios = await Radio.GetRadiosAsync().AsTask().ConfigureAwait(false);
            foreach (var radio in radios)
            {
                switch (radio.Kind)
                {
                    case RadioKind.WiFi:
                        _wifi = radio;
                        break;
                    case RadioKind.Bluetooth:
                        _bluetooth = radio;
                        break;
                }

                radio.StateChanged += (_, _) => StateChanged?.Invoke(this, EventArgs.Empty);
            }

            AppLog.Info($"Radios: Wi-Fi={WifiAvailable}, Bluetooth={BluetoothAvailable}.");
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Radio enumeration failed: {ex.Message}");
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task ToggleWifiAsync()
    {
        if (_disposed || _wifi == null) return;
        try
        {
            var target = _wifi.State == RadioState.On ? RadioState.Off : RadioState.On;
            await _wifi.SetStateAsync(target).AsTask().ConfigureAwait(false);
            AppLog.Info($"Wi-Fi radio set to {target}.");
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Wi-Fi toggle not permitted: {ex.Message}");
            OpenSettings("ms-settings:network-wifi");
        }
    }

    public async Task ToggleBluetoothAsync()
    {
        if (_disposed || _bluetooth == null) return;
        try
        {
            var target = _bluetooth.State == RadioState.On ? RadioState.Off : RadioState.On;
            await _bluetooth.SetStateAsync(target).AsTask().ConfigureAwait(false);
            AppLog.Info($"Bluetooth radio set to {target}.");
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Bluetooth toggle not permitted: {ex.Message}");
            OpenSettings("ms-settings:bluetooth");
        }
    }

    private static void OpenSettings(string uri)
    {
        try
        {
            Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Could not open Windows settings: {ex.Message}");
        }
    }

    public void Dispose()
    {
        _disposed = true;
        _wifi = null;
        _bluetooth = null;
    }
}

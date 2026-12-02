using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using VinsorIsland.Core.Abstractions;
using VinsorIsland.Core.Diagnostics;
using VinsorIsland.Core.Models;

namespace VinsorIsland.Services.Weather;

/// <summary>Live weather through Open-Meteo (no API key required).</summary>
public sealed class WeatherService : IWeatherService
{
    private readonly HttpClient _http;
    private readonly Dictionary<string, (double Lat, double Lon, string Name)> _geocodeCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _gate = new();
    private System.Threading.Timer? _timer;
    private bool _disposed;
    private bool _refreshBusy;
    private DateTime _lastRefresh = DateTime.MinValue;

    public WeatherService()
    {
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("VinsorIsland/1.0 (Windows)");
    }

    public WeatherInfo? Current { get; private set; }
    public bool IsAvailable { get; private set; } = true;
    public string Location { get; set; } = "London";

    public event EventHandler<WeatherInfo?>? Updated;

    public void Start()
    {
        if (_disposed || _timer != null) return;
        // First fetch shortly after launch, then keep it fresh every 20 minutes.
        _timer = new System.Threading.Timer(_ => _ = RefreshAsync(force: true), null,
            500, (int)TimeSpan.FromMinutes(20).TotalMilliseconds);
    }

    public void Stop()
    {
        _timer?.Dispose();
        _timer = null;
    }

    public async Task RefreshAsync(bool force = false)
    {
        if (_disposed || _refreshBusy) return;
        if (!force && Current != null && (DateTime.UtcNow - _lastRefresh).TotalMinutes < 20) return;

        _refreshBusy = true;
        try
        {
            var location = Location;
            if (string.IsNullOrWhiteSpace(location)) location = "London";

            var geo = await ResolveLocationAsync(location).ConfigureAwait(false);
            if (geo == null)
            {
                IsAvailable = false;
                Updated?.Invoke(this, null);
                return;
            }

            var (lat, lon, name) = geo.Value;
            var url = $"https://api.open-meteo.com/v1/forecast?latitude={lat.ToString(CultureInfo.InvariantCulture)}" +
                      $"&longitude={lon.ToString(CultureInfo.InvariantCulture)}&current=temperature_2m,weather_code&timezone=auto";

            using var response = await _http.GetAsync(url).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
            using var doc = await JsonDocument.ParseAsync(stream).ConfigureAwait(false);

            if (!doc.RootElement.TryGetProperty("current", out var current)) return;
            var temp = current.GetProperty("temperature_2m").GetDouble();
            var code = current.GetProperty("weather_code").GetInt32();

            var info = new WeatherInfo
            {
                Location = name,
                TemperatureC = temp,
                Code = code,
                Condition = Describe(code),
                UpdatedAt = DateTime.Now
            };

            IsAvailable = true;
            Current = info;
            _lastRefresh = DateTime.UtcNow;
            Updated?.Invoke(this, info);
        }
        catch (Exception ex)
        {
            IsAvailable = false;
            AppLog.Warn($"Weather refresh failed: {ex.Message}");
        }
        finally
        {
            _refreshBusy = false;
        }
    }

    private async Task<(double Lat, double Lon, string Name)?> ResolveLocationAsync(string location)
    {
        lock (_gate)
        {
            if (_geocodeCache.TryGetValue(location, out var cached)) return cached;
        }

        try
        {
            var url = $"https://geocoding-api.open-meteo.com/v1/search?name={Uri.EscapeDataString(location)}&count=1&language=en&format=json";
            using var response = await _http.GetAsync(url).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
            using var doc = await JsonDocument.ParseAsync(stream).ConfigureAwait(false);

            if (!doc.RootElement.TryGetProperty("results", out var results) || results.GetArrayLength() == 0) return null;
            var first = results[0];
            var lat = first.GetProperty("latitude").GetDouble();
            var lon = first.GetProperty("longitude").GetDouble();
            var name = first.TryGetProperty("name", out var n) ? n.GetString() ?? location : location;
            if (first.TryGetProperty("country_code", out var cc) && cc.GetString() is { Length: > 0 } code)
            {
                name = $"{name}, {code}";
            }

            var result = (lat, lon, name);
            lock (_gate) _geocodeCache[location] = result;
            return result;
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Geocoding failed for '{location}': {ex.Message}");
            return null;
        }
    }

    public static string Describe(int code) => code switch
    {
        0 => "Clear",
        1 => "Mostly clear",
        2 => "Partly cloudy",
        3 => "Overcast",
        45 or 48 => "Fog",
        51 or 53 or 55 => "Drizzle",
        56 or 57 => "Freezing drizzle",
        61 => "Light rain",
        63 => "Rain",
        65 => "Heavy rain",
        66 or 67 => "Freezing rain",
        71 => "Light snow",
        73 => "Snow",
        75 => "Heavy snow",
        77 => "Snow grains",
        80 or 81 => "Showers",
        82 => "Heavy showers",
        85 or 86 => "Snow showers",
        95 => "Thunderstorm",
        96 or 99 => "Thunderstorm",
        _ => "Weather"
    };

    public static string Glyph(int code) => code switch
    {
        0 or 1 => "\uE706",
        2 => "\uE753",
        3 => "\uE753",
        45 or 48 => "\uE9CB",
        51 or 53 or 55 or 56 or 57 => "\uE9C4",
        61 or 63 or 65 or 66 or 67 or 80 or 81 or 82 => "\uE9C4",
        71 or 73 or 75 or 77 or 85 or 86 => "\uE9C8",
        95 or 96 or 99 => "\uE9C6",
        _ => "\uE706"
    };

    public void Dispose()
    {
        _disposed = true;
        Stop();
        _http.Dispose();
    }
}

using System.Globalization;
using System.Text.Json;
using BikeRoutes.Api.Models;

namespace BikeRoutes.Api.Services;

/// <summary>
/// Pobiera aktualny wiatr z darmowego Open-Meteo (bez klucza API).
/// Kierunek wiatru to azymut, Z KTÓREGO wieje — jadąc w tym kierunku jedziemy „pod wiatr".
/// </summary>
public sealed class WeatherClient
{
    private readonly HttpClient _http;
    private readonly ILogger<WeatherClient> _log;

    public WeatherClient(HttpClient http, ILogger<WeatherClient> log)
    {
        _http = http;
        _log = log;
        _http.Timeout = TimeSpan.FromSeconds(10);
    }

    public async Task<WindInfo?> GetWindAsync(double lat, double lng, CancellationToken ct = default)
    {
        var inv = CultureInfo.InvariantCulture;
        var url = "https://api.open-meteo.com/v1/forecast" +
                  $"?latitude={lat.ToString(inv)}&longitude={lng.ToString(inv)}" +
                  "&current=wind_speed_10m,wind_direction_10m&wind_speed_unit=kmh";
        try
        {
            using var resp = await _http.GetAsync(url, ct);
            if (!resp.IsSuccessStatusCode) return null;

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            var cur = doc.RootElement.GetProperty("current");
            var speed = cur.GetProperty("wind_speed_10m").GetDouble();
            var dir = cur.GetProperty("wind_direction_10m").GetDouble();
            return new WindInfo(Math.Round(speed), (int)Math.Round(dir), GeoUtils.Cardinal(dir));
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Nie udało się pobrać danych o wietrze z Open-Meteo.");
            return null;
        }
    }
}

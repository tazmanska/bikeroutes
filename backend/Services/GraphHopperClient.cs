using System.Text;
using System.Text.Json;

namespace BikeRoutes.Api.Services;

/// <summary>Przedział nawierzchni: punkty [From, To) mają nawierzchnię Value.</summary>
public sealed record SurfaceInterval(int From, int To, string? Value);

/// <summary>Uproszczona reprezentacja jednej ścieżki (path) zwróconej przez GraphHopper.</summary>
public sealed class GhPath
{
    public double DistanceM { get; init; }
    public long TimeMs { get; init; }
    public double Ascend { get; init; }
    public double Descend { get; init; }

    /// <summary>Punkty trasy jako [lng, lat, ele?] (GeoJSON, points_encoded=false).</summary>
    public List<double[]> Coordinates { get; init; } = new();

    /// <summary>Przedziały nawierzchni (details=surface); puste, gdy niedostępne.</summary>
    public List<SurfaceInterval> Surfaces { get; init; } = new();
}

public sealed class GraphHopperException : Exception
{
    public GraphHopperException(string message) : base(message) { }
}

/// <summary>
/// Typowany klient HTTP do samodzielnie hostowanego GraphHoppera.
/// Buduje elastyczne zapytania POST /route (custom_model, round_trip itd.).
/// </summary>
public sealed class GraphHopperClient
{
    private readonly HttpClient _http;
    private readonly ILogger<GraphHopperClient> _log;
    private static readonly JsonSerializerOptions JsonOpts = new() { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull };

    public GraphHopperClient(HttpClient http, IConfiguration cfg, ILogger<GraphHopperClient> log)
    {
        _http = http;
        _log = log;
        var baseUrl = cfg["GraphHopper:BaseUrl"] ?? "http://localhost:8989";
        _http.BaseAddress = new Uri(baseUrl);
        _http.Timeout = TimeSpan.FromSeconds(120);
    }

    /// <summary>Zwraca pierwszą (najlepszą) ścieżkę.</summary>
    public async Task<GhPath> RouteAsync(IDictionary<string, object?> body, CancellationToken ct = default)
        => (await RouteManyAsync(body, ct))[0];

    /// <summary>Zwraca wszystkie ścieżki (np. dla algorithm=alternative_route).</summary>
    public async Task<List<GhPath>> RouteManyAsync(IDictionary<string, object?> body, CancellationToken ct = default)
    {
        var json = JsonSerializer.Serialize(body, JsonOpts);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        HttpResponseMessage resp;
        try
        {
            resp = await _http.PostAsync("/route", content, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new GraphHopperException(
                "Nie można połączyć się z GraphHopperem. Sprawdź, czy usługa jest uruchomiona i zakończyła import mapy.");
        }

        var payload = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
        {
            _log.LogWarning("GraphHopper {Status}: {Body}", resp.StatusCode, payload);
            throw new GraphHopperException($"GraphHopper ({(int)resp.StatusCode}): {ExtractMessage(payload)}");
        }
        return ParseAll(payload);
    }

    private static List<GhPath> ParseAll(string payload)
    {
        using var doc = JsonDocument.Parse(payload);
        if (!doc.RootElement.TryGetProperty("paths", out var paths) || paths.GetArrayLength() == 0)
            throw new GraphHopperException("GraphHopper nie zwrócił żadnej trasy dla podanych parametrów.");

        var result = new List<GhPath>();
        foreach (var p in paths.EnumerateArray())
        {
            var coords = new List<double[]>();
            foreach (var c in p.GetProperty("points").GetProperty("coordinates").EnumerateArray())
            {
                coords.Add(c.EnumerateArray().Select(x => x.GetDouble()).ToArray());
            }

            result.Add(new GhPath
            {
                DistanceM = p.GetProperty("distance").GetDouble(),
                TimeMs = p.GetProperty("time").GetInt64(),
                Ascend = p.TryGetProperty("ascend", out var a) ? a.GetDouble() : 0,
                Descend = p.TryGetProperty("descend", out var d) ? d.GetDouble() : 0,
                Coordinates = coords,
                Surfaces = ParseSurfaces(p)
            });
        }
        return result;
    }

    private static List<SurfaceInterval> ParseSurfaces(JsonElement path)
    {
        var list = new List<SurfaceInterval>();
        if (!path.TryGetProperty("details", out var details) ||
            !details.TryGetProperty("surface", out var surface))
            return list;

        foreach (var iv in surface.EnumerateArray())
        {
            if (iv.GetArrayLength() < 3) continue;
            var from = iv[0].GetInt32();
            var to = iv[1].GetInt32();
            var val = iv[2].ValueKind == JsonValueKind.Null ? null : iv[2].GetString();
            list.Add(new SurfaceInterval(from, to, val));
        }
        return list;
    }

    private static string ExtractMessage(string payload)
    {
        try
        {
            using var doc = JsonDocument.Parse(payload);
            if (doc.RootElement.TryGetProperty("message", out var m))
                return m.GetString() ?? payload;
        }
        catch { /* ignore, zwróć surowy fragment poniżej */ }
        return payload.Length > 300 ? payload[..300] : payload;
    }
}

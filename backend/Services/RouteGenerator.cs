using BikeRoutes.Api.Data;
using BikeRoutes.Api.Models;

namespace BikeRoutes.Api.Services;

/// <summary>
/// Buduje zapytania do GraphHoppera dla trzech trybów (pętla / tam i z powrotem / A→B).
/// Każdy tryb generuje do kilku różnych wariantów, unika wariantów już pokazanych
/// (ExcludeSeeds), analizuje nawierzchnię, obsługuje "powrót z wiatrem" oraz mapuje
/// suwak "górzystości" i preferencje nawierzchni na custom_model.
/// </summary>
public sealed class RouteGenerator
{
    private const string Profile = "racingbike";

    // Nawierzchnie szorstkie / niepożądane dla roweru szosowego.
    private static readonly HashSet<string> RoughSurfaces = new(StringComparer.OrdinalIgnoreCase)
    {
        "gravel", "fine_gravel", "compacted", "dirt", "ground", "earth", "mud", "sand",
        "grass", "unpaved", "pebblestone", "cobblestone", "sett", "wood", "clay", "woodchips"
    };

    private readonly GraphHopperClient _gh;
    private readonly WeatherClient _weather;
    private readonly SettingsStore _settings;

    public RouteGenerator(GraphHopperClient gh, WeatherClient weather, SettingsStore settings)
    {
        _gh = gh;
        _weather = weather;
        _settings = settings;
    }

    public Task<List<RouteCandidate>> GenerateAsync(GenerateRequest req, CancellationToken ct)
    {
        var opt = _settings.Get();

        // Limit długości dotyczy trybów, w których użytkownik podaje dystans (pętla / tam i z powrotem).
        if ((req.Mode == "loop" || req.Mode == "outback") && req.DistanceKm > opt.MaxDistanceKm)
            throw new ArgumentException($"Maksymalna długość trasy to {opt.MaxDistanceKm:0.#} km.");

        return req.Mode switch
        {
            "loop" => GenerateLoopAsync(req, opt, ct),
            "outback" => GenerateOutBackAsync(req, opt, ct),
            "ptp" => GeneratePointToPointAsync(req, opt, ct),
            _ => throw new ArgumentException($"Nieznany tryb trasy: {req.Mode}")
        };
    }

    private static int VariantCount(GenerateRequest req) => Math.Clamp(req.Candidates ?? 3, 1, 5);

    // ---- Pętla: losujemy ziarna round_trip, akceptujemy trasy bliskie żądanej długości,
    //      a odstające pomijamy i próbujemy kolejnych — w ramach twardego budżetu czasu. ----
    private async Task<List<RouteCandidate>> GenerateLoopAsync(GenerateRequest req, GenerationOptions opt, CancellationToken ct)
    {
        var count = VariantCount(req);
        var exclude = new HashSet<int>(req.ExcludeSeeds ?? Array.Empty<int>());
        var rnd = new Random();
        var targetM = req.DistanceKm * 1000.0;

        // Twardy budżet czasu — anuluje też trwające zapytanie do GraphHoppera.
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(opt.LoopBudgetSeconds));
        var token = cts.Token;

        var accepted = new List<RouteCandidate>();   // w tolerancji
        var pool = new List<RouteCandidate>();        // wszystkie udane (do uzupełnienia najbliższymi)
        var attempts = 0;
        var maxAttempts = count * 15;

        while (accepted.Count < count && attempts < maxAttempts && !token.IsCancellationRequested)
        {
            attempts++;
            var seed = rnd.Next(1, 1_000_000);
            if (!exclude.Add(seed)) continue; // pomiń już użyte/wylosowane ziarno

            RouteCandidate candidate;
            try
            {
                var body = BaseBody(req);
                body["points"] = new[] { new[] { req.StartLng, req.StartLat } };
                body["algorithm"] = "round_trip";
                body["round_trip.distance"] = targetM;
                body["round_trip.seed"] = seed;

                var path = await _gh.RouteAsync(body, token);
                candidate = ToCandidate(path, seed, opt.AvgSpeedKmh);
            }
            catch (GraphHopperException)
            {
                // Rzadka sieć / anulowanie po przekroczeniu budżetu — próbujemy dalej (pętla i tak
                // zakończy się przez warunek budżetu/liczby prób).
                continue;
            }

            pool.Add(candidate);
            var deviation = Math.Abs(candidate.DistanceKm * 1000.0 - targetM) / targetM;
            if (deviation <= opt.LoopTolerance)
                accepted.Add(candidate);
        }

        // Jeśli nie zebrano dość tras w tolerancji — uzupełnij najbliższymi celowi z puli.
        if (accepted.Count < count)
        {
            var fill = pool
                .Where(c => !accepted.Contains(c))
                .OrderBy(c => Math.Abs(c.DistanceKm * 1000.0 - targetM))
                .Take(count - accepted.Count);
            accepted.AddRange(fill);
        }

        if (accepted.Count == 0)
            throw new GraphHopperException(
                "Nie udało się wygenerować pętli dla tych parametrów. Spróbuj innej długości, mniej " +
                "skrajnego profilu górzystości albo innego punktu startu (bliżej sieci dróg).");

        // Najbliższe żądanej długości na początku listy.
        return accepted
            .OrderBy(c => Math.Abs(c.DistanceKm * 1000.0 - targetM))
            .ToList();
    }

    // ---- Tam i z powrotem: różne azymuty; opcjonalnie wyjazd pod wiatr ----
    private async Task<List<RouteCandidate>> GenerateOutBackAsync(GenerateRequest req, GenerationOptions opt, CancellationToken ct)
    {
        var count = VariantCount(req);
        var exclude = req.ExcludeSeeds ?? Array.Empty<int>();

        WindInfo? wind = null;
        double? preferred = req.Bearing;
        if (req.ReturnWithWind)
        {
            wind = await _weather.GetWindAsync(req.StartLat, req.StartLng, ct);
            // Kierunek wiatru = azymut, z którego wieje. Jadąc w tę stronę jedziemy pod wiatr,
            // więc powrót jest z wiatrem.
            if (wind != null) preferred = wind.DirectionDeg;
        }

        var bearings = PickBearings(count, exclude, preferred);
        var half = req.DistanceKm * 1000.0 / 2.0;
        var results = new List<RouteCandidate>();

        foreach (var bearing in bearings)
        {
            var (destLat, destLng) = GeoUtils.Destination(req.StartLat, req.StartLng, bearing, half);

            var outBody = BaseBody(req);
            outBody["points"] = new[] { new[] { req.StartLng, req.StartLat }, new[] { destLng, destLat } };
            var outLeg = await _gh.RouteAsync(outBody, ct);

            // Zawróć od faktycznie osiągniętego punktu (dosnapowanego do sieci dróg).
            var turn = outLeg.Coordinates[^1];
            var backBody = BaseBody(req);
            backBody["points"] = new[] { new[] { turn[0], turn[1] }, new[] { req.StartLng, req.StartLat } };
            var backLeg = await _gh.RouteAsync(backBody, ct);

            var candidate = CombineLegs(new[] { outLeg, backLeg }, bearing, opt.AvgSpeedKmh);
            candidate.Wind = wind;
            results.Add(candidate);
        }
        return results;
    }

    // ---- A→B: warianty przez algorithm=alternative_route ----
    private async Task<List<RouteCandidate>> GeneratePointToPointAsync(GenerateRequest req, GenerationOptions opt, CancellationToken ct)
    {
        if (req.EndLat is not double eLat || req.EndLng is not double eLng)
            throw new ArgumentException("Tryb A→B wymaga wskazania punktu mety.");

        var count = VariantCount(req);
        var body = BaseBody(req);
        body["points"] = new[] { new[] { req.StartLng, req.StartLat }, new[] { eLng, eLat } };

        if (count > 1)
        {
            body["algorithm"] = "alternative_route";
            body["alternative_route.max_paths"] = count;
            body["alternative_route.max_weight_factor"] = 1.8;
            body["alternative_route.max_share_factor"] = 0.8;
        }

        var paths = await _gh.RouteManyAsync(body, ct);
        return paths.Select(p => ToCandidate(p, null, opt.AvgSpeedKmh)).ToList();
    }

    // Wybiera 'count' azymutów oddalonych od siebie i od już użytych (ExcludeSeeds jako kierunki).
    private static List<int> PickBearings(int count, IReadOnlyCollection<int> exclude, double? preferred)
    {
        var result = new List<int>();
        var rnd = new Random();

        bool FarEnough(int b) =>
            result.All(x => AngularDist(x, b) >= 30) &&
            exclude.All(x => AngularDist(x, b) >= 25);

        if (preferred is double p)
        {
            foreach (var off in new[] { 0, 45, -45, 90, -90 })
            {
                if (result.Count >= count) break;
                var b = ((int)Math.Round(p) + off + 360) % 360;
                if (FarEnough(b)) result.Add(b);
            }
        }

        var attempts = 0;
        while (result.Count < count && attempts < 300)
        {
            attempts++;
            var b = rnd.Next(0, 360);
            if (FarEnough(b)) result.Add(b);
        }
        // Awaryjnie (rzadka sieć / dużo wykluczeń) — dobierz cokolwiek, by mieć żądaną liczbę.
        while (result.Count < count) result.Add(rnd.Next(0, 360));
        return result;
    }

    private static int AngularDist(int a, int b)
    {
        var d = Math.Abs(a - b) % 360;
        return Math.Min(d, 360 - d);
    }

    private Dictionary<string, object?> BaseBody(GenerateRequest req) => new()
    {
        ["profile"] = Profile,
        ["ch.disable"] = true,        // wymagane dla custom_model / round_trip / alternative_route
        ["elevation"] = true,
        ["points_encoded"] = false,   // punkty jako GeoJSON [lng, lat, ele]
        ["instructions"] = false,
        ["details"] = new[] { "surface" },
        ["custom_model"] = BuildCustomModel(req.Hilliness, req.AvoidUnpaved)
    };

    /// <summary>
    /// Suwak górzystości 0–100 (oparty na max_slope — bezwzględnej stromiźnie odcinka):
    ///  - &lt; 50 "płasko": mocno karze strome odcinki,
    ///  - &gt; 50 "górzysto": mocno karze odcinki płaskie, by router szukał podjazdów.
    /// Przy skrajnych wartościach (0 lub 100) kary sięgają ×0.1 → warianty tak płaskie/górzyste,
    /// jak pozwala sieć dróg. Mnożniki priorytetu są w [0,1] (bezpieczne dla GraphHoppera).
    /// </summary>
    private static Dictionary<string, object?> BuildCustomModel(int hilliness, bool avoidUnpaved)
    {
        hilliness = Math.Clamp(hilliness, 0, 100);
        var priority = new List<object>();

        if (avoidUnpaved)
        {
            priority.Add(new Dictionary<string, object>
            {
                ["if"] = "surface == DIRT || surface == GRAVEL || surface == GROUND || surface == SAND || surface == UNPAVED",
                ["multiply_by"] = 0.1
            });
            priority.Add(new Dictionary<string, object>
            {
                ["if"] = "road_class == TRACK || road_class == PATH",
                ["multiply_by"] = 0.15
            });
        }

        if (hilliness < 50)
        {
            var s = (50 - hilliness) / 50.0; // 0..1
            priority.Add(new Dictionary<string, object>
            {
                ["if"] = "max_slope >= 8",
                ["multiply_by"] = Math.Round(1 - 0.9 * s, 3)
            });
            priority.Add(new Dictionary<string, object>
            {
                ["else_if"] = "max_slope >= 4",
                ["multiply_by"] = Math.Round(1 - 0.6 * s, 3)
            });
        }
        else if (hilliness > 50)
        {
            var s = (hilliness - 50) / 50.0; // 0..1
            priority.Add(new Dictionary<string, object>
            {
                ["if"] = "max_slope < 2",
                ["multiply_by"] = Math.Round(1 - 0.9 * s, 3)
            });
            priority.Add(new Dictionary<string, object>
            {
                ["else_if"] = "max_slope < 5",
                ["multiply_by"] = Math.Round(1 - 0.5 * s, 3)
            });
        }

        return new Dictionary<string, object?> { ["priority"] = priority };
    }

    private static int DurationMin(double distanceKm, double avgSpeedKmh)
        => (int)Math.Round(distanceKm / Math.Max(1, avgSpeedKmh) * 60.0);

    private static RouteCandidate ToCandidate(GhPath p, int? seed, double avgSpeedKmh)
    {
        var coords = p.Coordinates.Select(c => c.ToArray()).ToArray();
        var (unpavedKm, segments) = AnalyzeSurfaces(coords, p.Surfaces);
        var distanceKm = Math.Round(p.DistanceM / 1000.0, 2);
        return new RouteCandidate
        {
            DistanceKm = distanceKm,
            AscentM = Math.Round(p.Ascend),
            DescentM = Math.Round(p.Descend),
            DurationMin = DurationMin(distanceKm, avgSpeedKmh),
            Coordinates = coords,
            Seed = seed,
            UnpavedKm = unpavedKm,
            UnpavedSegments = segments
        };
    }

    private static RouteCandidate CombineLegs(IReadOnlyList<GhPath> legs, int? seed, double avgSpeedKmh)
    {
        var coords = new List<double[]>();
        var surfaces = new List<SurfaceInterval>();
        double dist = 0, asc = 0, desc = 0;

        for (var i = 0; i < legs.Count; i++)
        {
            var leg = legs[i];
            dist += leg.DistanceM;
            asc += leg.Ascend;
            desc += leg.Descend;

            var offset = coords.Count > 0 ? coords.Count - 1 : 0; // zdublowany punkt łączenia usuwamy
            for (var j = 0; j < leg.Coordinates.Count; j++)
            {
                if (i > 0 && j == 0) continue;
                coords.Add(leg.Coordinates[j]);
            }
            foreach (var s in leg.Surfaces)
                surfaces.Add(i == 0 ? s : s with { From = s.From + offset, To = s.To + offset });
        }

        var arr = coords.ToArray();
        var (unpavedKm, segments) = AnalyzeSurfaces(arr, surfaces);
        var distanceKm = Math.Round(dist / 1000.0, 2);
        return new RouteCandidate
        {
            DistanceKm = distanceKm,
            AscentM = Math.Round(asc),
            DescentM = Math.Round(desc),
            DurationMin = DurationMin(distanceKm, avgSpeedKmh),
            Coordinates = arr,
            Seed = seed,
            UnpavedKm = unpavedKm,
            UnpavedSegments = segments
        };
    }

    /// <summary>Sumuje długość odcinków o szorstkiej nawierzchni i zwraca ich listę do podświetlenia.</summary>
    private static (double unpavedKm, List<SurfaceSegment> segments) AnalyzeSurfaces(
        double[][] coords, IReadOnlyList<SurfaceInterval> intervals)
    {
        var segments = new List<SurfaceSegment>();
        double totalM = 0;

        foreach (var iv in intervals)
        {
            if (iv.Value is null || !RoughSurfaces.Contains(iv.Value)) continue;

            double segM = 0;
            for (var i = iv.From; i < iv.To && i + 1 < coords.Length; i++)
                segM += GeoUtils.HaversineM(coords[i], coords[i + 1]);

            totalM += segM;
            segments.Add(new SurfaceSegment
            {
                Surface = iv.Value,
                From = iv.From,
                To = iv.To,
                Km = Math.Round(segM / 1000.0, 2)
            });
        }

        return (Math.Round(totalM / 1000.0, 2), segments);
    }
}

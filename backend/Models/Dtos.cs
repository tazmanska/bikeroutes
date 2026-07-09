namespace BikeRoutes.Api.Models;

/// <summary>Tryb generowania: "loop" (pętla), "outback" (tam i z powrotem), "ptp" (start → meta).</summary>
public sealed record GenerateRequest(
    string Mode,
    double StartLat,
    double StartLng,
    double? EndLat,
    double? EndLng,
    double DistanceKm,
    int Hilliness,
    bool AvoidUnpaved = true,
    double? Bearing = null,
    int? Candidates = 3,
    // Ziarna/azymuty wariantów pokazanych już użytkownikowi — kolejne generowanie ich unika,
    // dzięki czemu za każdym razem powstają nowe, nie powtarzające się trasy.
    int[]? ExcludeSeeds = null,
    // Tryb "tam i z powrotem": wyjazd pod wiatr, powrót z wiatrem (tylko dla outback).
    bool ReturnWithWind = false
);

/// <summary>Aktualny wiatr w punkcie startu (Open-Meteo).</summary>
public sealed record WindInfo(double SpeedKmh, int DirectionDeg, string FromCardinal);

/// <summary>Odcinek trasy o niepożądanej (nieutwardzonej/szorstkiej) nawierzchni.</summary>
public sealed class SurfaceSegment
{
    public string Surface { get; set; } = "";
    public int From { get; set; }   // indeks początkowy w tablicy Coordinates
    public int To { get; set; }     // indeks końcowy
    public double Km { get; set; }
}

/// <summary>Pojedynczy wariant wygenerowanej trasy. Coordinates: tablica [lng, lat, ele].</summary>
public sealed class RouteCandidate
{
    public double DistanceKm { get; set; }
    public double AscentM { get; set; }
    public double DescentM { get; set; }
    public int DurationMin { get; set; }
    public double[][] Coordinates { get; set; } = Array.Empty<double[]>();
    public int? Seed { get; set; }

    // Ostrzeżenia o nawierzchni.
    public double UnpavedKm { get; set; }
    public List<SurfaceSegment> UnpavedSegments { get; set; } = new();

    // Wiatr (ustawiany tylko dla trybu "powrót z wiatrem").
    public WindInfo? Wind { get; set; }
}

public sealed record SaveRouteRequest(
    string Name,
    string Mode,
    RouteCandidate Route,
    int Hilliness,
    bool AvoidUnpaved
);

public sealed class SavedRoute
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Mode { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public double DistanceKm { get; set; }
    public double AscentM { get; set; }
    public double DescentM { get; set; }
    public int DurationMin { get; set; }
    public int Hilliness { get; set; }
    public bool AvoidUnpaved { get; set; }
    public double[][] Coordinates { get; set; } = Array.Empty<double[]>();
}

namespace BikeRoutes.Api.Models;

/// <summary>Parametry generowania tras (sekcja "Generation" w appsettings) — zmienne bez rekompilacji.</summary>
public sealed class GenerationOptions
{
    public const string SectionName = "Generation";

    /// <summary>Dopuszczalne odchylenie długości pętli od żądanej (0.10 = ±10%).</summary>
    public double LoopTolerance { get; set; } = 0.10;

    /// <summary>Twardy budżet czasu na generowanie pętli (sekundy).</summary>
    public int LoopBudgetSeconds { get; set; } = 10;

    /// <summary>Maksymalna dopuszczalna długość trasy (km) dla pętli i "tam i z powrotem".</summary>
    public double MaxDistanceKm { get; set; } = 50;

    /// <summary>Średnia prędkość (km/h) do szacowania czasu przejazdu.</summary>
    public double AvgSpeedKmh { get; set; } = 22;
}

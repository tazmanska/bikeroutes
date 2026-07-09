namespace BikeRoutes.Api.Services;

public static class GeoUtils
{
    private const double EarthRadiusM = 6371000.0;

    /// <summary>
    /// Punkt docelowy dla zadanego startu, azymutu (stopnie, 0 = północ) i dystansu (metry).
    /// Wzór na "destination point" po wielkim okręgu.
    /// </summary>
    public static (double lat, double lng) Destination(double lat, double lng, double bearingDeg, double distanceM)
    {
        var d = distanceM / EarthRadiusM;
        var brng = DegToRad(bearingDeg);
        var lat1 = DegToRad(lat);
        var lng1 = DegToRad(lng);

        var lat2 = Math.Asin(Math.Sin(lat1) * Math.Cos(d) +
                             Math.Cos(lat1) * Math.Sin(d) * Math.Cos(brng));
        var lng2 = lng1 + Math.Atan2(Math.Sin(brng) * Math.Sin(d) * Math.Cos(lat1),
                                     Math.Cos(d) - Math.Sin(lat1) * Math.Sin(lat2));

        return (RadToDeg(lat2), NormalizeLng(RadToDeg(lng2)));
    }

    /// <summary>Odległość (metry) między dwoma punktami [lng, lat, ...] wzorem haversine.</summary>
    public static double HaversineM(double[] a, double[] b)
    {
        var lat1 = DegToRad(a[1]);
        var lat2 = DegToRad(b[1]);
        var dLat = DegToRad(b[1] - a[1]);
        var dLng = DegToRad(b[0] - a[0]);
        var h = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(lat1) * Math.Cos(lat2) * Math.Sin(dLng / 2) * Math.Sin(dLng / 2);
        return 2 * EarthRadiusM * Math.Asin(Math.Min(1, Math.Sqrt(h)));
    }

    /// <summary>Kierunek świata (PL) dla azymutu 0–360°, z którego wieje wiatr.</summary>
    public static string Cardinal(double deg)
    {
        string[] dirs = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
        return dirs[(int)Math.Round(((deg % 360) / 45.0)) % 8];
    }

    private static double DegToRad(double deg) => deg * Math.PI / 180.0;
    private static double RadToDeg(double rad) => rad * 180.0 / Math.PI;
    private static double NormalizeLng(double lng) => ((lng + 540.0) % 360.0) - 180.0;
}

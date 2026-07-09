using System.Globalization;
using System.Text;
using BikeRoutes.Api.Models;

namespace BikeRoutes.Api.Services;

/// <summary>Buduje plik GPX 1.1 (track z wysokościami) z zapisanej geometrii trasy.</summary>
public sealed class GpxExporter
{
    private static readonly CultureInfo Ci = CultureInfo.InvariantCulture;

    public string ToGpx(SavedRoute route)
    {
        var sb = new StringBuilder();
        sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
        sb.AppendLine("<gpx version=\"1.1\" creator=\"BikeRoutes\" xmlns=\"http://www.topografix.com/GPX/1/1\">");
        sb.AppendLine("  <metadata>");
        sb.AppendLine($"    <name>{Escape(route.Name)}</name>");
        sb.AppendLine($"    <time>{route.CreatedAt.ToUniversalTime():yyyy-MM-ddTHH:mm:ssZ}</time>");
        sb.AppendLine("  </metadata>");
        sb.AppendLine("  <trk>");
        sb.AppendLine($"    <name>{Escape(route.Name)}</name>");
        sb.AppendLine("    <trkseg>");

        foreach (var c in route.Coordinates)
        {
            // c = [lng, lat, ele?]
            var lat = c[1].ToString("F7", Ci);
            var lon = c[0].ToString("F7", Ci);
            if (c.Length > 2)
            {
                var ele = c[2].ToString("F1", Ci);
                sb.AppendLine($"      <trkpt lat=\"{lat}\" lon=\"{lon}\"><ele>{ele}</ele></trkpt>");
            }
            else
            {
                sb.AppendLine($"      <trkpt lat=\"{lat}\" lon=\"{lon}\" />");
            }
        }

        sb.AppendLine("    </trkseg>");
        sb.AppendLine("  </trk>");
        sb.AppendLine("</gpx>");
        return sb.ToString();
    }

    private static string Escape(string s) => System.Security.SecurityElement.Escape(s) ?? s;
}

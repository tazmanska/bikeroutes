using System.Text.Json;
using BikeRoutes.Api.Models;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;

namespace BikeRoutes.Api.Data;

/// <summary>
/// Ustawienia generowania edytowalne z UI, trwale zapisane w SQLite.
/// Przy pierwszym uruchomieniu zasiewane wartościami z konfiguracji (appsettings / env).
/// </summary>
public sealed class SettingsStore
{
    private const string Key = "generation";
    private readonly string _connString;
    private readonly GenerationOptions _defaults;
    private readonly object _lock = new();

    public SettingsStore(IConfiguration cfg, IOptions<GenerationOptions> defaults)
    {
        var path = cfg["Database:Path"] ?? "bikeroutes.db";
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        _connString = new SqliteConnectionStringBuilder { DataSource = path }.ToString();
        _defaults = defaults.Value;
    }

    public void EnsureCreated()
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "CREATE TABLE IF NOT EXISTS Settings (Key TEXT PRIMARY KEY, ValueJson TEXT NOT NULL);";
        cmd.ExecuteNonQuery();

        // Zasiej domyślne, jeśli brak.
        if (Get(conn) is null) Save(conn, _defaults);
    }

    public GenerationOptions Get()
    {
        using var conn = Open();
        return Get(conn) ?? _defaults;
    }

    public GenerationOptions Update(GenerationOptions incoming)
    {
        var s = Sanitize(incoming);
        lock (_lock)
        {
            using var conn = Open();
            Save(conn, s);
        }
        return s;
    }

    private static GenerationOptions Sanitize(GenerationOptions o) => new()
    {
        MaxDistanceKm = Math.Clamp(o.MaxDistanceKm, 5, 500),
        LoopTolerance = Math.Clamp(o.LoopTolerance, 0.02, 1.0),
        LoopBudgetSeconds = Math.Clamp(o.LoopBudgetSeconds, 2, 60),
        AvgSpeedKmh = Math.Clamp(o.AvgSpeedKmh, 5, 60)
    };

    private GenerationOptions? Get(SqliteConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT ValueJson FROM Settings WHERE Key = $k;";
        cmd.Parameters.AddWithValue("$k", Key);
        if (cmd.ExecuteScalar() is not string json) return null;
        return JsonSerializer.Deserialize<GenerationOptions>(json);
    }

    private static void Save(SqliteConnection conn, GenerationOptions o)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Settings (Key, ValueJson) VALUES ($k, $v)
            ON CONFLICT(Key) DO UPDATE SET ValueJson = $v;
            """;
        cmd.Parameters.AddWithValue("$k", Key);
        cmd.Parameters.AddWithValue("$v", JsonSerializer.Serialize(o));
        cmd.ExecuteNonQuery();
    }

    private SqliteConnection Open()
    {
        var conn = new SqliteConnection(_connString);
        conn.Open();
        return conn;
    }
}

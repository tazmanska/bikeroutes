using System.Globalization;
using System.Text.Json;
using BikeRoutes.Api.Models;
using Microsoft.Data.Sqlite;

namespace BikeRoutes.Api.Data;

/// <summary>Prosta warstwa dostępu do SQLite (jedna tabela Routes) bez ORM-a.</summary>
public sealed class RouteRepository
{
    private readonly string _connString;

    public RouteRepository(IConfiguration cfg)
    {
        var path = cfg["Database:Path"] ?? "bikeroutes.db";
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        _connString = new SqliteConnectionStringBuilder { DataSource = path }.ToString();
    }

    public void EnsureCreated()
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS Routes (
                Id              INTEGER PRIMARY KEY AUTOINCREMENT,
                Name            TEXT    NOT NULL,
                Mode            TEXT    NOT NULL,
                CreatedAt       TEXT    NOT NULL,
                DistanceKm      REAL    NOT NULL,
                AscentM         REAL    NOT NULL,
                DescentM        REAL    NOT NULL,
                DurationMin     INTEGER NOT NULL,
                Hilliness       INTEGER NOT NULL,
                AvoidUnpaved    INTEGER NOT NULL,
                CoordinatesJson TEXT    NOT NULL
            );
            """;
        cmd.ExecuteNonQuery();
    }

    public int Insert(SaveRouteRequest req)
    {
        var r = req.Route;
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Routes
                (Name, Mode, CreatedAt, DistanceKm, AscentM, DescentM, DurationMin, Hilliness, AvoidUnpaved, CoordinatesJson)
            VALUES
                ($name, $mode, $created, $dist, $asc, $desc, $dur, $hill, $avoid, $coords);
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("$name", req.Name);
        cmd.Parameters.AddWithValue("$mode", req.Mode);
        cmd.Parameters.AddWithValue("$created", DateTime.UtcNow.ToString("o"));
        cmd.Parameters.AddWithValue("$dist", r.DistanceKm);
        cmd.Parameters.AddWithValue("$asc", r.AscentM);
        cmd.Parameters.AddWithValue("$desc", r.DescentM);
        cmd.Parameters.AddWithValue("$dur", r.DurationMin);
        cmd.Parameters.AddWithValue("$hill", req.Hilliness);
        cmd.Parameters.AddWithValue("$avoid", req.AvoidUnpaved ? 1 : 0);
        cmd.Parameters.AddWithValue("$coords", JsonSerializer.Serialize(r.Coordinates));
        return (int)(long)cmd.ExecuteScalar()!;
    }

    public List<SavedRoute> GetAll()
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT * FROM Routes ORDER BY datetime(CreatedAt) DESC;";
        using var reader = cmd.ExecuteReader();
        var list = new List<SavedRoute>();
        while (reader.Read()) list.Add(Map(reader, includeCoords: false));
        return list;
    }

    public SavedRoute? Get(int id)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT * FROM Routes WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$id", id);
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? Map(reader, includeCoords: true) : null;
    }

    public bool Delete(int id)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM Routes WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$id", id);
        return cmd.ExecuteNonQuery() > 0;
    }

    private SqliteConnection Open()
    {
        var conn = new SqliteConnection(_connString);
        conn.Open();
        return conn;
    }

    private static SavedRoute Map(SqliteDataReader r, bool includeCoords)
    {
        var route = new SavedRoute
        {
            Id = r.GetInt32(r.GetOrdinal("Id")),
            Name = r.GetString(r.GetOrdinal("Name")),
            Mode = r.GetString(r.GetOrdinal("Mode")),
            CreatedAt = DateTime.Parse(r.GetString(r.GetOrdinal("CreatedAt")), CultureInfo.InvariantCulture,
                                       DateTimeStyles.RoundtripKind),
            DistanceKm = r.GetDouble(r.GetOrdinal("DistanceKm")),
            AscentM = r.GetDouble(r.GetOrdinal("AscentM")),
            DescentM = r.GetDouble(r.GetOrdinal("DescentM")),
            DurationMin = r.GetInt32(r.GetOrdinal("DurationMin")),
            Hilliness = r.GetInt32(r.GetOrdinal("Hilliness")),
            AvoidUnpaved = r.GetInt32(r.GetOrdinal("AvoidUnpaved")) == 1
        };

        if (includeCoords)
        {
            var json = r.GetString(r.GetOrdinal("CoordinatesJson"));
            route.Coordinates = JsonSerializer.Deserialize<double[][]>(json) ?? Array.Empty<double[]>();
        }
        return route;
    }
}

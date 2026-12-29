using System.Reflection;
using Microsoft.Data.Sqlite;
namespace GrammarMaster.Data;

/// <summary>Opens SQLite files with safe defaults and applies embedded, forward-only migrations.</summary>
public sealed class Database
{
    public string Path { get; }
    readonly string _set; readonly string _cs;

    /// <param name="set">"content" or "user": the migration folder to use.</param>
    public Database(string path, string set)
    {
        Path = path; _set = set;
        _cs = new SqliteConnectionStringBuilder { DataSource = path, ForeignKeys = true, Pooling = false, Mode = SqliteOpenMode.ReadWriteCreate, DefaultTimeout = 10 }.ToString();
    }

    public SqliteConnection Open() { var c = new SqliteConnection(_cs); c.Open(); return c; }

    static readonly Assembly Asm = typeof(Database).Assembly;
    public static IReadOnlyList<(int Version, string Resource)> Migrations(string set) =>
        [.. Asm.GetManifestResourceNames().Select(n => n.Replace('\\', '/')).Where(n => n.StartsWith(set + "/")).Select(n => (int.Parse(n[(set.Length + 1)..(set.Length + 4)]), n)).OrderBy(x => x.Item1)];
    public int LatestVersion => Migrations(_set)[^1].Version;
    public int CurrentVersion() { using var c = Open(); return (int)c.Scalar<long>("PRAGMA user_version"); }

    /// <summary>Applies pending migrations, each in its own transaction. Refuses to open a file from a newer version of the app.</summary>
    public void Migrate(int? target = null)
    {
        using var c = Open(); int now = (int)c.Scalar<long>("PRAGMA user_version");
        if (now > LatestVersion) throw new DatabaseTooNewException(Path, now, LatestVersion);
        if (_set == "user") c.Exec("PRAGMA journal_mode=WAL");
        foreach (var (v, res) in Migrations(_set).Where(m => m.Version > now && m.Version <= (target ?? int.MaxValue)))
        {
            var name = Asm.GetManifestResourceNames().Single(n => n.Replace('\\', '/') == res);
            using var s = new StreamReader(Asm.GetManifestResourceStream(name)!); var sql = s.ReadToEnd();
            using var tx = c.BeginTransaction(); c.Exec(sql); c.Exec($"PRAGMA user_version = {v}"); tx.Commit();
        }
    }

    /// <summary>Returns a list of problems; empty means the file is healthy.</summary>
    public List<string> CheckIntegrity()
    {
        var res = new List<string>();
        try
        {
            using var c = Open();
            res.AddRange(c.Query("PRAGMA quick_check", r => r.GetString(0)).Where(x => x != "ok"));
            res.AddRange(c.Query("PRAGMA foreign_key_check", r => $"Broken reference in {r.GetString(0)}"));
        }
        catch (SqliteException e) { res.Add(e.Message); }
        return res;
    }
}

public sealed class DatabaseTooNewException(string path, int found, int supported) : Exception($"The file '{System.IO.Path.GetFileName(path)}' was created by a newer version of GrammarMaster (format {found}; this version supports {supported}).");

/// <summary>Small helpers. All values are passed as parameters, never concatenated into SQL.</summary>
public static class SqliteExtensions
{
    static SqliteCommand Cmd(SqliteConnection c, string sql, (string, object?)[] ps)
    {
        var cmd = c.CreateCommand(); cmd.CommandText = sql;
        foreach (var (n, v) in ps) cmd.Parameters.AddWithValue(n, v ?? DBNull.Value);
        return cmd;
    }
    public static int Exec(this SqliteConnection c, string sql, params (string, object?)[] ps) { using var cmd = Cmd(c, sql, ps); return cmd.ExecuteNonQuery(); }
    public static T Scalar<T>(this SqliteConnection c, string sql, params (string, object?)[] ps) { using var cmd = Cmd(c, sql, ps); var v = cmd.ExecuteScalar(); return v is null or DBNull ? default! : (T)Convert.ChangeType(v, typeof(T), System.Globalization.CultureInfo.InvariantCulture); }
    public static List<T> Query<T>(this SqliteConnection c, string sql, Func<SqliteDataReader, T> map, params (string, object?)[] ps) { using var cmd = Cmd(c, sql, ps); using var r = cmd.ExecuteReader(); var l = new List<T>(); while (r.Read()) l.Add(map(r)); return l; }
    public static string? Str(this SqliteDataReader r, int i) => r.IsDBNull(i) ? null : r.GetString(i);
    public static DateTime Utc(this SqliteDataReader r, int i) => DateTime.Parse(r.GetString(i), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind | System.Globalization.DateTimeStyles.None);
}

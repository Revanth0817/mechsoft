using Microsoft.Data.SqlClient;

namespace MechSoft.Tests.Shared;

/// <summary>
/// SQL helpers shared by the UI tests and the service tests.
/// Reset strategy: after the app has migrated and seeded the database once, the Parts and PartSpecs tables are
/// copied into snapshot tables. Reset() puts them back, without ever deleting a baseline part (purchase order lines
/// reference parts), so each test starts from TD-00.
/// </summary>
public static class BaselineDb
{
    private const string PartsSnapshot = "__BaselineParts";
    private const string SpecsSnapshot = "__BaselinePartSpecs";
    private static readonly object Gate = new();
    private static string[]? _partColumns;

    public static string DefaultConnection(string database) =>
        $@"Server=(local)\SQLEXPRESS;Database={database};Trusted_Connection=True;TrustServerCertificate=True";

    // ------------------------------------------------------------------ infrastructure

    public static void DropDatabase(string connectionString)
    {
        var csb = new SqlConnectionStringBuilder(connectionString);
        var db = csb.InitialCatalog;
        csb.InitialCatalog = "master";
        try
        {
            using var conn = new SqlConnection(csb.ConnectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            var safe = db.Replace("]", "]]");
            cmd.CommandText =
                $"IF DB_ID(@db) IS NOT NULL BEGIN ALTER DATABASE [{safe}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{safe}]; END";
            cmd.Parameters.AddWithValue("@db", db);
            cmd.ExecuteNonQuery();
        }
        catch (SqlException)
        {
            // The LocalDB instance may not exist yet on a first run, so there is nothing to drop.
            // VerifyBaseline() later fails loudly if a dirty database was left behind.
        }
    }

    public static void Execute(string cs, string sql, params (string Name, object? Value)[] args)
    {
        using var conn = new SqlConnection(cs);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        cmd.CommandTimeout = 120;
        foreach (var (name, value) in args) cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
        cmd.ExecuteNonQuery();
    }

    public static T? Scalar<T>(string cs, string sql, params (string Name, object? Value)[] args)
    {
        using var conn = new SqlConnection(cs);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (name, value) in args) cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
        var o = cmd.ExecuteScalar();
        if (o is null || o is DBNull) return default;
        return (T)Convert.ChangeType(o, Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T));
    }

    private static string[] PartColumns(string cs)
    {
        lock (Gate)
        {
            if (_partColumns is not null) return _partColumns;
            var list = new List<string>();
            using var conn = new SqlConnection(cs);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT COLUMN_NAME FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_SCHEMA='dbo' AND TABLE_NAME='Parts' ORDER BY ORDINAL_POSITION";
            using var r = cmd.ExecuteReader();
            while (r.Read()) list.Add(r.GetString(0));
            return _partColumns = list.ToArray();
        }
    }

    /// <summary>Fails fast (instead of producing false test failures) when the database is not the TD-00 baseline.</summary>
    public static void VerifyBaseline(string cs)
    {
        var actual = new List<string>();
        using (var conn = new SqlConnection(cs))
        {
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT Id, Sku, Stock, Status, Version FROM dbo.Parts ORDER BY Id";
            using var r = cmd.ExecuteReader();
            while (r.Read()) actual.Add($"{r.GetString(0)}|{r.GetString(1)}|{r.GetInt32(2)}|{Convert.ToInt32(r.GetValue(3))}|{r.GetInt32(4)}");
        }
        var expected = SeedData.Parts.Select(p => $"{p.Id}|{p.Sku}|{p.Stock}|{p.Status}|1").ToList();
        if (!actual.SequenceEqual(expected))
            throw new InvalidOperationException(
                "The test database is not the baseline catalogue (TD-00). Use a fresh database: the fixture drops and re-creates it when " +
                "MECHSOFT_START_SITE is not 0.\nExpected:\n  " + string.Join("\n  ", expected) + "\nActual:\n  " + string.Join("\n  ", actual));
    }

    public static void Snapshot(string cs)
    {
        PartColumns(cs);
        Execute(cs, $@"
IF OBJECT_ID('dbo.{PartsSnapshot}') IS NOT NULL DROP TABLE dbo.{PartsSnapshot};
IF OBJECT_ID('dbo.{SpecsSnapshot}') IS NOT NULL DROP TABLE dbo.{SpecsSnapshot};
SELECT * INTO dbo.{PartsSnapshot} FROM dbo.Parts;
SELECT * INTO dbo.{SpecsSnapshot} FROM dbo.PartSpecs;");
    }

    public static void Reset(string cs)
    {
        try { SqlConnection.ClearAllPools(); } catch { }
        var cols = PartColumns(cs);
        var all = string.Join(", ", cols.Select(c => $"[{c}]"));
        var set = string.Join(", ", cols.Where(c => c != "Id").Select(c => $"p.[{c}] = b.[{c}]"));
        Execute(cs, $@"
SET XACT_ABORT ON;
BEGIN TRAN;
DELETE FROM dbo.PartSpecs;
DELETE FROM dbo.Parts WHERE Id NOT IN (SELECT Id FROM dbo.{PartsSnapshot});
UPDATE p SET {set} FROM dbo.Parts p JOIN dbo.{PartsSnapshot} b ON b.Id = p.Id;
INSERT INTO dbo.Parts ({all}) SELECT {all} FROM dbo.{PartsSnapshot} WHERE Id NOT IN (SELECT Id FROM dbo.Parts);
INSERT INTO dbo.PartSpecs (PartId, Label, [Value], SortOrder) SELECT PartId, Label, [Value], SortOrder FROM dbo.{SpecsSnapshot} ORDER BY Id;
COMMIT;");
    }

    // ------------------------------------------------------------------ reads

    public static (int Stock, int Status, int Version) Get(string cs, string id)
    {
        using var conn = new SqlConnection(cs);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Stock, Status, Version FROM dbo.Parts WHERE Id = @id";
        cmd.Parameters.AddWithValue("@id", id);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) throw new InvalidOperationException($"Part {id} does not exist.");
        return (r.GetInt32(0), Convert.ToInt32(r.GetValue(1)), r.GetInt32(2));
    }

    public static int GetVersion(string cs, string id) => Get(cs, id).Version;
    public static int Count(string cs) => Scalar<int>(cs, "SELECT COUNT(*) FROM dbo.Parts");
    public static bool Exists(string cs, string id) => Scalar<int>(cs, "SELECT COUNT(*) FROM dbo.Parts WHERE Id=@id", ("@id", id)) > 0;
    public static string? IdBySku(string cs, string sku) => Scalar<string>(cs, "SELECT TOP 1 Id FROM dbo.Parts WHERE Sku=@s ORDER BY Id", ("@s", sku));

    /// <summary>Reads one text column (column name comes from test code, never from input).</summary>
    public static string? Text(string cs, string id, string column) =>
        Scalar<string>(cs, $"SELECT [{column.Replace("]", "]]")}] FROM dbo.Parts WHERE Id=@id", ("@id", id));

    public static IReadOnlyList<(string Label, string Value)> Specs(string cs, string partId)
    {
        var list = new List<(string, string)>();
        using var conn = new SqlConnection(cs);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Label, [Value] FROM dbo.PartSpecs WHERE PartId=@id ORDER BY SortOrder, Id";
        cmd.Parameters.AddWithValue("@id", partId);
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add((r.GetString(0), r.GetString(1)));
        return list;
    }

    public static (int Length, string? ContentType)? Photo(string cs, string id)
    {
        using var conn = new SqlConnection(cs);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT DATALENGTH(Photo), PhotoContentType FROM dbo.Parts WHERE Id=@id AND Photo IS NOT NULL";
        cmd.Parameters.AddWithValue("@id", id);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        return (Convert.ToInt32(r.GetValue(0)), r.IsDBNull(1) ? null : r.GetString(1));
    }

    // ------------------------------------------------------------------ writes

    public static void InsertPart(string cs, string id, string sku, string name, string material = "Test Material",
        string category = "Test", int stock = 0, int status = 2, string vendorName = "", string? notes = null) =>
        Execute(cs, @"INSERT INTO dbo.Parts (Id, Sku, Name, Material, Category, Stock, Status, Notes, VendorName, VendorContactPerson, VendorEmail, VendorPhone, Version)
VALUES (@id, @sku, @name, @mat, @cat, @stock, @status, @notes, @vn, '', '', '', 1)",
            ("@id", id), ("@sku", sku), ("@name", name), ("@mat", material), ("@cat", category),
            ("@stock", stock), ("@status", status), ("@notes", notes), ("@vn", vendorName));

    public static void AddSpec(string cs, string partId, string label, string value, int sortOrder) =>
        Execute(cs, "INSERT INTO dbo.PartSpecs (PartId, Label, [Value], SortOrder) VALUES (@p, @l, @v, @o)",
            ("@p", partId), ("@l", label), ("@v", value), ("@o", sortOrder));

    public static void SetVendor(string cs, string id, string? name, string? contact, string? email, string? phone) =>
        Execute(cs, "UPDATE dbo.Parts SET VendorName=@n, VendorContactPerson=@c, VendorEmail=@e, VendorPhone=@p WHERE Id=@id",
            ("@id", id), ("@n", name ?? ""), ("@c", contact ?? ""), ("@e", email ?? ""), ("@p", phone ?? ""));

    public static void SetNotes(string cs, string id, string? notes) =>
        Execute(cs, "UPDATE dbo.Parts SET Notes=@n WHERE Id=@id", ("@id", id), ("@n", notes));

    public static void SetPhoto(string cs, string id, byte[] bytes, string contentType) =>
        Execute(cs, "UPDATE dbo.Parts SET Photo=@b, PhotoContentType=@t WHERE Id=@id", ("@id", id), ("@b", bytes), ("@t", contentType));

    public static void DeletePart(string cs, string id) =>
        Execute(cs, "DELETE FROM dbo.Parts WHERE Id=@id", ("@id", id));

    /// <summary>TD-24: two parts whose text contains LIKE wildcards. Category Test, material without letters used by the search tests.</summary>
    public static void AddLiteralCharacterParts(string cs)
    {
        InsertPart(cs, "P-011", "TST-PCT-1", "Pump 100% Steel");
        InsertPart(cs, "P-012", "TST-SPC-1", "Seal_A [x]");
    }

    /// <summary>TD-01: 50 more parts (60 in total).</summary>
    public static void LoadBulk(string cs) => Execute(cs, @"
;WITH n AS (
  SELECT TOP 50 ROW_NUMBER() OVER (ORDER BY (SELECT 1)) + 10 AS i FROM sys.all_objects
)
INSERT INTO dbo.Parts (Id, Sku, Name, Material, Category, Stock, Status, Notes,
                       VendorName, VendorContactPerson, VendorEmail, VendorPhone, Version)
SELECT 'P-' + RIGHT('000' + CAST(i AS varchar(3)), 3),
       'TST-' + RIGHT('000' + CAST(i AS varchar(3)), 3),
       'Test Part ' + CAST(i AS varchar(3)),
       'Mild Steel',
       CASE i % 3 WHEN 0 THEN 'Hydraulics' WHEN 1 THEN 'Motion' ELSE 'Sensors' END,
       CASE WHEN i % 7 = 0 THEN 0 WHEN i % 5 = 0 THEN 3 ELSE 40 END,
       CASE WHEN i % 7 = 0 THEN 2 WHEN i % 5 = 0 THEN 1 ELSE 0 END,
       NULL, 'Test Vendor', '', '', '', 1
FROM n;");
}

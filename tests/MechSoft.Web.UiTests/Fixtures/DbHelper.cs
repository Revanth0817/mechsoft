using MechSoft.Tests.Shared;

namespace MechSoft.Web.UiTests.Fixtures;

/// <summary>Thin wrapper that binds the shared SQL helpers to the UI test database (TD-23 and friends).</summary>
public static class DbHelper
{
    private static string Cs => TestConfig.ConnectionString;

    public static void Reset() => BaselineDb.Reset(Cs);
    public static (int Stock, int Status, int Version) Get(string id) => BaselineDb.Get(Cs, id);
    public static int GetVersion(string id) => BaselineDb.GetVersion(Cs, id);
    public static int PartCount() => BaselineDb.Count(Cs);
    public static bool Exists(string id) => BaselineDb.Exists(Cs, id);
    public static string? IdBySku(string sku) => BaselineDb.IdBySku(Cs, sku);
    public static string? Text(string id, string column) => BaselineDb.Text(Cs, id, column);
    public static IReadOnlyList<(string Label, string Value)> Specs(string id) => BaselineDb.Specs(Cs, id);
    public static (int Length, string? ContentType)? Photo(string id) => BaselineDb.Photo(Cs, id);

    public static void InsertPart(string id, string sku, string name, string material = "Test Material", string category = "Test",
        int stock = 0, int status = 2, string vendorName = "", string? notes = null) =>
        BaselineDb.InsertPart(Cs, id, sku, name, material, category, stock, status, vendorName, notes);

    public static void AddSpec(string partId, string label, string value, int sortOrder) => BaselineDb.AddSpec(Cs, partId, label, value, sortOrder);
    public static void SetVendor(string id, string? name, string? contact, string? email, string? phone) => BaselineDb.SetVendor(Cs, id, name, contact, email, phone);
    public static void SetNotes(string id, string? notes) => BaselineDb.SetNotes(Cs, id, notes);
    public static void SetPhoto(string id, byte[] bytes, string contentType) => BaselineDb.SetPhoto(Cs, id, bytes, contentType);
    public static void DeletePart(string id) => BaselineDb.DeletePart(Cs, id);
    public static void LoadBulk() => BaselineDb.LoadBulk(Cs);
    public static void AddLiteralCharacterParts() => BaselineDb.AddLiteralCharacterParts(Cs);
}

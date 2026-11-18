namespace MechSoft.Web.UiTests.Fixtures;

/// <summary>The editable fields of the Product Details form (REQ-04: no Id, Stock, Status or Version).</summary>
public sealed class PartData
{
    public string? Sku { get; set; }
    public string? Name { get; set; }
    public string? Material { get; set; }
    public string? Category { get; set; }
    public string? VendorName { get; set; }
    public string? Contact { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Notes { get; set; }
    public List<(string Label, string Value)> Specs { get; set; } = new();

    /// <summary>TD-13 style minimal valid part.</summary>
    public static PartData Minimal(string sku = "TST-MIN-1") =>
        new() { Sku = sku, Name = "Minimal Part", Material = "Steel", Category = "Test" };

    /// <summary>Form fields as the browser posts them (field names are the real input names).</summary>
    public List<KeyValuePair<string, string>> ToFormFields()
    {
        var f = new List<KeyValuePair<string, string>>();
        void Add(string name, string? v) => f.Add(new KeyValuePair<string, string>(name, v ?? ""));
        Add("NewPart.Sku", Sku); Add("NewPart.Name", Name); Add("NewPart.Material", Material); Add("NewPart.Category", Category);
        Add("NewPart.VendorName", VendorName); Add("NewPart.VendorContactPerson", Contact);
        Add("NewPart.VendorEmail", Email); Add("NewPart.VendorPhone", Phone); Add("NewPart.Notes", Notes);
        for (var i = 0; i < Specs.Count; i++)
        {
            Add($"NewPart.SpecLabels[{i}]", Specs[i].Label);
            Add($"NewPart.SpecValues[{i}]", Specs[i].Value);
        }
        return f;
    }
}

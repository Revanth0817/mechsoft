namespace MechSoft.Tests.Shared;

/// <summary>One row of the baseline catalogue (TD-00). Status: 0 In stock, 1 Low stock, 2 Out of stock.</summary>
public sealed record SeedPart(string Id, string Sku, string Name, string Material, string Category, int Stock, int Status);

/// <summary>One search term and the part ids both pages must return for it. Ids == null means every part.</summary>
public sealed record SearchCase(string Label, string Term, string[]? Ids);

public static class SeedData
{
    public static readonly IReadOnlyList<SeedPart> Parts = new[]
    {
        new SeedPart("P-001", "TRL-4402-TI",  "Titanium Rocker Lever",       "Grade 5 Titanium",         "Valvetrain",   128, 0),
        new SeedPart("P-002", "ACT-9021-CAL", "Calibrated Linear Actuator",  "6061 Aluminum",            "Actuation",      6, 1),
        new SeedPart("P-003", "BRG-1188-SS",  "Sealed Roller Bearing",       "440C Stainless",           "Motion",       342, 0),
        new SeedPart("P-004", "HYD-5560-CYL", "Hydraulic Cylinder Assembly", "Forged Steel",             "Hydraulics",     0, 2),
        new SeedPart("P-005", "SRV-2274-HD",  "Heavy-Duty Servo Motor",      "Cast Iron / Copper Wound", "Drive",         19, 0),
        new SeedPart("P-006", "VLV-3309-BDY", "Directional Valve Body",      "Ductile Iron",             "Hydraulics",     4, 1),
        new SeedPart("P-007", "GBX-7715-HSG", "Precision Gearbox Housing",   "A356 Cast Aluminum",       "Transmission",  57, 0),
        new SeedPart("P-008", "SNS-1042-PRX", "Inductive Proximity Sensor",  "Nickel-Plated Brass",      "Sensors",      210, 0),
        new SeedPart("P-009", "CPL-6633-FLX", "Flexible Shaft Coupling",     "EN8 Carbon Steel",         "Motion",         3, 1),
        new SeedPart("P-010", "PMP-8814-GER", "Gerotor Hydraulic Pump",      "Sintered Alloy",           "Hydraulics",    12, 0),
    };

    public static SeedPart ById(string id) => Parts.Single(p => p.Id == id);
    public static string SkuOf(string id) => ById(id).Sku;

    public static readonly string[] AllIds = Parts.Select(p => p.Id).ToArray();
    public static readonly string[] SortedBySku = { "P-002", "P-003", "P-009", "P-007", "P-004", "P-010", "P-008", "P-005", "P-001", "P-006" };
    public static readonly string[] SortedByName = { "P-002", "P-006", "P-009", "P-010", "P-005", "P-004", "P-008", "P-007", "P-003", "P-001" };
    public static readonly string[] SortedByStockAsc = { "P-004", "P-009", "P-006", "P-002", "P-010", "P-005", "P-007", "P-001", "P-008", "P-003" };
    public static readonly string[] SortedByStockDesc = SortedByStockAsc.Reverse().ToArray();
    public static readonly string[] CategoriesAZ = { "Actuation", "Drive", "Hydraulics", "Motion", "Sensors", "Transmission", "Valvetrain" };

    public const int TotalUnits = 781;
}

public static class SearchCases
{
    private static readonly string[] None = Array.Empty<string>();

    /// <summary>Section 5.3 of the test design: expected result on the baseline, identical on both pages (REQ-06).</summary>
    public static readonly SearchCase[] Baseline =
    {
        new("alu", "alu", new[] { "P-002", "P-007" }),
        new("steel", "steel", new[] { "P-004", "P-009" }),
        new("hyd_lower", "hyd", new[] { "P-004", "P-010" }),
        new("HYD_upper", "HYD", new[] { "P-004", "P-010" }),
        new("HEAVY_upper", "HEAVY", new[] { "P-005" }),
        new("heavy_lower", "heavy", new[] { "P-005" }),
        new("motor", "motor", new[] { "P-005" }),
        new("padded_pump", "  pump  ", new[] { "P-010" }),
        new("sku_4402", "4402", new[] { "P-001" }),
        new("dash_matches_all", "-", null),
        new("spaces_only_matches_all", "  ", null),
        new("category_only_valvetrain", "valvetrain", None),
        new("percent_literal", "%", None),
        new("underscore_literal", "_", None),
        new("bracket_a_literal", "[a]", None),
        new("a_percent_literal", "a%", None),
        new("backslash_literal", "\\", None),
        new("zzz_no_match", "zzz", None),
    };

    /// <summary>Section 5.3.1: run with the TD-24 parts added (P-011 TST-PCT-1, P-012 TST-SPC-1).</summary>
    public static readonly SearchCase[] Literal =
    {
        new("percent", "%", new[] { "P-011" }),
        new("100_percent", "100%", new[] { "P-011" }),
        new("underscore", "_", new[] { "P-012" }),
        new("l_underscore_a", "l_a", new[] { "P-012" }),
        new("bracket_x", "[x]", new[] { "P-012" }),
        new("bracket_a", "[a]", None),
    };
}

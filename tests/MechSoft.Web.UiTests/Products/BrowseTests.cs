using System.Text.RegularExpressions;
using MechSoft.Tests.Shared;
using MechSoft.Web.UiTests.Fixtures;
using MechSoft.Web.UiTests.Pages;
using Microsoft.Playwright;
using NUnit.Framework;

namespace MechSoft.Web.UiTests.Products;

/// <summary>Product Details: page text, list, selection, search (same rule as Inventory), detail view, vendor panel.</summary>
[TestFixture, Category("Regression")]
public class BrowseTests : UiTestBase
{
    private ProductsPage P => new(Page);

    private static string SkuOfAny(string id) => id switch
    {
        "P-011" => "TST-PCT-1",
        "P-012" => "TST-SPC-1",
        _ => SeedData.SkuOf(id),
    };

    private static string NameOfAny(string id) => id switch
    {
        "P-011" => "Pump 100% Steel",
        "P-012" => "Seal_A [x]",
        _ => SeedData.ById(id).Name,
    };

    // ------------------------------------------------------------------ AUT-PD-01

    [Test, Category("Smoke"), Property("Covers", "TC-PD-001, CL-PD-01..03, CL-PD-05, CL-PD-06")]
    public async Task AUT_PD_01_Page_loads_with_expected_text_list_and_first_part_selected()
    {
        var p = P;
        var response = await Page.GotoAsync("/Products", new() { WaitUntil = WaitUntilState.DOMContentLoaded });
        Assert.That(response!.Status, Is.EqualTo(200));

        await Expect(Page).ToHaveTitleAsync("Product Details - MechSoft Inventory");
        await Expect(p.Heading).ToHaveTextAsync("Product Details");
        await Expect(Page.Locator("aside a.nav-link-active")).ToHaveTextAsync("Product Details");
        await Expect(Page.GetByText("Component specifications and vendor contact details. Stock levels are on the Inventory page.")).ToBeVisibleAsync();

        // buttons and search
        await Expect(p.SearchBox).ToHaveAttributeAsync("placeholder", "Search by SKU, name, material or vendor...");
        await Expect(p.SearchButton).ToBeVisibleAsync();
        await Expect(p.ClearLink).ToHaveCountAsync(0);
        await Expect(p.NewPartButton).ToBeVisibleAsync();
        await Expect(p.EditButton).ToBeVisibleAsync();

        // list
        var headers = (await Page.Locator("main thead th").AllTextContentsAsync()).Select(h => h.Trim()).ToArray();
        Assert.That(headers, Is.EqualTo(new[] { "SKU", "Name", "Category" }));
        Assert.That(await p.SkusAsync(), Is.EqualTo(SeedData.Parts.Select(x => x.Sku).ToArray()));
        await Expect(p.SelectedRows).ToHaveCountAsync(1);
        await Expect(p.SelectedRows).ToContainTextAsync("TRL-4402-TI");

        // picture placeholders: no seed part has a photo
        await Expect(Page.Locator("main table tbody tr[onclick] img")).ToHaveCountAsync(0);
        await Expect(Page.Locator("main table tbody tr[onclick]").GetByText("\U0001F4F7")).ToHaveCountAsync(10);
        await Expect(p.PhotoBox.GetByText("\U0001F4F7")).ToBeVisibleAsync();
        await Expect(p.DetailImage).ToHaveCountAsync(0);

        // detail pane
        await Expect(Page.GetByText("TRL-4402-TI \u00B7 Valvetrain")).ToBeVisibleAsync();
        await Expect(p.DetailTitle).ToHaveTextAsync("Titanium Rocker Lever");
        await Expect(Page.GetByText("Grade 5 Titanium", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(p.InventoryLink).ToHaveAttributeAsync("href", "/Inventory?q=TRL-4402-TI");
        await Expect(p.InventoryLink).ToContainTextAsync("View stock in Inventory");

        var specs = await p.SpecsAsync();
        Assert.That(specs.Select(s => s.Label), Is.EqualTo(new[] { "Torque", "Weight", "Bore Dia.", "Finish" }));
        Assert.That(specs[0].Value, Does.Match(@"^45 N.m$"));
        Assert.That(specs[1].Value, Is.EqualTo("0.18 kg"));
        Assert.That(specs[2].Value, Is.EqualTo("12.4 mm"));
        Assert.That(specs[3].Value, Is.EqualTo("Anodized"));
        Assert.That(await p.SpecIconsAsync(), Is.EqualTo(new[] { "\u2696", "\u2696", "\U0001F4CF", "\U0001F4CF" }));

        await Expect(p.VendorEmptyMessage).ToBeVisibleAsync();
        await Expect(p.NotesBlock).ToHaveCountAsync(0);
    }

    [Test, Property("Covers", "TC-PD-002, CL-PD-07")]
    public async Task AUT_PD_01_Clicking_a_row_selects_that_part()
    {
        var p = P;
        await p.GotoAsync();
        await p.PartRow("BRG-1188-SS").ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(@"/Products\?selectedId=P-003$"));
        await Expect(p.SelectedRows).ToHaveCountAsync(1);
        await Expect(p.SelectedRows).ToContainTextAsync("BRG-1188-SS");
        await Expect(p.DetailTitle).ToHaveTextAsync("Sealed Roller Bearing");
        await Expect(p.SpecCards).ToHaveCountAsync(4);
    }

    // ------------------------------------------------------------------ AUT-PD-02 search

    public static IEnumerable<TestCaseData> BaselineSearchCases() =>
        SearchCases.Baseline.Select(c => new TestCaseData(c).SetName("AUT_PD_02_Search_" + c.Label));

    public static IEnumerable<TestCaseData> LiteralSearchCases() =>
        SearchCases.Literal.Select(c => new TestCaseData(c).SetName("AUT_PD_02_Literal_" + c.Label));

    private async Task AssertSearchResultAsync(ProductsPage p, SearchCase c)
    {
        var expectedIds = c.Ids ?? Array.Empty<string>();
        if (c.Ids is null) expectedIds = await AllIdsOnPageAsync(p);
        var expectedSkus = expectedIds.Select(SkuOfAny).ToArray();
        Assert.That(await p.SkusAsync(), Is.EqualTo(expectedSkus));

        if (expectedSkus.Length == 0)
        {
            await Expect(p.EmptyListMessage).ToBeVisibleAsync();
            await Expect(p.Placeholder).ToBeVisibleAsync();
        }
        else
        {
            await Expect(p.SelectedRows).ToHaveCountAsync(1);
            await Expect(p.SelectedRows).ToContainTextAsync(expectedSkus[0]);
            await Expect(p.DetailTitle).ToHaveTextAsync(NameOfAny(expectedIds[0]));
        }
        if (string.IsNullOrWhiteSpace(c.Term)) await Expect(p.ClearLink).ToHaveCountAsync(0);
        else await Expect(p.ClearLink).ToBeVisibleAsync();
    }

    // "match everything" terms: the expected list is whatever the catalogue holds (10 parts, or 12 with TD-24)
    private static Task<string[]> AllIdsOnPageAsync(ProductsPage p) =>
        Task.FromResult(DbHelper.PartCount() == 10 ? SeedData.AllIds : SeedData.AllIds.Concat(new[] { "P-011", "P-012" }).ToArray());

    [TestCaseSource(nameof(BaselineSearchCases)), Category("Req"), Property("Covers", "TC-PD-003..007, TC-PD-057, EP-PD-25..28")]
    public async Task AUT_PD_02_Search_on_baseline(SearchCase c)
    {
        var p = P;
        await p.GotoAsync();
        await p.SearchAsync(c.Term);
        await AssertSearchResultAsync(p, c);
    }

    [TestCaseSource(nameof(LiteralSearchCases)), Category("Req"), Property("Covers", "TC-PD-057 (TD-24)")]
    public async Task AUT_PD_02_Special_characters_are_literal_with_TD24(SearchCase c)
    {
        DbHelper.AddLiteralCharacterParts();
        var p = P;
        await p.GotoAsync();
        await p.SearchAsync(c.Term);
        await AssertSearchResultAsync(p, c);
    }

    [Test, Property("Covers", "TC-PD-006")]
    public async Task AUT_PD_02_Search_finds_a_vendor_name()
    {
        DbHelper.SetVendor("P-001", "Titanmet Alloys Pvt. Ltd.", "", "", "");
        var p = P;
        await p.GotoAsync();
        await p.SearchAsync("titanmet");
        Assert.That(await p.SkusAsync(), Is.EqualTo(new[] { "TRL-4402-TI" }));
    }

    [Test, Property("Covers", "TC-PD-003, TC-PD-008")]
    public async Task AUT_PD_02_Search_keeps_the_text_and_the_Clear_link_resets()
    {
        var p = P;
        await p.GotoAsync();
        await p.SearchAsync("4402");
        await Expect(p.SearchBox).ToHaveValueAsync("4402");
        await Expect(p.ClearLink).ToBeVisibleAsync();

        await p.ClearLink.ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(@"/Products$"));
        await Expect(p.PartRows).ToHaveCountAsync(10);
        Assert.That((await p.SkusAsync()).Length, Is.EqualTo(10));
        await Expect(p.ClearLink).ToHaveCountAsync(0);
        await Expect(p.SearchBox).ToHaveValueAsync("");
    }

    [Test, Property("Covers", "TC-PD-009")]
    public async Task AUT_PD_02_Selecting_a_row_keeps_the_search()
    {
        var p = P;
        await p.GotoAsync();
        await p.SearchAsync("alu");
        await p.PartRow("GBX-7715-HSG").ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(@"selectedId=P-007", RegexOptions.IgnoreCase));
        Assert.That(Page.Url, Does.Match(@"(?i)search=alu"));
        await Expect(p.PartRows).ToHaveCountAsync(2);
        Assert.That((await p.SkusAsync()).Length, Is.EqualTo(2));
        await Expect(p.SelectedRows).ToContainTextAsync("GBX-7715-HSG");
    }

    [Test, Property("Covers", "TC-PD-010")]
    public async Task AUT_PD_02_Selected_part_outside_the_results_is_still_shown()
    {
        var p = P;
        await p.GotoAsync("?Search=alu&SelectedId=P-001");
        Assert.That((await p.SkusAsync()).Length, Is.EqualTo(2));
        await Expect(p.SelectedRows).ToHaveCountAsync(0);
        await Expect(p.DetailTitle).ToHaveTextAsync("Titanium Rocker Lever");
    }

    [Test, Property("Covers", "TC-PD-011")]
    public async Task AUT_PD_02_Unknown_id_shows_the_full_list_and_the_placeholder()
    {
        var p = P;
        var response = await Page.GotoAsync("/Products?SelectedId=P-999", new() { WaitUntil = WaitUntilState.DOMContentLoaded });
        Assert.That(response!.Status, Is.EqualTo(200));
        Assert.That((await p.SkusAsync()).Length, Is.EqualTo(10));
        await Expect(p.SelectedRows).ToHaveCountAsync(0);
        await Expect(p.Placeholder).ToBeVisibleAsync();
    }

    // ------------------------------------------------------------------ AUT-PD-03 detail view

    [Test, Property("Covers", "TC-PD-012, TC-PD-013, CL-PD-09, CL-PD-10")]
    public async Task AUT_PD_03_Detail_header_and_specification_cards()
    {
        var p = P;
        await p.GotoAsync("?selectedId=P-002");
        await Expect(Page.GetByText("ACT-9021-CAL \u00B7 Actuation")).ToBeVisibleAsync();
        await Expect(p.DetailTitle).ToHaveTextAsync("Calibrated Linear Actuator");
        await Expect(Page.GetByText("6061 Aluminum", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(p.EditButton).ToBeVisibleAsync();
        await Expect(p.InventoryLink).ToHaveAttributeAsync("href", "/Inventory?q=ACT-9021-CAL");
        await Expect(p.PhotoBox.GetByText("\U0001F4F7")).ToBeVisibleAsync();

        var specs = await p.SpecsAsync();
        Assert.That(specs, Is.EqualTo(new[]
        {
            ("Voltage", "24 VDC"), ("Stroke", "150 mm"), ("Load Rating", "800 N"), ("Speed", "42 mm/s"),
        }));
        Assert.That(await p.SpecIconsAsync(), Is.EqualTo(new[] { "\u26A1", "\U0001F4CF", "\U0001F4CF", "\U0001F4CF" }));
    }

    [Test, Property("Covers", "TC-PD-014, CL-PD-11")]
    public async Task AUT_PD_03_Part_without_specifications()
    {
        DbHelper.InsertPart("P-020", "TST-NOSPEC", "No Spec Part");
        var p = P;
        await p.GotoAsync("?selectedId=P-020");
        await Expect(p.NoSpecs).ToBeVisibleAsync();
        await Expect(p.SpecCards).ToHaveCountAsync(0);
    }

    [Test, Property("Covers", "TC-PD-015, CL-PD-12")]
    public async Task AUT_PD_03_Notes_block_is_shown_only_when_notes_are_not_blank()
    {
        DbHelper.SetNotes("P-001", "Line one\nLine two");
        DbHelper.SetNotes("P-002", "   ");
        var p = P;
        await p.GotoAsync("?selectedId=P-001");
        await Expect(p.NotesBlock).ToBeVisibleAsync();
        await Expect(p.NotesBlock).ToContainTextAsync("Notes");
        await Expect(p.NotesBlock).ToContainTextAsync("Line one Line two");

        await p.GotoAsync("?selectedId=P-002");
        await Expect(p.NotesBlock).ToHaveCountAsync(0);
    }

    [Test, Property("Covers", "TC-PD-016, CL-PD-13")]
    public async Task AUT_PD_03_Vendor_panel_empty_message()
    {
        var p = P;
        await p.GotoAsync("?selectedId=P-001");
        await Expect(p.VendorPanel).ToBeVisibleAsync();
        await Expect(p.VendorEmptyMessage).ToBeVisibleAsync();
    }

    [Test, Property("Covers", "TC-PD-017, CL-PD-14")]
    public async Task AUT_PD_03_Vendor_panel_with_all_details_has_mail_and_phone_links()
    {
        DbHelper.SetVendor("P-001", "Titanmet Alloys Pvt. Ltd.", "R. Kumar", "sales@titanmet.example", "+91 99941 42288");
        var p = P;
        await p.GotoAsync("?selectedId=P-001");
        Assert.That((await p.VendorPanel.Locator("dt").AllTextContentsAsync()).ToArray(),
            Is.EqualTo(new[] { "Vendor", "Contact person", "Email", "Contact number" }));
        Assert.That((await p.VendorPanel.Locator("dd").AllTextContentsAsync()).Select(t => t.Trim()).ToArray(),
            Is.EqualTo(new[] { "Titanmet Alloys Pvt. Ltd.", "R. Kumar", "sales@titanmet.example", "+91 99941 42288" }));
        await Expect(p.VendorPanel.Locator("a[href^='mailto:']")).ToHaveAttributeAsync("href", "mailto:sales@titanmet.example");
        await Expect(p.VendorPanel.Locator("a[href^='tel:']")).ToHaveAttributeAsync("href", "tel:+919994142288");
        await Expect(p.VendorEmptyMessage).ToHaveCountAsync(0);
    }

    [Test, Property("Covers", "TC-PD-017, CL-PD-14 (blank values as em dash)")]
    public async Task AUT_PD_03_Vendor_panel_with_only_an_email_shows_dashes_for_the_rest()
    {
        DbHelper.SetVendor("P-002", "", "", "only@mail.example", "");
        var p = P;
        await p.GotoAsync("?selectedId=P-002");
        Assert.That((await p.VendorPanel.Locator("dd").AllTextContentsAsync()).Select(t => t.Trim()).ToArray(),
            Is.EqualTo(new[] { "\u2014", "\u2014", "only@mail.example", "\u2014" }));
        await Expect(p.VendorEmptyMessage).ToHaveCountAsync(0);
    }

    // ------------------------------------------------------------------ AUT-PD-04

    [Test, Category("Req"), Property("Covers", "TC-PD-018")]
    public async Task AUT_PD_04_View_stock_link_opens_Inventory_filtered_to_the_SKU()
    {
        var p = P;
        await p.GotoAsync("?selectedId=P-001");
        await p.InventoryLink.ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(@"/Inventory\?q=TRL-4402-TI$"));
        var inv = new InventoryPage(Page);
        await Expect(inv.Count).ToHaveTextAsync("Showing 1\u20131 of 1 items");
        Assert.That(await inv.RowIdsAsync(), Is.EqualTo(new[] { "P-001" }));
    }

    // ------------------------------------------------------------------ AUT-PD-27 both pages, same rule

    public static IEnumerable<TestCaseData> CrossPageBaseline() =>
        SearchCases.Baseline.Select(c => new TestCaseData(c, false).SetName("AUT_PD_27_Both_pages_baseline_" + c.Label));

    public static IEnumerable<TestCaseData> CrossPageLiteral() =>
        SearchCases.Literal.Select(c => new TestCaseData(c, true).SetName("AUT_PD_27_Both_pages_TD24_" + c.Label));

    [TestCaseSource(nameof(CrossPageBaseline)), TestCaseSource(nameof(CrossPageLiteral)),
     Category("Req"), Property("Covers", "TC-PD-058, DT-PD-05, CL-PD-35")]
    public async Task AUT_PD_27_Inventory_and_Product_Details_return_the_same_parts(SearchCase c, bool withLiteralParts)
    {
        if (withLiteralParts) DbHelper.AddLiteralCharacterParts();
        var allIds = withLiteralParts ? SeedData.AllIds.Concat(new[] { "P-011", "P-012" }).ToArray() : SeedData.AllIds;
        var expected = (c.Ids ?? allIds).Select(SkuOfAny).ToArray();

        var inv = new InventoryPage(Page);
        await inv.GotoAsync();
        await inv.Search.FillAsync(c.Term);
        var onInventory = await inv.SkusAsync();

        var p = P;
        await p.GotoAsync();
        await p.SearchAsync(c.Term);
        var onProducts = await p.SkusAsync();

        Assert.That(onInventory, Is.EqualTo(expected), "Inventory");
        Assert.That(onProducts, Is.EqualTo(expected), "Product Details");
        Assert.That(onProducts, Is.EqualTo(onInventory), "both pages must agree");
    }
}

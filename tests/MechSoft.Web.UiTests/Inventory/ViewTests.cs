using System.Text.RegularExpressions;
using MechSoft.Tests.Shared;
using MechSoft.Web.UiTests.Fixtures;
using MechSoft.Web.UiTests.Pages;
using NUnit.Framework;

namespace MechSoft.Web.UiTests.Inventory;

/// <summary>Inventory page: text, buttons, controls, search, filters, sorting, paging, details dialog.</summary>
[TestFixture, Category("Regression")]
public class ViewTests : UiTestBase
{
    private static readonly string[] StatusNames = { "In stock", "Low stock", "Out of stock" };

    private InventoryPage Inv => new(Page);

    // ------------------------------------------------------------------ AUT-INV-01 page, text, buttons

    [Test, Category("Smoke"), Property("Covers", "TC-INV-001, TC-INV-002, TC-INV-003, CL-INV-01..03, CL-INV-06..08")]
    public async Task AUT_INV_01_Page_loads_with_expected_text_and_elements()
    {
        var inv = Inv;
        var response = await Page.GotoAsync("/Inventory");
        Assert.That(response!.Status, Is.EqualTo(200));
        await Expect(inv.Count).ToHaveTextAsync(new Regex("^Showing "));

        await Expect(Page).ToHaveTitleAsync("Inventory - MechSoft Inventory");
        await Expect(inv.Heading).ToHaveCountAsync(1);
        await Expect(inv.Heading).ToHaveTextAsync("Inventory");
        await Expect(inv.Summary).ToHaveTextAsync("10 parts and 781 units in the catalogue.");

        // sidebar highlight
        await Expect(Page.Locator("aside a.nav-link-active")).ToHaveTextAsync("Inventory");
        await Expect(Page.Locator("aside a.nav-link-inactive")).ToHaveCountAsync(8);

        // table columns
        var headers = (await Page.Locator("thead th").AllTextContentsAsync()).Select(h => h.Trim()).ToArray();
        Assert.That(headers, Is.EqualTo(new[] { "SKU", "Name", "Category", "Material", "Vendor", "Status", "Update stock & status", "Details" }));

        // rows in id order, footer, pager, clear button, URL
        Assert.That(await inv.RowIdsAsync(), Is.EqualTo(SeedData.AllIds));
        await Expect(inv.Count).ToHaveTextAsync("Showing 1\u201310 of 10 items");
        await Expect(Page.Locator("#pager button")).ToHaveCountAsync(0);
        await Expect(inv.ClearAll).ToBeDisabledAsync();
        await Expect(inv.Scope).ToBeEmptyAsync();
        await Expect(inv.Empty).ToBeHiddenAsync();
        Assert.That(QueryOf(Page), Is.Empty);

        // defaults of the controls
        await Expect(inv.PageSize).ToHaveValueAsync("10");
        await Expect(inv.SortSelect.Locator("option:checked")).ToHaveTextAsync("Sort: default");
        await Expect(inv.StatusSelect.Locator("option:checked")).ToHaveTextAsync("All statuses");
        await Expect(inv.CategorySelect.Locator("option:checked")).ToHaveTextAsync("All categories");
    }

    [Test, Property("Covers", "TC-INV-001, CL-INV-06..08, CL-INV-22, CL-INV-23")]
    public async Task AUT_INV_01b_Every_row_shows_its_text_badge_and_edit_controls()
    {
        var inv = Inv;
        await inv.GotoAsync();
        foreach (var p in SeedData.Parts)
        {
            var row = inv.Row(p.Id);
            await Expect(row.Locator("td[data-l='SKU']")).ToHaveTextAsync(p.Sku);
            await Expect(row.Locator("td[data-l='Name']")).ToHaveTextAsync(p.Name);
            await Expect(row.Locator("td[data-l='Category']")).ToHaveTextAsync(p.Category);
            await Expect(row.Locator("td[data-l='Material']")).ToHaveTextAsync(p.Material);
            await Expect(row.Locator("td[data-l='Vendor']")).ToHaveTextAsync("\u2014");           // CL-INV-07
            await Expect(row.Locator(".badge")).ToHaveTextAsync(StatusNames[p.Status]);
            await Expect(row.Locator(".badge")).ToHaveClassAsync(new Regex($@"\bb{p.Status}\b")); // CL-INV-08

            await Expect(inv.Stock(p.Id)).ToHaveValueAsync(p.Stock.ToString());
            await Expect(inv.Stock(p.Id)).ToHaveAttributeAsync("min", "0");
            await Expect(inv.Stock(p.Id)).ToHaveAttributeAsync("step", "1");
            await Expect(inv.Stock(p.Id)).ToHaveAttributeAsync("aria-label", "Stock for " + p.Sku);
            await Expect(inv.Status(p.Id)).ToHaveAttributeAsync("aria-label", "Status for " + p.Sku);
            await Expect(inv.Status(p.Id)).ToHaveValueAsync(p.Status.ToString());
            await Expect(inv.Save(p.Id)).ToBeDisabledAsync();
            await Expect(inv.Save(p.Id)).ToHaveTextAsync("Save");
            await Expect(inv.DetailsButton(p.Id)).ToHaveTextAsync("Details");
        }
    }

    [Test, Property("Covers", "CL-INV-09, CL-INV-11..13 (control labels and options)")]
    public async Task AUT_INV_01c_Filter_controls_have_the_expected_labels_and_options()
    {
        var inv = Inv;
        await inv.GotoAsync();
        await Expect(inv.Search).ToHaveAttributeAsync("placeholder", "Search by SKU, name, material or vendor");
        await Expect(inv.Search).ToHaveAttributeAsync("aria-label", "Search by SKU, name, material or vendor");

        var cats = (await inv.CategorySelect.Locator("option").AllTextContentsAsync()).ToArray();
        Assert.That(cats, Is.EqualTo(new[] { "All categories" }.Concat(SeedData.CategoriesAZ).ToArray()));

        var statuses = (await inv.StatusSelect.Locator("option").AllTextContentsAsync()).ToArray();
        Assert.That(statuses, Is.EqualTo(new[] { "All statuses", "In stock", "Low stock", "Out of stock" }));

        var sorts = (await inv.SortSelect.Locator("option").AllTextContentsAsync()).ToArray();
        Assert.That(sorts, Is.EqualTo(new[] { "Sort: default", "SKU A\u2013Z", "Name A\u2013Z", "Stock: low to high", "Stock: high to low" }));

        var sizes = (await inv.PageSize.Locator("option").AllTextContentsAsync()).ToArray();
        Assert.That(sizes, Is.EqualTo(new[] { "10", "25", "50" }));
        await Expect(Page.GetByText("Rows per page")).ToBeVisibleAsync();
        await Expect(inv.ClearAll).ToHaveTextAsync("Clear all");
    }

    [Test, Property("Covers", "CL-INV-37, REQ-04")]
    public async Task AUT_INV_01d_The_only_hidden_input_is_the_antiforgery_token()
    {
        await Inv.GotoAsync();
        var names = await Page.Locator("input[type=hidden]").EvaluateAllAsync<string[]>("els => els.map(e => e.name)");
        Assert.That(names, Is.EqualTo(new[] { "__RequestVerificationToken" }));
    }

    // ------------------------------------------------------------------ AUT-INV-02 search

    public static IEnumerable<TestCaseData> BaselineSearchCases() =>
        SearchCases.Baseline.Select(c => new TestCaseData(c).SetName("AUT_INV_02_Search_" + c.Label));

    public static IEnumerable<TestCaseData> LiteralSearchCases() =>
        SearchCases.Literal.Select(c => new TestCaseData(c).SetName("AUT_INV_02_Literal_" + c.Label));

    [TestCaseSource(nameof(BaselineSearchCases)), Category("Req"), Property("Covers", "TC-INV-004..010, TC-INV-062, CL-INV-09, CL-INV-10, CL-INV-18")]
    public async Task AUT_INV_02_Search_on_baseline(SearchCase c)
    {
        var inv = Inv;
        await inv.GotoAsync();
        await inv.Search.FillAsync(c.Term);

        var expected = c.Ids ?? SeedData.AllIds;
        Assert.That(await inv.RowIdsAsync(), Is.EqualTo(expected));
        if (expected.Length == 0)
        {
            await Expect(inv.Empty).ToBeVisibleAsync();
            await Expect(inv.Empty).ToHaveTextAsync("No parts match your filters.");
            await Expect(inv.Count).ToHaveTextAsync("Showing 0 of 0 items");
            await Expect(inv.Pager.Locator("button")).ToHaveCountAsync(0);
            Assert.That(await inv.CardCountsAsync(), Is.EqualTo(new[] { "0", "0", "0", "0" }));
            await Expect(inv.UnitsCard.Locator(".n")).ToHaveTextAsync("0");
        }
        else
        {
            await Expect(inv.Empty).ToBeHiddenAsync();
            await Expect(inv.Count).ToHaveTextAsync($"Showing 1\u2013{expected.Length} of {expected.Length} items");
        }
    }

    [TestCaseSource(nameof(LiteralSearchCases)), Category("Req"), Property("Covers", "TC-INV-062 (TD-24)")]
    public async Task AUT_INV_02_Special_characters_are_literal_with_TD24(SearchCase c)
    {
        DbHelper.AddLiteralCharacterParts();
        var inv = Inv;
        await inv.GotoAsync();
        await inv.Search.FillAsync(c.Term);
        Assert.That(await inv.RowIdsAsync(), Is.EqualTo(c.Ids ?? SeedData.AllIds));
    }

    [Test, Property("Covers", "TC-INV-004, CL-INV-15")]
    public async Task AUT_INV_02_Search_shows_scope_line_cards_and_updates_per_keystroke()
    {
        var inv = Inv;
        await inv.GotoAsync();
        var navigations = 0;
        Page.Request += (_, r) => { if (r.ResourceType == "document") navigations++; };

        await inv.Search.PressSequentiallyAsync("4402");
        Assert.That(await inv.RowIdsAsync(), Is.EqualTo(new[] { "P-001" }));
        await Expect(inv.Count).ToHaveTextAsync("Showing 1\u20131 of 1 items");
        await Expect(inv.Scope).ToContainTextAsync("Showing parts matching \u201C4402\u201D (1 of 10 in the catalogue)");
        await Expect(inv.ScopeClear).ToHaveTextAsync("Clear");
        Assert.That(await inv.CardCountsAsync(), Is.EqualTo(new[] { "1", "1", "0", "0" }));
        Assert.That(navigations, Is.EqualTo(0), "typing must not navigate");
    }

    [Test, Property("Covers", "TC-INV-009")]
    public async Task AUT_INV_02_Search_text_is_trimmed_in_the_scope_line()
    {
        var inv = Inv;
        await inv.GotoAsync();
        await inv.Search.FillAsync("  pump  ");
        await Expect(inv.Scope).ToContainTextAsync("matching \u201Cpump\u201D");
    }

    [Test, Property("Covers", "TC-INV-007")]
    public async Task AUT_INV_02_Search_finds_a_vendor_name()
    {
        DbHelper.SetVendor("P-001", "Titanmet Alloys Pvt. Ltd.", "", "", "");
        var inv = Inv;
        await inv.GotoAsync();
        await Expect(inv.Row("P-001").Locator("td[data-l='Vendor']")).ToHaveTextAsync("Titanmet Alloys Pvt. Ltd.");
        await Expect(inv.Row("P-002").Locator("td[data-l='Vendor']")).ToHaveTextAsync("\u2014");
        await inv.Search.FillAsync("titanmet");
        Assert.That(await inv.RowIdsAsync(), Is.EqualTo(new[] { "P-001" }));
    }

    [Test, Property("Covers", "TC-INV-008, CL-INV-10")]
    public async Task AUT_INV_02_Category_word_is_not_searched_but_the_category_dropdown_finds_it()
    {
        var inv = Inv;
        await inv.GotoAsync();
        await inv.Search.FillAsync("valvetrain");
        Assert.That(await inv.RowIdsAsync(), Is.Empty);
        await inv.Search.FillAsync("");
        await inv.CategorySelect.SelectOptionAsync("Valvetrain");
        Assert.That(await inv.RowIdsAsync(), Is.EqualTo(new[] { "P-001" }));
    }

    // ------------------------------------------------------------------ AUT-INV-03 filters and cards

    [Test, Category("Smoke"), Property("Covers", "TC-INV-002, TC-INV-011..015, CL-INV-04, CL-INV-05, CL-INV-16, CL-INV-17")]
    public async Task AUT_INV_03_Status_cards_show_counts_labels_and_pressed_state()
    {
        var inv = Inv;
        await inv.GotoAsync();

        var labels = (await inv.Cards.Locator(".l").AllTextContentsAsync()).ToArray();
        Assert.That(labels, Is.EqualTo(new[] { "All", "In stock", "Low stock", "Out of stock" }));
        Assert.That(await inv.CardCountsAsync(), Is.EqualTo(new[] { "10", "6", "3", "1" }));

        await Expect(inv.UnitsCard.Locator(".l")).ToHaveTextAsync("Units on hand");
        await Expect(inv.UnitsCard.Locator(".n")).ToHaveTextAsync("781");
        await Expect(inv.UnitsCard.Locator(".h")).ToHaveTextAsync("in the current view (follows status)");
        Assert.That(await inv.UnitsCard.EvaluateAsync<string>("e => e.tagName"), Is.EqualTo("DIV"), "the Units card is not a button");

        await Expect(inv.Card("")).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(inv.Card("0")).ToHaveAttributeAsync("aria-pressed", "false");
    }

    [Test, Property("Covers", "TC-INV-012")]
    public async Task AUT_INV_03_Status_dropdown_filters_and_cards_ignore_the_status_filter()
    {
        var inv = Inv;
        await inv.GotoAsync();
        await inv.StatusSelect.SelectOptionAsync("1");
        Assert.That(await inv.RowIdsAsync(), Is.EqualTo(new[] { "P-002", "P-006", "P-009" }));
        await Expect(inv.Card("1")).ToHaveAttributeAsync("aria-pressed", "true");
        Assert.That(await inv.CardCountsAsync(), Is.EqualTo(new[] { "10", "6", "3", "1" }));
        await Expect(inv.UnitsCard.Locator(".n")).ToHaveTextAsync("13");
    }

    [Test, Property("Covers", "TC-INV-013")]
    public async Task AUT_INV_03_Clicking_a_status_card_filters_and_a_second_click_changes_nothing()
    {
        var inv = Inv;
        await inv.GotoAsync();
        await inv.Card("2").ClickAsync();
        Assert.That(await inv.RowIdsAsync(), Is.EqualTo(new[] { "P-004" }));
        await Expect(inv.StatusSelect).ToHaveValueAsync("2");
        await inv.Card("2").ClickAsync();
        Assert.That(await inv.RowIdsAsync(), Is.EqualTo(new[] { "P-004" }));
        await inv.Card("").ClickAsync();
        Assert.That(await inv.RowIdsAsync(), Is.EqualTo(SeedData.AllIds));
        await Expect(inv.StatusSelect).ToHaveValueAsync("");
    }

    [Test, Property("Covers", "TC-INV-014, TC-INV-015")]
    public async Task AUT_INV_03_Cards_count_search_scope_and_units_follow_the_status()
    {
        var inv = Inv;
        await inv.GotoAsync();
        await inv.Search.FillAsync("alu");
        await expectUnits("63");
        await inv.StatusSelect.SelectOptionAsync("1");
        Assert.That(await inv.RowIdsAsync(), Is.EqualTo(new[] { "P-002" }));
        Assert.That(await inv.CardCountsAsync(), Is.EqualTo(new[] { "2", "1", "1", "0" }));
        await Expect(inv.Count).ToHaveTextAsync("Showing 1\u20131 of 1 items");

        await inv.Search.FillAsync("");
        foreach (var (st, units) in new[] { ("0", "768"), ("1", "13"), ("2", "0"), ("", "781") })
        {
            await inv.StatusSelect.SelectOptionAsync(st);
            await expectUnits(units);
        }

        async Task expectUnits(string v) => await Expect(inv.UnitsCard.Locator(".n")).ToHaveTextAsync(v);
    }

    [Test, Property("Covers", "TC-INV-011, CL-INV-15")]
    public async Task AUT_INV_03_Category_filter_shows_scope_line_and_card_counts()
    {
        var inv = Inv;
        await inv.GotoAsync();
        await inv.CategorySelect.SelectOptionAsync("Hydraulics");
        Assert.That(await inv.RowIdsAsync(), Is.EqualTo(new[] { "P-004", "P-006", "P-010" }));
        await Expect(inv.Scope).ToContainTextAsync("Showing parts in Hydraulics (3 of 10 in the catalogue)");
        Assert.That(await inv.CardCountsAsync(), Is.EqualTo(new[] { "3", "1", "1", "1" }));

        await inv.CategorySelect.SelectOptionAsync("");
        Assert.That(await inv.RowIdsAsync(), Is.EqualTo(SeedData.AllIds));
        await Expect(inv.Scope).ToBeEmptyAsync();
    }

    // ------------------------------------------------------------------ AUT-INV-04 combine and clear

    [Test, Property("Covers", "TC-INV-016, TC-INV-017, CL-INV-14")]
    public async Task AUT_INV_04_Combined_filters_and_the_scope_Clear_link()
    {
        var inv = Inv;
        await inv.GotoAsync();
        await inv.Search.FillAsync("pump");
        await inv.CategorySelect.SelectOptionAsync("Hydraulics");
        await inv.StatusSelect.SelectOptionAsync("0");
        Assert.That(await inv.RowIdsAsync(), Is.EqualTo(new[] { "P-010" }));
        await Expect(inv.Scope).ToContainTextAsync("Showing parts matching \u201Cpump\u201D in Hydraulics (1 of 10 in the catalogue)");
        await Expect(inv.ClearAll).ToBeEnabledAsync();

        await inv.ScopeClear.ClickAsync();
        await Expect(inv.Search).ToHaveValueAsync("");
        await Expect(inv.CategorySelect).ToHaveValueAsync("");
        await Expect(inv.StatusSelect).ToHaveValueAsync("0");
        Assert.That((await inv.RowIdsAsync()).Length, Is.EqualTo(6));
        await Expect(inv.Scope).ToBeEmptyAsync();
    }

    [Test, Property("Covers", "TC-INV-018, CL-INV-14")]
    public async Task AUT_INV_04_Clear_all_resets_filters_keeps_sort_and_sort_alone_does_not_enable_it()
    {
        var inv = Inv;
        await inv.GotoAsync();
        await inv.SortSelect.SelectOptionAsync("sku");
        await Expect(inv.ClearAll).ToBeDisabledAsync();

        await inv.Search.FillAsync("a");
        await inv.CategorySelect.SelectOptionAsync("Hydraulics");
        await inv.StatusSelect.SelectOptionAsync("0");
        await Expect(inv.ClearAll).ToBeEnabledAsync();
        await inv.ClearAll.ClickAsync();

        await Expect(inv.Search).ToHaveValueAsync("");
        await Expect(inv.CategorySelect).ToHaveValueAsync("");
        await Expect(inv.StatusSelect).ToHaveValueAsync("");
        await Expect(inv.SortSelect).ToHaveValueAsync("sku");
        await Expect(inv.ClearAll).ToBeDisabledAsync();
        Assert.That(await inv.RowIdsAsync(), Is.EqualTo(SeedData.SortedBySku));
    }

    // ------------------------------------------------------------------ AUT-INV-05 sorting

    [TestCase("", "default")]
    [TestCase("sku", "sku")]
    [TestCase("name", "name")]
    [TestCase("stockA", "stock_low_to_high")]
    [TestCase("stockD", "stock_high_to_low")]
    [Property("Covers", "TC-INV-019..022")]
    public async Task AUT_INV_05_Sort_order(string sortValue, string label)
    {
        var inv = Inv;
        await inv.GotoAsync();
        await inv.SortSelect.SelectOptionAsync(sortValue);
        var expected = sortValue switch
        {
            "sku" => SeedData.SortedBySku,
            "name" => SeedData.SortedByName,
            "stockA" => SeedData.SortedByStockAsc,
            "stockD" => SeedData.SortedByStockDesc,
            _ => SeedData.AllIds,
        };
        Assert.That(await inv.RowIdsAsync(), Is.EqualTo(expected), "sort " + label);
    }

    // ------------------------------------------------------------------ AUT-INV-06 paging (TD-01)

    [Test, Category("Bulk"), Property("Covers", "TC-INV-023, CL-INV-19..21")]
    public async Task AUT_INV_06_Rows_per_page_and_footer_ranges()
    {
        DbHelper.LoadBulk();
        var inv = Inv;
        await inv.GotoAsync();
        await Expect(inv.Count).ToHaveTextAsync("Showing 1\u201310 of 60 items");
        Assert.That(await inv.PagerLabelsAsync(), Is.EqualTo(new[] { "Previous", "1", "2", "\u2026", "6", "Next" }));

        await inv.PageSize.SelectOptionAsync("25");
        await Expect(inv.Count).ToHaveTextAsync("Showing 1\u201325 of 60 items");
        Assert.That(await inv.PagerLabelsAsync(), Is.EqualTo(new[] { "Previous", "1", "2", "3", "Next" }));

        await inv.PageSize.SelectOptionAsync("50");
        await Expect(inv.Count).ToHaveTextAsync("Showing 1\u201350 of 60 items");
        Assert.That(await inv.PagerLabelsAsync(), Is.EqualTo(new[] { "Previous", "1", "2", "Next" }));

        await inv.PageSize.SelectOptionAsync("10");
        Assert.That(await inv.PagerLabelsAsync(), Is.EqualTo(new[] { "Previous", "1", "2", "\u2026", "6", "Next" }));
    }

    [Test, Category("Bulk"), Property("Covers", "TC-INV-024")]
    public async Task AUT_INV_06_Pager_navigation_and_button_sets()
    {
        DbHelper.LoadBulk();
        var inv = Inv;
        await inv.GotoAsync();
        await Expect(Page.Locator("#pager button[data-f='pp']")).ToBeDisabledAsync();

        await Page.Locator("#pager [aria-label='Page 2']").ClickAsync();
        await Expect(inv.Count).ToHaveTextAsync("Showing 11\u201320 of 60 items");
        await Expect(inv.CurrentPageButton).ToHaveTextAsync("2");

        await Page.Locator("#pager button[data-f='pn']").ClickAsync();
        await Expect(inv.CurrentPageButton).ToHaveTextAsync("3");
        Assert.That(await inv.PagerLabelsAsync(), Is.EqualTo(new[] { "Previous", "1", "2", "3", "4", "\u2026", "6", "Next" }));

        await Page.Locator("#pager [aria-label='Page 4']").ClickAsync();
        Assert.That(await inv.PagerLabelsAsync(), Is.EqualTo(new[] { "Previous", "1", "\u2026", "3", "4", "5", "6", "Next" }));

        await Page.Locator("#pager [aria-label='Page 6']").ClickAsync();
        await Expect(inv.Count).ToHaveTextAsync("Showing 51\u201360 of 60 items");
        await Expect(Page.Locator("#pager button[data-f='pn']")).ToBeDisabledAsync();

        await Page.Locator("#pager button[data-f='pp']").ClickAsync();
        await Expect(inv.CurrentPageButton).ToHaveTextAsync("5");
    }

    [Test, Category("Bulk"), Property("Covers", "TC-INV-025")]
    public async Task AUT_INV_06_Every_filter_change_returns_to_page_1()
    {
        DbHelper.LoadBulk();
        var inv = Inv;
        var changes = new (string Name, Func<Task> Apply)[]
        {
            ("search", () => inv.Search.FillAsync("e")),
            ("category", async () => { await inv.CategorySelect.SelectOptionAsync("Motion"); }),
            ("status", async () => { await inv.StatusSelect.SelectOptionAsync("0"); }),
            ("sort", async () => { await inv.SortSelect.SelectOptionAsync("sku"); }),
            ("page size", async () => { await inv.PageSize.SelectOptionAsync("25"); }),
        };
        foreach (var (_, apply) in changes)
        {
            await inv.GotoAsync("?p=3");
            await Expect(inv.CurrentPageButton).ToHaveTextAsync("3");
            await apply();
            await Expect(inv.CurrentPageButton).ToHaveTextAsync("1");
        }
    }

    // ------------------------------------------------------------------ AUT-INV-16 dialog

    [Test, Property("Covers", "TC-INV-050..052, CL-INV-31, CL-INV-32")]
    public async Task AUT_INV_16_Details_dialog_shows_fields_link_and_closes()
    {
        var inv = Inv;
        await inv.GotoAsync();
        await Expect(inv.Dialog).ToBeHiddenAsync();
        await inv.DetailsButton("P-001").ClickAsync();

        await Expect(inv.Dialog).ToBeVisibleAsync();
        await Expect(inv.DialogTitle).ToHaveTextAsync("Titanium Rocker Lever");
        var terms = (await inv.DialogBody.Locator("dt").AllTextContentsAsync()).ToArray();
        var values = (await inv.DialogBody.Locator("dd").AllTextContentsAsync()).ToArray();
        Assert.That(terms, Is.EqualTo(new[] { "SKU", "Category", "Material", "Vendor", "Stock", "Status" }));
        Assert.That(values, Is.EqualTo(new[] { "TRL-4402-TI", "Valvetrain", "Grade 5 Titanium", "\u2014", "128 units", "In stock" }));
        await Expect(inv.DialogLink).ToContainTextAsync("View full details & vendor contact");
        await Expect(inv.DialogLink).ToHaveAttributeAsync("href", "/Products?selectedId=P-001");
        await Expect(inv.DialogClose).ToHaveTextAsync("Close");

        await inv.DialogClose.ClickAsync();
        await Expect(inv.Dialog).ToBeHiddenAsync();
        await inv.DetailsButton("P-001").ClickAsync();
        await Expect(inv.Dialog).ToBeVisibleAsync();
        await Page.Keyboard.PressAsync("Escape");
        await Expect(inv.Dialog).ToBeHiddenAsync();
    }

    [Test, Property("Covers", "TC-INV-051")]
    public async Task AUT_INV_16_Dialog_link_opens_the_part_on_Product_Details()
    {
        var inv = Inv;
        await inv.GotoAsync();
        await inv.DetailsButton("P-001").ClickAsync();
        await inv.DialogLink.ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(@"/Products\?selectedId=P-001$"));
        await Expect(new ProductsPage(Page).DetailTitle).ToHaveTextAsync("Titanium Rocker Lever");
    }
}

using System.Text.RegularExpressions;
using MechSoft.Tests.Shared;
using MechSoft.Web.UiTests.Fixtures;
using MechSoft.Web.UiTests.Pages;
using NUnit.Framework;

namespace MechSoft.Web.UiTests.Inventory;

/// <summary>REQ-01: the view state lives in the URL query string and survives reload, deep links and Back.</summary>
[TestFixture, Category("Regression"), Category("Req")]
public class ViewStateTests : UiTestBase
{
    private InventoryPage Inv => new(Page);

    // ------------------------------------------------------------------ AUT-INV-07 reload keeps the state

    [Test, Property("Covers", "TC-INV-026, CL-INV-34")]
    public async Task AUT_INV_07_Reload_keeps_the_search()
    {
        var inv = Inv;
        await inv.GotoAsync();
        await inv.Search.FillAsync("alu");
        Assert.That(QueryOf(Page), Is.EqualTo("?q=alu"));
        await Page.ReloadAsync();
        await Expect(inv.Search).ToHaveValueAsync("alu");
        Assert.That(await inv.RowIdsAsync(), Is.EqualTo(new[] { "P-002", "P-007" }));
        await Expect(inv.Scope).ToContainTextAsync("matching \u201Calu\u201D");
        Assert.That(QueryOf(Page), Is.EqualTo("?q=alu"));
    }

    [Test, Property("Covers", "TC-INV-027")]
    public async Task AUT_INV_07_Reload_keeps_category_status_and_sort()
    {
        var inv = Inv;
        await inv.GotoAsync();
        await inv.CategorySelect.SelectOptionAsync("Hydraulics");
        await inv.StatusSelect.SelectOptionAsync("1");
        await inv.SortSelect.SelectOptionAsync("stockD");
        Assert.That(QueryOf(Page), Is.EqualTo("?cat=Hydraulics&st=1&sort=stockD"));
        await Page.ReloadAsync();
        await Expect(inv.CategorySelect).ToHaveValueAsync("Hydraulics");
        await Expect(inv.StatusSelect).ToHaveValueAsync("1");
        await Expect(inv.SortSelect).ToHaveValueAsync("stockD");
        Assert.That(await inv.RowIdsAsync(), Is.EqualTo(new[] { "P-006" }));
    }

    [Test, Category("Bulk"), Property("Covers", "TC-INV-028")]
    public async Task AUT_INV_07_Reload_keeps_page_size_and_page()
    {
        DbHelper.LoadBulk();
        var inv = Inv;
        await inv.GotoAsync();
        await inv.PageSize.SelectOptionAsync("25");
        await Page.Locator("#pager [aria-label='Page 3']").ClickAsync();
        Assert.That(QueryOf(Page), Is.EqualTo("?ps=25&p=3"));
        await Page.ReloadAsync();
        await Expect(inv.PageSize).ToHaveValueAsync("25");
        await Expect(inv.Count).ToHaveTextAsync("Showing 51\u201360 of 60 items");
        await Expect(inv.CurrentPageButton).ToHaveTextAsync("3");
    }

    [Test, Category("Bulk"), Property("Covers", "TC-INV-029")]
    public async Task AUT_INV_07_Reload_keeps_all_view_state_together()
    {
        DbHelper.LoadBulk();
        var inv = Inv;
        await inv.GotoAsync();
        await inv.Search.FillAsync("part");
        await inv.CategorySelect.SelectOptionAsync("Hydraulics");
        await inv.StatusSelect.SelectOptionAsync("0");
        await inv.SortSelect.SelectOptionAsync("sku");
        await Page.Locator("#pager [aria-label='Page 2']").ClickAsync();
        await Page.ReloadAsync();
        await Expect(inv.Count).ToHaveTextAsync("Showing 11\u201311 of 11 items");
        Assert.That(QueryOf(Page), Is.EqualTo("?q=part&cat=Hydraulics&st=0&sort=sku&p=2"));
    }

    [Test, Property("Covers", "TC-INV-035")]
    public async Task AUT_INV_07_Saving_a_row_does_not_change_the_URL_and_reload_keeps_the_view()
    {
        var inv = Inv;
        await inv.GotoAsync("?q=alu&st=1");
        await inv.SaveAsync("P-002", "7");
        await Expect(inv.Toast).ToContainTextAsync("Saved ACT-9021-CAL: 7 units, Low stock.");
        Assert.That(QueryOf(Page), Is.EqualTo("?q=alu&st=1"));
        await Page.ReloadAsync();
        await Expect(inv.Search).ToHaveValueAsync("alu");
        await Expect(inv.StatusSelect).ToHaveValueAsync("1");
        await Expect(inv.Stock("P-002")).ToHaveValueAsync("7");
    }

    // ------------------------------------------------------------------ AUT-INV-08 deep links and URL rules

    [Test, Property("Covers", "TC-INV-030")]
    public async Task AUT_INV_08_Deep_link_applies_the_state()
    {
        var inv = Inv;
        await inv.GotoAsync("?q=pump&cat=Hydraulics&st=0&sort=sku");
        await Expect(inv.Search).ToHaveValueAsync("pump");
        await Expect(inv.CategorySelect).ToHaveValueAsync("Hydraulics");
        await Expect(inv.StatusSelect).ToHaveValueAsync("0");
        await Expect(inv.SortSelect).ToHaveValueAsync("sku");
        Assert.That(await inv.RowIdsAsync(), Is.EqualTo(new[] { "P-010" }));
    }

    [Test, Category("Bulk"), Property("Covers", "TC-INV-030")]
    public async Task AUT_INV_08_Deep_link_with_page_size_and_page()
    {
        DbHelper.LoadBulk();
        var inv = Inv;
        await inv.GotoAsync("?ps=25&p=2");
        await Expect(inv.Count).ToHaveTextAsync("Showing 26\u201350 of 60 items");
    }

    [TestCase("?st=9", "", TestName = "AUT_INV_08_Unknown_status_becomes_default")]
    [TestCase("?sort=bad", "", TestName = "AUT_INV_08_Unknown_sort_becomes_default")]
    [TestCase("?ps=7", "", TestName = "AUT_INV_08_Page_size_7_becomes_10")]
    [TestCase("?p=0", "", TestName = "AUT_INV_08_Page_0_becomes_1")]
    [TestCase("?p=abc", "", TestName = "AUT_INV_08_Page_abc_becomes_1")]
    [TestCase("?p=99", "?p=6", TestName = "AUT_INV_08_Page_99_becomes_the_last_page")]
    [TestCase("?cat=Nope", "", TestName = "AUT_INV_08_Unknown_category_becomes_none")]
    [Category("Bulk"), Property("Covers", "TC-INV-031, BVA-INV-11..13")]
    public async Task AUT_INV_08_Invalid_parameters_are_sanitised_and_the_URL_rewritten(string opened, string expectedQuery)
    {
        DbHelper.LoadBulk();
        var inv = Inv;
        await inv.GotoAsync(opened);
        Assert.That(QueryOf(Page), Is.EqualTo(expectedQuery));
        if (opened == "?p=99") await Expect(inv.Count).ToHaveTextAsync("Showing 51\u201360 of 60 items");
        if (opened == "?cat=Nope") await Expect(inv.CategorySelect).ToHaveValueAsync("");
    }

    [Test, Property("Covers", "TC-INV-031")]
    public async Task AUT_INV_08_Search_longer_than_200_characters_is_cut_to_200()
    {
        var inv = Inv;
        await inv.GotoAsync("?q=" + new string('a', 300));
        Assert.That((await inv.Search.InputValueAsync()).Length, Is.EqualTo(200));
        Assert.That(QueryOf(Page), Is.EqualTo("?q=" + new string('a', 200)));
    }

    [Test, Property("Covers", "TC-INV-032")]
    public async Task AUT_INV_08_Legacy_search_parameter_is_read_as_q_and_rewritten()
    {
        var inv = Inv;
        await inv.GotoAsync("?search=TRL-4402-TI");
        await Expect(inv.Search).ToHaveValueAsync("TRL-4402-TI");
        Assert.That(await inv.RowIdsAsync(), Is.EqualTo(new[] { "P-001" }));
        Assert.That(QueryOf(Page), Is.EqualTo("?q=TRL-4402-TI"));
    }

    [Test, Category("Bulk"), Property("Covers", "TC-INV-033")]
    public async Task AUT_INV_08_Clear_all_updates_the_URL_and_keeps_only_the_sort()
    {
        DbHelper.LoadBulk();
        var inv = Inv;
        await inv.GotoAsync("?q=part&cat=Hydraulics&st=0&sort=sku&p=2");
        await inv.ClearAll.ClickAsync();
        Assert.That(QueryOf(Page), Is.EqualTo("?sort=sku"));
        await Page.ReloadAsync();
        await Expect(inv.SortSelect).ToHaveValueAsync("sku");
        await Expect(inv.Search).ToHaveValueAsync("");
        await Expect(inv.StatusSelect).ToHaveValueAsync("");
    }

    [Test, Property("Covers", "TC-INV-034")]
    public async Task AUT_INV_08_Back_restores_the_view_and_the_sidebar_link_shows_defaults()
    {
        var inv = Inv;
        await inv.GotoAsync("?q=alu&st=1");
        await inv.DetailsButton("P-002").ClickAsync();
        await inv.DialogLink.ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(@"/Products\?selectedId=P-002$"));

        await Page.GoBackAsync();
        await Expect(inv.Count).ToHaveTextAsync(new Regex("^Showing "));
        Assert.That(QueryOf(Page), Is.EqualTo("?q=alu&st=1"));
        await Expect(inv.Search).ToHaveValueAsync("alu");
        Assert.That(await inv.RowIdsAsync(), Is.EqualTo(new[] { "P-002" }));

        await Page.Locator("aside a[href='/Inventory']").ClickAsync();
        await Expect(inv.Count).ToHaveTextAsync("Showing 1\u201310 of 10 items");
        Assert.That(QueryOf(Page), Is.Empty);
        Assert.That((await inv.RowIdsAsync()).Length, Is.EqualTo(10));
    }

    [Test, Property("Covers", "TC-PD-018, TC-INV-032")]
    public async Task AUT_INV_08_Product_Details_link_opens_Inventory_filtered_to_the_SKU()
    {
        var products = new ProductsPage(Page);
        await products.GotoAsync("?selectedId=P-001");
        await products.InventoryLink.ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(@"/Inventory\?q=TRL-4402-TI$"));
        await Expect(Inv.Rows).ToHaveCountAsync(1);
        Assert.That(await Inv.RowIdsAsync(), Is.EqualTo(new[] { "P-001" }));
    }
}

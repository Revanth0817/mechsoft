using System.Text.RegularExpressions;
using MechSoft.Tests.Shared;
using MechSoft.Web.UiTests.Fixtures;
using MechSoft.Web.UiTests.Pages;
using Microsoft.Playwright;
using NUnit.Framework;

namespace MechSoft.Web.UiTests.Inventory;

/// <summary>Inline stock and status editing on the Inventory page.</summary>
[TestFixture, Category("Regression")]
public class EditTests : UiTestBase
{
    private InventoryPage Inv => new(Page);

    // ------------------------------------------------------------------ AUT-INV-09 / 49 save and persist

    [Test, Category("Smoke"), Category("Req"), Property("Covers", "TC-INV-036, TC-INV-049, CL-INV-22, CL-INV-23, CL-INV-37")]
    public async Task AUT_INV_09_Increase_stock_saves_updates_totals_and_persists()
    {
        var inv = Inv;
        await inv.GotoAsync();
        await Expect(inv.Save("P-002")).ToBeDisabledAsync();
        await inv.Stock("P-002").FillAsync("25");
        await Expect(inv.Save("P-002")).ToBeEnabledAsync();

        var response = await inv.ClickSaveAsync("P-002");
        Assert.That(response.Status, Is.EqualTo(200));
        var json = (await response.JsonAsync())!.Value;
        Assert.That(json.GetProperty("success").GetBoolean(), Is.True);
        Assert.That(json.GetProperty("version").GetInt32(), Is.EqualTo(2));

        var post = response.Request.PostData ?? "";
        Assert.That(response.Request.Method, Is.EqualTo("POST"));
        foreach (var part in new[] { "id=P-002", "stock=25", "status=1", "version=1", "__RequestVerificationToken=" })
            Assert.That(post, Does.Contain(part));

        await Expect(inv.Toast).ToHaveTextAsync("Saved ACT-9021-CAL: 25 units, Low stock.");
        await Expect(inv.Save("P-002")).ToBeDisabledAsync();
        await Expect(inv.Summary).ToHaveTextAsync("10 parts and 800 units in the catalogue.");
        await Expect(inv.Row("P-002")).ToHaveAttributeAsync("data-version", "2");

        await Page.ReloadAsync();
        await Expect(inv.Stock("P-002")).ToHaveValueAsync("25");
        await Expect(inv.Row("P-002").Locator(".badge")).ToHaveTextAsync("Low stock");
        Assert.That(DbHelper.Get("P-002"), Is.EqualTo((Stock: 25, Status: 1, Version: 2)));
    }

    // ------------------------------------------------------------------ AUT-INV-10 transitions

    [Test, Category("Smoke"), Property("Covers", "TC-INV-037")]
    public async Task AUT_INV_10_Change_status_with_new_stock()
    {
        var inv = Inv;
        await inv.GotoAsync();
        await inv.SaveAsync("P-001", "5", "1");
        await Expect(inv.Toast).ToHaveTextAsync("Saved TRL-4402-TI: 5 units, Low stock.");
        await Expect(inv.Row("P-001").Locator(".badge")).ToHaveClassAsync(new Regex(@"\bb1\b"));
        Assert.That(await inv.CardCountsAsync(), Is.EqualTo(new[] { "10", "5", "4", "1" }));
        await Expect(inv.UnitsCard.Locator(".n")).ToHaveTextAsync("658");
        Assert.That(DbHelper.Get("P-001"), Is.EqualTo((Stock: 5, Status: 1, Version: 2)));
    }

    [Test, Category("Smoke"), Property("Covers", "TC-INV-038")]
    public async Task AUT_INV_10_Reduce_to_zero_forces_Out_of_stock()
    {
        var inv = Inv;
        await inv.GotoAsync();
        await inv.Stock("P-005").FillAsync("0");
        await Expect(inv.Status("P-005")).ToHaveValueAsync("2");
        await Expect(inv.Status("P-005").Locator("option[value='0']")).ToBeDisabledAsync();
        await Expect(inv.Status("P-005").Locator("option[value='1']")).ToBeDisabledAsync();
        await inv.ClickSaveAsync("P-005");
        await Expect(inv.Toast).ToHaveTextAsync("Saved SRV-2274-HD: 0 units, Out of stock.");
        await Expect(inv.Row("P-005").Locator(".badge")).ToHaveClassAsync(new Regex(@"\bb2\b"));
        Assert.That(await inv.CardCountsAsync(), Is.EqualTo(new[] { "10", "5", "3", "2" }));
    }

    [Test, Category("Smoke"), Property("Covers", "TC-INV-039")]
    public async Task AUT_INV_10_Restock_from_zero_switches_to_In_stock_and_Low_stock_is_also_savable()
    {
        var inv = Inv;
        await inv.GotoAsync();
        await inv.Stock("P-004").FillAsync("10");
        await Expect(inv.Status("P-004")).ToHaveValueAsync("0");
        await Expect(inv.Status("P-004").Locator("option[value='2']")).ToBeDisabledAsync();
        await inv.ClickSaveAsync("P-004");
        await Expect(inv.Toast).ToHaveTextAsync("Saved HYD-5560-CYL: 10 units, In stock.");

        await inv.Stock("P-004").FillAsync("11");
        await inv.Status("P-004").SelectOptionAsync("1");
        await inv.ClickSaveAsync("P-004");
        await Expect(inv.Toast).ToHaveTextAsync("Saved HYD-5560-CYL: 11 units, Low stock.");
        Assert.That(DbHelper.Get("P-004"), Is.EqualTo((Stock: 11, Status: 1, Version: 3)));
    }

    [Test, Category("Smoke"), Property("Covers", "TC-INV-041")]
    public async Task AUT_INV_10_Choosing_Out_of_stock_sets_the_stock_box_to_zero()
    {
        var inv = Inv;
        await inv.GotoAsync();
        await inv.Status("P-008").SelectOptionAsync("2");
        await Expect(inv.Stock("P-008")).ToHaveValueAsync("0");
        await Expect(inv.Status("P-008").Locator("option[value='0']")).ToBeDisabledAsync();
        await Expect(inv.Status("P-008").Locator("option[value='1']")).ToBeDisabledAsync();
        await Expect(inv.Save("P-008")).ToBeEnabledAsync();
        await inv.ClickSaveAsync("P-008");
        await Expect(inv.Toast).ToHaveTextAsync("Saved SNS-1042-PRX: 0 units, Out of stock.");
    }

    // ------------------------------------------------------------------ AUT-INV-11 live rules

    [Test, Property("Covers", "TC-INV-040, CL-INV-24")]
    public async Task AUT_INV_11_Save_button_follows_the_dirty_state()
    {
        var inv = Inv;
        await inv.GotoAsync();
        await Expect(inv.Save("P-001")).ToBeDisabledAsync();
        await inv.Stock("P-001").FillAsync("129");
        await Expect(inv.Save("P-001")).ToBeEnabledAsync();
        await inv.Stock("P-001").FillAsync("128");
        await Expect(inv.Save("P-001")).ToBeDisabledAsync();
        await inv.Status("P-001").SelectOptionAsync("1");
        await Expect(inv.Save("P-001")).ToBeEnabledAsync();
        await inv.Status("P-001").SelectOptionAsync("0");
        await Expect(inv.Save("P-001")).ToBeDisabledAsync();
    }

    [Test, Property("Covers", "TC-INV-042, CL-INV-25")]
    public async Task AUT_INV_11_Typing_zero_leaves_only_Out_of_stock()
    {
        var inv = Inv;
        await inv.GotoAsync();
        await inv.Stock("P-001").FillAsync("");
        await inv.Stock("P-001").FillAsync("0");
        await Expect(inv.Status("P-001")).ToHaveValueAsync("2");
        await Expect(inv.Status("P-001").Locator("option[value='0']")).ToBeDisabledAsync();
        await Expect(inv.Status("P-001").Locator("option[value='1']")).ToBeDisabledAsync();
        await Expect(inv.Status("P-001").Locator("option[value='2']")).ToBeEnabledAsync();
    }

    [Test, Property("Covers", "TC-INV-043, CL-INV-26")]
    public async Task AUT_INV_11_Typing_a_positive_number_on_an_Out_of_stock_row_switches_to_In_stock()
    {
        var inv = Inv;
        await inv.GotoAsync();
        await inv.Stock("P-004").FillAsync("1");
        await Expect(inv.Status("P-004")).ToHaveValueAsync("0");
        await Expect(inv.Status("P-004").Locator("option[value='2']")).ToBeDisabledAsync();
    }

    // ------------------------------------------------------------------ AUT-INV-12 Enter key

    [Test, Property("Covers", "TC-INV-044, CL-INV-33")]
    public async Task AUT_INV_12_Enter_saves_once_and_does_nothing_when_Save_is_disabled()
    {
        var inv = Inv;
        await inv.GotoAsync();
        var requests = 0;
        Page.Request += (_, r) => { if (r.Url.Contains("handler=UpdateStock")) requests++; };

        await inv.Stock("P-003").FillAsync("300");
        await Page.RunAndWaitForResponseAsync(
            async () => await inv.Stock("P-003").PressAsync("Enter"), r => r.Url.Contains("handler=UpdateStock"));
        await Expect(inv.Toast).ToContainTextAsync("Saved BRG-1188-SS: 300 units");
        Assert.That(requests, Is.EqualTo(1));

        await inv.Stock("P-003").PressAsync("Enter");
        // A request would be started synchronously by the click handler; a short settle time makes the negative check reliable.
        await Page.WaitForTimeoutAsync(300);
        Assert.That(requests, Is.EqualTo(1), "Enter on a clean row must not send a request");
    }

    // ------------------------------------------------------------------ AUT-INV-13 row leaves the view

    [Test, Property("Covers", "TC-INV-045, CL-INV-30")]
    public async Task AUT_INV_13_Row_that_leaves_the_filtered_view_explains_why()
    {
        var inv = Inv;
        await inv.GotoAsync("?st=1");
        await inv.Stock("P-002").FillAsync("8");
        await inv.Status("P-002").SelectOptionAsync("0");
        await inv.ClickSaveAsync("P-002");
        await Expect(inv.Toast).ToContainTextAsync("Saved ACT-9021-CAL: 8 units, In stock.");
        await Expect(inv.Toast).ToContainTextAsync("It is no longer shown here because the view is filtered to \u201CLow stock\u201D.");
        await Expect(inv.Row("P-002")).ToHaveCountAsync(0);
        await Expect(Page.Locator("#rows tr.flash")).ToHaveCountAsync(0);
        Assert.That(await inv.CardCountsAsync(), Is.EqualTo(new[] { "10", "7", "2", "1" }));
        Assert.That(QueryOf(Page), Is.EqualTo("?st=1"));
    }

    // ------------------------------------------------------------------ AUT-INV-14 timers and flash

    [Test, Property("Covers", "TC-INV-046, TC-INV-047, CL-INV-29, CL-INV-30")]
    public async Task AUT_INV_14_Toast_is_replaced_then_cleared_after_7_seconds_and_row_errors_stay()
    {
        await Page.Clock.InstallAsync(new ClockInstallOptions());     // before navigation, so the page's timers are controlled
        var inv = Inv;
        await inv.GotoAsync();

        await inv.SaveAsync("P-001", "129");
        await Expect(inv.Toast).ToHaveTextAsync("Saved TRL-4402-TI: 129 units, In stock.");
        await Expect(inv.Row("P-001")).ToHaveClassAsync(new Regex(@"\bflash\b"));

        await inv.SaveAsync("P-003", "300");
        await Expect(inv.Toast).ToHaveCountAsync(1);
        await Expect(inv.Toast).ToHaveTextAsync("Saved BRG-1188-SS: 300 units, In stock.");

        await Page.Clock.FastForwardAsync(8000);
        await Expect(inv.Toast).ToHaveCountAsync(0);

        await inv.Stock("P-001").FillAsync("");
        await inv.Save("P-001").ClickAsync();
        await Expect(inv.RowError("P-001")).ToHaveTextAsync("Enter a whole number of 0 or more. Nothing was saved.");
        await Page.Clock.FastForwardAsync(8000);
        await Expect(inv.RowError("P-001")).ToHaveTextAsync("Enter a whole number of 0 or more. Nothing was saved.");
    }

    // ------------------------------------------------------------------ AUT-INV-15 totals without reload

    [Test, Property("Covers", "TC-INV-048")]
    public async Task AUT_INV_15_Totals_refresh_without_loading_the_page_again()
    {
        var inv = Inv;
        await inv.GotoAsync();
        var pageLoads = 0;
        Page.Request += (_, r) =>
        {
            if (r.Method == "GET" && r.ResourceType == "document") pageLoads++;
        };
        await inv.SaveAsync("P-001", "200");
        await Expect(inv.Summary).ToHaveTextAsync("10 parts and 853 units in the catalogue.");
        await Expect(inv.UnitsCard.Locator(".n")).ToHaveTextAsync("853");
        Assert.That(pageLoads, Is.EqualTo(0));
    }

    // ------------------------------------------------------------------ AUT-INV-17 / 18 other pages

    [Test, Property("Covers", "TC-INV-053")]
    public async Task AUT_INV_17_Dashboard_reflects_a_part_that_became_out_of_stock()
    {
        await Page.GotoAsync("/");
        await Expect(DashboardTile("Low / Out of Stock")).ToHaveTextAsync("4");

        var inv = Inv;
        await inv.GotoAsync();
        await inv.SaveAsync("P-005", "0");

        await Page.GotoAsync("/");
        await Expect(DashboardTile("Low / Out of Stock")).ToHaveTextAsync("5");
        await Expect(DashboardTile("Active SKUs")).ToHaveTextAsync("10");
        var row = Page.Locator("tbody tr").Filter(new() { HasText = "SRV-2274-HD" });
        await Expect(row).ToHaveCountAsync(1);
        await Expect(row.Locator("td").Nth(2)).ToHaveTextAsync("0");
        await Expect(row.Locator("td").Nth(3)).ToContainTextAsync("Out of Stock");
    }

    private ILocator DashboardTile(string label) =>
        Page.Locator("div.rounded-lg.border.bg-white.p-4").Filter(new() { HasText = label }).Locator("div.text-2xl");

    [Test, Property("Covers", "TC-INV-054")]
    public async Task AUT_INV_18_A_part_created_on_Product_Details_appears_on_Inventory()
    {
        var products = new ProductsPage(Page);
        await products.GotoAsync();
        await products.OpenNewAsync();
        await products.FillAsync(PartData.Minimal());
        await products.SubmitAsync();

        var inv = Inv;
        await inv.GotoAsync();
        await Expect(inv.Summary).ToHaveTextAsync("11 parts and 781 units in the catalogue.");
        await Expect(inv.Count).ToHaveTextAsync("Showing 1\u201310 of 11 items");
        Assert.That(await inv.PagerLabelsAsync(), Is.EqualTo(new[] { "Previous", "1", "2", "Next" }));
        var categories = (await inv.CategorySelect.Locator("option").AllTextContentsAsync()).ToArray();
        Assert.That(categories, Does.Contain("Test"));

        await Page.Locator("#pager [aria-label='Page 2']").ClickAsync();
        await Expect(inv.Stock("P-011")).ToHaveValueAsync("0");
        await Expect(inv.Row("P-011").Locator(".badge")).ToHaveTextAsync("Out of stock");
        await Expect(inv.Row("P-011").Locator("td[data-l='Vendor']")).ToHaveTextAsync("\u2014");
    }

    // ------------------------------------------------------------------ AUT-INV-19 / 20 failures

    [Test, Property("Covers", "TC-INV-055, ST-ROW-07")]
    public async Task AUT_INV_19_Part_deleted_after_the_page_loaded()
    {
        DbHelper.InsertPart("P-020", "TST-DEL-1", "Delete Me", stock: 5, status: 0);
        var inv = Inv;
        await inv.GotoAsync("?ps=25");
        await Expect(inv.Row("P-020")).ToHaveCountAsync(1);
        DbHelper.DeletePart("P-020");

        var response = await inv.SaveAsync("P-020", "20");
        Assert.That(response.Status, Is.EqualTo(200));
        await Expect(inv.RowError("P-020")).ToHaveTextAsync("That part no longer exists.");
        await Expect(inv.Stock("P-020")).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(inv.Save("P-020")).ToBeEnabledAsync();
        await Expect(inv.Stock("P-020")).ToHaveValueAsync("20");
    }

    [Test, Property("Covers", "TC-INV-056, ST-ROW-08, ST-ROW-09")]
    public async Task AUT_INV_20_Network_failure_keeps_the_input_and_a_retry_succeeds()
    {
        var inv = Inv;
        await inv.GotoAsync();
        await Page.RouteAsync(new Regex("handler=UpdateStock"), route => route.AbortAsync());

        await inv.Stock("P-001").FillAsync("129");
        await inv.Save("P-001").ClickAsync();
        await Expect(inv.RowError("P-001")).ToHaveTextAsync("Network error. Nothing was saved.");
        await Expect(inv.Save("P-001")).ToBeEnabledAsync();
        await Expect(inv.Stock("P-001")).ToHaveValueAsync("129");
        Assert.That(DbHelper.Get("P-001").Version, Is.EqualTo(1));

        await Page.UnrouteAllAsync();
        var response = await inv.ClickSaveAsync("P-001");
        Assert.That(response.Status, Is.EqualTo(200));
        await Expect(inv.Toast).ToContainTextAsync("Saved TRL-4402-TI: 129 units");
    }

    // ------------------------------------------------------------------ AUT-INV-26 invalid stock input

    [TestCase("", TestName = "AUT_INV_26_Empty_stock_is_refused")]
    [TestCase("-1", TestName = "AUT_INV_26_Minus_one_is_refused")]
    [TestCase("1.5", TestName = "AUT_INV_26_Decimal_is_refused")]
    [TestCase("1e3", TestName = "AUT_INV_26_Exponent_is_refused")]
    [TestCase("-0", TestName = "AUT_INV_26_Minus_zero_is_refused")]
    [Property("Covers", "PN-INV-08..12, BVA-INV-03, CL-INV-28")]
    public async Task AUT_INV_26_Invalid_stock_shows_a_row_message_and_sends_nothing(string text)
    {
        var inv = Inv;
        await inv.GotoAsync();
        var requests = 0;
        Page.Request += (_, r) => { if (r.Url.Contains("handler=UpdateStock")) requests++; };

        await inv.Stock("P-001").FillAsync(text);
        await Expect(inv.Save("P-001")).ToBeEnabledAsync();
        await inv.Save("P-001").ClickAsync();
        await Expect(inv.RowError("P-001")).ToHaveTextAsync("Enter a whole number of 0 or more. Nothing was saved.");
        await Expect(inv.Stock("P-001")).ToHaveAttributeAsync("aria-invalid", "true");
        Assert.That(requests, Is.EqualTo(0));
        Assert.That(DbHelper.Get("P-001"), Is.EqualTo((Stock: 128, Status: 0, Version: 1)));
    }

    // ------------------------------------------------------------------ AUT-INV-27 valid stock input

    [TestCase("0", "2", "Saved TRL-4402-TI: 0 units, Out of stock.", 0, TestName = "AUT_INV_27_Zero_Out_of_stock")]
    [TestCase("1", "1", "Saved TRL-4402-TI: 1 units, Low stock.", 1, TestName = "AUT_INV_27_One_Low_stock")]
    [TestCase("1", "0", "Saved TRL-4402-TI: 1 units, In stock.", 1, TestName = "AUT_INV_27_One_In_stock")]
    [TestCase("007", "0", "Saved TRL-4402-TI: 7 units, In stock.", 7, TestName = "AUT_INV_27_Leading_zeros")]
    [TestCase("2147483647", "0", "Saved TRL-4402-TI: 2,14,74,83,647 units, In stock.", 2147483647, TestName = "AUT_INV_27_Largest_int_with_en_IN_grouping")]
    [Property("Covers", "PN-INV-01..05, BVA-INV-01, 02, 04, 05")]
    public async Task AUT_INV_27_Valid_stock_values_are_saved(string text, string status, string toast, int stored)
    {
        var inv = Inv;
        await inv.GotoAsync();
        var response = await inv.SaveAsync("P-001", text, status);
        Assert.That(response.Status, Is.EqualTo(200));
        await Expect(inv.Toast).ToHaveTextAsync(toast);
        await Expect(inv.Save("P-001")).ToBeDisabledAsync();
        await Expect(inv.Stock("P-001")).ToHaveValueAsync(stored.ToString());
        Assert.That(DbHelper.Get("P-001").Stock, Is.EqualTo(stored));
        if (stored == int.MaxValue)
            await Expect(inv.Summary).ToContainTextAsync("2,14,74,84,300 units");
    }

    [Test, Property("Covers", "PN-INV-06, EP-INV-07")]
    public async Task AUT_INV_27_Retyping_the_saved_value_keeps_Save_disabled()
    {
        var inv = Inv;
        await inv.GotoAsync();
        var requests = 0;
        Page.Request += (_, r) => { if (r.Url.Contains("handler=UpdateStock")) requests++; };
        await inv.Stock("P-001").FillAsync("128");
        await Expect(inv.Save("P-001")).ToBeDisabledAsync();
        Assert.That(requests, Is.EqualTo(0));
    }
}

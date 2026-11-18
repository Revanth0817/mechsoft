using MechSoft.Web.UiTests.Fixtures;
using MechSoft.Web.UiTests.Pages;
using NUnit.Framework;

namespace MechSoft.Web.UiTests.Inventory;

/// <summary>REQ-02: concurrent edits are rejected with a version check. "A" and "B" are two independent browser sessions.</summary>
[TestFixture, Category("Regression"), Category("Req")]
public class ConflictTests : UiTestBase
{
    private const string ConflictNow10Low =
        "This part was changed by someone else (now 10 units, Low stock). Your change was not saved. Select Use latest values to continue.";

    private async Task<(InventoryPage A, InventoryPage B)> TwoLoadedSessionsAsync()
    {
        var a = new InventoryPage(Page);
        await a.GotoAsync();
        var b = new InventoryPage(await NewIsolatedPageAsync());
        await b.GotoAsync();
        return (a, b);
    }

    [Test, Category("Smoke"), Property("Covers", "TC-INV-057, ST-ROW-13, ST-VER-03, ST-VER-04")]
    public async Task AUT_INV_21_Stale_save_is_rejected_with_409_and_the_message()
    {
        var (a, b) = await TwoLoadedSessionsAsync();

        Assert.That((await a.SaveAsync("P-001", "10", "1")).Status, Is.EqualTo(200));
        var res = await b.SaveAsync("P-001", "20", "0");                       // B still holds version 1
        Assert.That(res.Status, Is.EqualTo(409));

        await Expect(b.RowError("P-001")).ToContainTextAsync(ConflictNow10Low);
        await Expect(b.UseLatest("P-001")).ToBeVisibleAsync();
        await Expect(b.UseLatest("P-001")).ToHaveTextAsync("Use latest values");
        Assert.That(DbHelper.Get("P-001"), Is.EqualTo((Stock: 10, Status: 1, Version: 2)));
    }

    [Test, Category("KnownGap"), Property("Defect", "DOC-VS-CODE: TC-INV-057 expects Save disabled after a conflict"),
     Property("Covers", "TC-INV-057")]
    public async Task AUT_INV_21_Save_is_disabled_after_a_conflict_until_Use_latest_values()
    {
        var (a, b) = await TwoLoadedSessionsAsync();
        await a.SaveAsync("P-001", "10", "1");
        await b.SaveAsync("P-001", "20", "0");
        await Expect(b.Save("P-001")).ToBeDisabledAsync();
    }

    [Test, Category("Smoke"), Property("Covers", "TC-INV-058, CL-INV-35, ST-VER-01, ST-ROW-10")]
    public async Task AUT_INV_22_Version_advances_without_a_reload()
    {
        var inv = new InventoryPage(Page);
        await inv.GotoAsync();
        await Expect(inv.Row("P-001")).ToHaveAttributeAsync("data-version", "1");

        Assert.That((await inv.SaveAsync("P-001", "100")).Status, Is.EqualTo(200));
        await Expect(inv.Row("P-001")).ToHaveAttributeAsync("data-version", "2");
        Assert.That((await inv.SaveAsync("P-001", "90")).Status, Is.EqualTo(200));
        await Expect(inv.Row("P-001")).ToHaveAttributeAsync("data-version", "3");
        Assert.That(DbHelper.GetVersion("P-001"), Is.EqualTo(3));
    }

    [Test, Property("Covers", "TC-INV-059")]
    public async Task AUT_INV_23_Stale_after_a_Product_Details_edit()
    {
        var b = new InventoryPage(await NewIsolatedPageAsync());
        await b.GotoAsync();

        var a = new ProductsPage(Page);
        await a.GotoAsync("?selectedId=P-002");
        await a.OpenEditAsync();
        await a.Name.FillAsync("Calibrated Linear Actuator v2");
        await a.SubmitAsync();
        Assert.That(DbHelper.GetVersion("P-002"), Is.EqualTo(2));

        var res = await b.SaveAsync("P-002", "9");
        Assert.That(res.Status, Is.EqualTo(409));
        await Expect(b.RowError("P-002")).ToContainTextAsync(
            "This part was changed by someone else (now 6 units, Low stock). Your change was not saved. Select Use latest values to continue.");
        Assert.That(DbHelper.Get("P-002"), Is.EqualTo((Stock: 6, Status: 1, Version: 2)));
        Assert.That(DbHelper.Text("P-002", "Name"), Is.EqualTo("Calibrated Linear Actuator v2"));
    }

    [Test, Property("Covers", "TC-INV-060, CL-INV-36, ST-ROW-14, ST-VER-06")]
    public async Task AUT_INV_24_Use_latest_values_loads_the_current_row_and_the_next_save_succeeds()
    {
        var (a, b) = await TwoLoadedSessionsAsync();
        await a.SaveAsync("P-001", "10", "1");
        await b.SaveAsync("P-001", "20", "0");

        await b.UseLatest("P-001").ClickAsync();
        await Expect(b.Stock("P-001")).ToHaveValueAsync("10");
        await Expect(b.Status("P-001")).ToHaveValueAsync("1");
        await Expect(b.Row("P-001")).ToHaveAttributeAsync("data-version", "2");
        await Expect(b.RowError("P-001")).ToBeEmptyAsync();
        await Expect(b.Save("P-001")).ToBeDisabledAsync();

        Assert.That((await b.SaveAsync("P-001", "15")).Status, Is.EqualTo(200));
        Assert.That(DbHelper.Get("P-001"), Is.EqualTo((Stock: 15, Status: 1, Version: 3)));
    }
}

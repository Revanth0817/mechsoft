using System.Net;
using MechSoft.Web.UiTests.Fixtures;
using MechSoft.Web.UiTests.Pages;
using NUnit.Framework;

namespace MechSoft.Web.UiTests.Products;

/// <summary>REQ-05: Edit on Product Details uses the part version. "A" and "B" are two browser sessions.</summary>
[TestFixture, Category("Regression"), Category("Req")]
public class ConflictTests : UiTestBase
{
    private const string Message =
        "Could not save the part: This part was changed by someone else after you opened it. Nothing was saved. Reload the page to see the latest values.";

    [Test, Category("Smoke"), Property("Covers", "TC-PD-042, CL-PD-28")]
    public async Task AUT_PD_18_Edit_after_a_stock_change_on_Inventory_is_refused_and_nothing_is_lost()
    {
        var a = new ProductsPage(Page);
        await a.GotoAsync("?selectedId=P-002");
        await a.OpenEditAsync();                                     // A now holds version 1

        var b = new InventoryPage(await NewIsolatedPageAsync());
        await b.GotoAsync();
        await b.SaveAsync("P-002", "25");

        await a.Name.FillAsync("Calibrated Linear Actuator Rev B");
        var result = await a.SubmitAsync();
        Assert.That(result.PostStatus, Is.EqualTo(200));
        await Expect(a.FormError).ToContainTextAsync(Message);
        Assert.That(DbHelper.Get("P-002"), Is.EqualTo((Stock: 25, Status: 1, Version: 2)));
        Assert.That(DbHelper.Text("P-002", "Name"), Is.EqualTo("Calibrated Linear Actuator"));
    }

    [Test, Property("Covers", "TC-PD-043, ST-VER-09")]
    public async Task AUT_PD_19_Two_Edit_sessions_the_second_save_is_refused()
    {
        var a = new ProductsPage(Page);
        await a.GotoAsync("?selectedId=P-001");
        await a.OpenEditAsync();

        var b = new ProductsPage(await NewIsolatedPageAsync());
        await b.GotoAsync("?selectedId=P-001");
        await b.OpenEditAsync();

        await a.Name.FillAsync("Titanium Rocker Lever A");
        Assert.That((await a.SubmitAsync()).PostStatus, Is.EqualTo(302));

        await b.VendorName.FillAsync("Vendor From B");
        var result = await b.SubmitAsync();
        Assert.That(result.PostStatus, Is.EqualTo(200));
        await Expect(b.FormError).ToContainTextAsync(Message);
        Assert.That(DbHelper.Text("P-001", "Name"), Is.EqualTo("Titanium Rocker Lever A"));
        Assert.That(DbHelper.Text("P-001", "VendorName") ?? "", Is.Empty);
        Assert.That(DbHelper.GetVersion("P-001"), Is.EqualTo(2));
    }

    [Test, Property("Covers", "TC-PD-044")]
    public async Task AUT_PD_20_After_a_conflict_reloading_and_editing_again_works_and_stock_is_kept()
    {
        var a = new ProductsPage(Page);
        await a.GotoAsync("?selectedId=P-002");
        await a.OpenEditAsync();
        var b = new InventoryPage(await NewIsolatedPageAsync());
        await b.GotoAsync();
        await b.SaveAsync("P-002", "25");
        await a.Name.FillAsync("Stale rename");
        await a.SubmitAsync();
        await Expect(a.FormError).ToBeVisibleAsync();

        await a.GotoAsync("?selectedId=P-002");
        await a.OpenEditAsync();
        await a.Name.FillAsync("Calibrated Actuator v2");
        Assert.That((await a.SubmitAsync()).PostStatus, Is.EqualTo(302));
        Assert.That(DbHelper.Get("P-002"), Is.EqualTo((Stock: 25, Status: 1, Version: 3)));
        Assert.That(DbHelper.Text("P-002", "Name"), Is.EqualTo("Calibrated Actuator v2"));
    }

    [Test, Property("Covers", "PN-PD-30..32, BVA-PD-14, EP-PD-35")]
    public async Task AUT_PD_21_Version_rules_on_the_Update_handler()
    {
        using var api = new ApiClient();
        var token = await api.TokenAsync("/Products");

        foreach (var wrong in new[] { "0", "2", "5" })          // current - 1, current + 1, far ahead (current is 1)
        {
            var part = PartData.Minimal("ACT-9021-CAL");
            part.Name = "Wrong version " + wrong;
            var res = await api.SavePartAsync(token, part, "P-002", wrong);
            Assert.That(res.StatusCode, Is.EqualTo(HttpStatusCode.OK), "version " + wrong);
            Assert.That(await res.Content.ReadAsStringAsync(), Does.Contain("changed by someone else"), "version " + wrong);
        }
        Assert.That(DbHelper.Get("P-002"), Is.EqualTo((Stock: 6, Status: 1, Version: 1)));
        Assert.That(DbHelper.Text("P-002", "Name"), Is.EqualTo("Calibrated Linear Actuator"));

        var ok = PartData.Minimal("ACT-9021-CAL");
        ok.Name = "Right version";
        Assert.That((await api.SavePartAsync(token, ok, "P-002", "1")).StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        Assert.That(DbHelper.GetVersion("P-002"), Is.EqualTo(2));
    }

    [TestCase("abc", TestName = "AUT_PD_21_Non_numeric_version_is_a_400")]
    [TestCase(null, TestName = "AUT_PD_21_Missing_version_is_a_400")]
    [Property("Covers", "PN-PD-31, PN-PD-32, EP-PD-36")]
    public async Task AUT_PD_21_Missing_or_non_numeric_version_is_a_400(string? version)
    {
        using var api = new ApiClient();
        var token = await api.TokenAsync("/Products");
        var part = PartData.Minimal("ACT-9021-CAL");
        part.Name = "Should not be saved";
        var res = await api.SavePartAsync(token, part, "P-002", version);
        Assert.That((int)res.StatusCode, Is.EqualTo(400));
        Assert.That(DbHelper.GetVersion("P-002"), Is.EqualTo(1));
        Assert.That(DbHelper.Text("P-002", "Name"), Is.EqualTo("Calibrated Linear Actuator"));
    }
}

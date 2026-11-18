using System.Net;
using MechSoft.Web.UiTests.Fixtures;
using MechSoft.Web.UiTests.Pages;
using NUnit.Framework;

namespace MechSoft.Web.UiTests.Products;

/// <summary>REQ-04: Product Details never reads or writes stock, status, id or version from the form.</summary>
[TestFixture, Category("Regression"), Category("Req")]
public class ServerOwnedValueTests : UiTestBase
{
    private ProductsPage P => new(Page);

    [Test, Category("Smoke"), Property("Covers", "TC-PD-032, CL-PD-26, CL-PD-27")]
    public async Task AUT_PD_11_The_form_has_no_id_stock_status_or_version_fields()
    {
        var p = P;
        await p.GotoAsync("?selectedId=P-002");
        await p.OpenNewAsync();
        await p.CancelButton.ClickAsync();
        await p.OpenEditAsync();

        var hidden = await Page.Locator("input[type=hidden]").EvaluateAllAsync<string[]>("els => els.map(e => e.name)");
        Assert.That(hidden, Is.Not.Empty);
        Assert.That(hidden, Is.All.EqualTo("__RequestVerificationToken"));
        foreach (var name in new[] { "Id", "Stock", "Status", "Version" })
        {
            await Expect(Page.Locator($"[name='NewPart.{name}']")).ToHaveCountAsync(0);
            await Expect(Page.Locator($"#NewPart_{name}")).ToHaveCountAsync(0);
        }
    }

    [Test, Property("Covers", "TC-PD-033, EP-PD-37")]
    public async Task AUT_PD_12_Posted_Id_Stock_Status_and_Version_are_ignored_on_create()
    {
        using var api = new ApiClient();
        var token = await api.TokenAsync("/Products");
        var res = await api.SavePartAsync(token, PartData.Minimal("TST-INJ-1"), null, null,
            ("NewPart.Id", "P-001"), ("NewPart.Stock", "500"), ("NewPart.Status", "0"), ("NewPart.Version", "99"),
            ("Id", "P-001"), ("Stock", "500"), ("Status", "0"), ("Version", "99"));
        Assert.That(res.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));

        var id = DbHelper.IdBySku("TST-INJ-1");
        Assert.That(id, Is.EqualTo("P-011"));
        Assert.That(DbHelper.Get("P-011"), Is.EqualTo((Stock: 0, Status: 2, Version: 1)));
        Assert.That(DbHelper.Get("P-001"), Is.EqualTo((Stock: 128, Status: 0, Version: 1)));
        Assert.That(DbHelper.Text("P-001", "Sku"), Is.EqualTo("TRL-4402-TI"));
    }

    [Test, Property("Covers", "TC-PD-034, EP-PD-37")]
    public async Task AUT_PD_13_Posted_Stock_Status_and_Id_are_ignored_on_update_and_an_unknown_id_creates_nothing()
    {
        using var api = new ApiClient();
        var token = await api.TokenAsync("/Products");

        var part = PartData.Minimal("ACT-9021-CAL");
        part.Name = "Renamed By Api";
        var res = await api.SavePartAsync(token, part, "P-002", "1",
            ("NewPart.Id", "P-001"), ("NewPart.Stock", "999"), ("NewPart.Status", "0"), ("NewPart.Version", "50"));
        Assert.That(res.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        Assert.That(DbHelper.Get("P-002"), Is.EqualTo((Stock: 6, Status: 1, Version: 2)));
        Assert.That(DbHelper.Text("P-002", "Name"), Is.EqualTo("Renamed By Api"));
        Assert.That(DbHelper.Get("P-001"), Is.EqualTo((Stock: 128, Status: 0, Version: 1)));

        var missing = await api.SavePartAsync(token, PartData.Minimal("TST-GHOST"), "P-999", "1");
        Assert.That(missing.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var html = await missing.Content.ReadAsStringAsync();
        Assert.That(html, Does.Contain("Could not save the part"));
        Assert.That(html, Does.Contain("Part not found."));
        Assert.That(DbHelper.Exists("P-999"), Is.False);
        Assert.That(DbHelper.PartCount(), Is.EqualTo(10));
    }
}

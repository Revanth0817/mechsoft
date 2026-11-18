using System.Net;
using MechSoft.Web.UiTests.Fixtures;
using MechSoft.Web.UiTests.Pages;
using NUnit.Framework;

namespace MechSoft.Web.UiTests.Products;

/// <summary>REQ-07: leading and trailing white space is removed from every text field before saving (TD-25).</summary>
[TestFixture, Category("Regression"), Category("Req")]
public class TrimTests : UiTestBase
{
    private ProductsPage P => new(Page);

    private static PartData Padded(string pad) => new()
    {
        Sku = pad + "TST-TRIM-1" + pad, Name = pad + "Trim Name" + pad, Material = pad + "Alloy 7075" + pad, Category = pad + "Test" + pad,
        VendorName = pad + "Vendor Co" + pad, Contact = pad + "R. Kumar" + pad, Email = "sales@titanmet.example",
        Phone = pad + "+91 99941 42288" + pad, Notes = pad + "Line one\nLine two" + pad,
        Specs = new() { (pad + "Torque" + pad, pad + "45 N-m" + pad), (pad + "Finish" + pad, pad + "Anodized" + pad) },
    };

    private static void AssertStoredTrimmed(string id)
    {
        Assert.That(DbHelper.Text(id, "Sku"), Is.EqualTo("TST-TRIM-1"));
        Assert.That(DbHelper.Text(id, "Name"), Is.EqualTo("Trim Name"));
        Assert.That(DbHelper.Text(id, "Material"), Is.EqualTo("Alloy 7075"));
        Assert.That(DbHelper.Text(id, "Category"), Is.EqualTo("Test"));
        Assert.That(DbHelper.Text(id, "VendorName"), Is.EqualTo("Vendor Co"));
        Assert.That(DbHelper.Text(id, "VendorContactPerson"), Is.EqualTo("R. Kumar"));
        Assert.That(DbHelper.Text(id, "VendorEmail"), Is.EqualTo("sales@titanmet.example"));
        Assert.That(DbHelper.Text(id, "VendorPhone"), Is.EqualTo("+91 99941 42288"));
        // a browser sends a line break inside a textarea as CR LF, so compare after normalising it
        Assert.That(DbHelper.Text(id, "Notes")!.Replace("\r\n", "\n"), Is.EqualTo("Line one\nLine two"));
        Assert.That(DbHelper.Specs(id), Is.EqualTo(new[] { ("Torque", "45 N-m"), ("Finish", "Anodized") }));
    }

    // ------------------------------------------------------------------ AUT-PD-28 browser

    [TestCase("     ", TestName = "AUT_PD_28_Create_with_spaces_around_every_field")]
    [TestCase("\t", TestName = "AUT_PD_28_Create_with_tabs_around_every_field")]
    [TestCase("\u00A0\u00A0", TestName = "AUT_PD_28_Create_with_non_breaking_spaces_around_every_field")]
    [Property("Covers", "TC-PD-055, PN-PD-37, PN-PD-40, TD-25")]
    public async Task AUT_PD_28_Create_stores_trimmed_values_and_the_screen_shows_no_padding(string pad)
    {
        var p = P;
        await p.GotoAsync();
        await p.OpenNewAsync();
        await p.FillAsync(Padded(pad));
        var result = await p.SubmitAsync();
        Assert.That(result.PostStatus, Is.EqualTo(302));
        AssertStoredTrimmed("P-011");

        await Expect(Page.GetByText("TST-TRIM-1 \u00B7 Test")).ToBeVisibleAsync();
        await Expect(p.DetailTitle).ToHaveTextAsync("Trim Name");
        await p.OpenEditAsync();
        await Expect(p.Sku).ToHaveValueAsync("TST-TRIM-1");
        await Expect(p.Name).ToHaveValueAsync("Trim Name");
        await Expect(p.VendorName).ToHaveValueAsync("Vendor Co");
    }

    [Test, Property("Covers", "TC-PD-056, PN-PD-40")]
    public async Task AUT_PD_28_Vendor_fields_with_only_spaces_are_saved_as_empty()
    {
        var p = P;
        await p.GotoAsync();
        await p.OpenNewAsync();
        var d = PartData.Minimal("TST-VENDOR-WS");
        d.VendorName = "   ";
        d.Contact = "   ";
        d.Phone = "   ";
        await p.FillAsync(d);
        Assert.That((await p.SubmitAsync()).PostStatus, Is.EqualTo(302));
        foreach (var col in new[] { "VendorName", "VendorContactPerson", "VendorPhone" })
            Assert.That(DbHelper.Text("P-011", col) ?? "", Is.Empty, col);
        await Expect(p.VendorEmptyMessage).ToBeVisibleAsync();
    }

    [Test, Property("Covers", "TC-PD-060")]
    public async Task AUT_PD_28_Edit_stores_trimmed_values_and_leaves_stock_and_status_alone()
    {
        var p = P;
        await p.GotoAsync("?selectedId=P-002");
        await p.OpenEditAsync();
        var d = Padded("     ");
        d.Sku = "     ACT-9021-CAL     ";
        await p.FillAsync(new PartData
        {
            Sku = d.Sku, Name = d.Name, Material = d.Material, Category = d.Category, VendorName = d.VendorName,
            Contact = d.Contact, Email = d.Email, Phone = d.Phone, Notes = d.Notes,
        });
        await p.SpecLabels.Nth(0).FillAsync("     Voltage     ");
        await p.SpecValues.Nth(0).FillAsync("     24 VDC     ");
        Assert.That((await p.SubmitAsync()).PostStatus, Is.EqualTo(302));

        Assert.That(DbHelper.Text("P-002", "Sku"), Is.EqualTo("ACT-9021-CAL"));
        Assert.That(DbHelper.Text("P-002", "Name"), Is.EqualTo("Trim Name"));
        Assert.That(DbHelper.Specs("P-002").First(), Is.EqualTo(("Voltage", "24 VDC")));
        Assert.That(DbHelper.Get("P-002"), Is.EqualTo((Stock: 6, Status: 1, Version: 2)));
    }

    [TestCase(50, TestName = "AUT_PD_28_SKU_of_50_letters_with_spaces_around_is_saved")]
    [TestCase(51, TestName = "AUT_PD_28_SKU_of_51_letters_with_spaces_around_is_refused")]
    [Property("Covers", "BVA-PD-21, BVA-PD-22")]
    public async Task AUT_PD_28_Length_limit_counts_the_trimmed_text(int letters)
    {
        var p = P;
        await p.GotoAsync();
        await p.OpenNewAsync();
        var d = PartData.Minimal();
        d.Sku = "     " + new string('a', letters) + "     ";
        await p.FillAsync(d);
        var result = await p.SubmitAsync();
        if (letters <= 50)
        {
            Assert.That(result.PostStatus, Is.EqualTo(302));
            Assert.That(DbHelper.Text("P-011", "Sku")!.Length, Is.EqualTo(50));
        }
        else
        {
            Assert.That(result.PostStatus, Is.EqualTo(200));
            await Expect(p.FormError).ToBeVisibleAsync();
            Assert.That(DbHelper.PartCount(), Is.EqualTo(10));
        }
    }

    // ------------------------------------------------------------------ AUT-PD-29 raw requests

    [Test, Property("Covers", "TC-PD-055, TC-PD-060, DT-PD-04")]
    public async Task AUT_PD_29_Raw_requests_with_CR_LF_tab_and_nbsp_padding_are_trimmed_on_create_and_update()
    {
        using var api = new ApiClient();
        var token = await api.TokenAsync("/Products");
        const string pad = " \t\r\n\u00A0";

        var create = await api.SavePartAsync(token, Padded(pad));
        Assert.That(create.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        AssertStoredTrimmed("P-011");
        Assert.That(DbHelper.Get("P-011"), Is.EqualTo((Stock: 0, Status: 2, Version: 1)));

        var update = Padded(pad);
        update.Sku = pad + "TST-TRIM-2" + pad;
        var res = await api.SavePartAsync(token, update, "P-002", "1");
        Assert.That(res.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        Assert.That(DbHelper.Text("P-002", "Sku"), Is.EqualTo("TST-TRIM-2"));
        Assert.That(DbHelper.Get("P-002"), Is.EqualTo((Stock: 6, Status: 1, Version: 2)));

        var blank = Padded(pad);
        blank.Sku = "\u00A0\u00A0";
        var refused = await api.SavePartAsync(token, blank);
        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await refused.Content.ReadAsStringAsync(), Does.Contain("Could not save the part"));
        Assert.That(DbHelper.PartCount(), Is.EqualTo(11));
    }
}

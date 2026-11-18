using MechSoft.Web.UiTests.Fixtures;
using MechSoft.Web.UiTests.Pages;
using NUnit.Framework;

namespace MechSoft.Web.UiTests.Products;

/// <summary>REQ-07: vendor email format (TD-16). The browser's own email check is switched off so the server rule is what is tested.</summary>
[TestFixture, Category("Regression"), Category("Req")]
public class EmailTests : UiTestBase
{
    private ProductsPage P => new(Page);

    [TestCase("sales@titanmet.example", TestName = "AUT_PD_09_Valid_plain_address")]
    [TestCase("first.last+tag@sub.domain.co.in", TestName = "AUT_PD_09_Valid_with_plus_and_subdomain")]
    [TestCase("a@b.co", TestName = "AUT_PD_09_Valid_shortest_shape")]
    [Property("Covers", "TC-PD-027, PN-PD-20..22, DT-PD-02")]
    public async Task AUT_PD_09_Valid_email_is_saved_and_shown_as_a_mail_link(string email)
    {
        var p = P;
        await p.GotoAsync();
        await p.OpenNewAsync();
        var d = PartData.Minimal("TST-EML");
        d.Email = email;
        await p.FillAsync(d);
        var result = await p.SubmitAsync();
        Assert.That(result.PostStatus, Is.EqualTo(302));
        Assert.That(DbHelper.Text("P-011", "VendorEmail"), Is.EqualTo(email));
        await Expect(p.VendorPanel.Locator("a[href^='mailto:']")).ToHaveAttributeAsync("href", "mailto:" + email);
    }

    [Test, Property("Covers", "TC-PD-028, DT-PD-02 (empty email is allowed)")]
    public async Task AUT_PD_09_Empty_email_is_allowed_and_shown_as_a_dash()
    {
        var p = P;
        await p.GotoAsync();
        await p.OpenNewAsync();
        var d = PartData.Minimal("TST-EML");
        d.VendorName = "Some Vendor";
        await p.FillAsync(d);
        var result = await p.SubmitAsync();
        Assert.That(result.PostStatus, Is.EqualTo(302));
        Assert.That(DbHelper.Text("P-011", "VendorEmail") ?? "", Is.Empty);
        Assert.That((await p.VendorPanel.Locator("dd").AllTextContentsAsync()).Select(t => t.Trim()).ToArray()[2], Is.EqualTo("\u2014"));
    }

    [TestCase("abc", TestName = "AUT_PD_10_No_at_sign")]
    [TestCase("a@", TestName = "AUT_PD_10_Missing_domain")]
    [TestCase("@b.com", TestName = "AUT_PD_10_Missing_local_part")]
    [TestCase("a b@c.com", TestName = "AUT_PD_10_Space_inside")]
    [TestCase("a@@b.com", TestName = "AUT_PD_10_Double_at")]
    [TestCase("a@b", TestName = "AUT_PD_10_Domain_without_a_dot")]
    [TestCase("Name <a@b.com>", TestName = "AUT_PD_10_Display_name_form")]
    [TestCase("<a@b.com>", TestName = "AUT_PD_10_Angle_brackets_only")]
    [TestCase("\"Name\" <a@b.com>", TestName = "AUT_PD_10_Quoted_display_name_form")]
    [TestCase("a@b.com, c@d.com", TestName = "AUT_PD_10_Two_addresses")]
    [Property("Covers", "TC-PD-029, TC-PD-030, PN-PD-23, EP-PD-12..21, DT-PD-02")]
    public async Task AUT_PD_10_Invalid_email_is_refused_on_create(string email)
    {
        var p = P;
        await p.GotoAsync();
        await p.OpenNewAsync();
        await p.DisableBrowserValidationAsync();
        var d = PartData.Minimal("TST-BAD");
        d.Email = email;
        await p.FillAsync(d);
        var result = await p.SubmitAsync();
        Assert.That(result.PostStatus, Is.EqualTo(200));
        await Expect(p.FormError).ToContainTextAsync("Enter a valid vendor email address.");
        Assert.That(DbHelper.PartCount(), Is.EqualTo(10));
    }

    [Test, Property("Covers", "TC-PD-031")]
    public async Task AUT_PD_10_Invalid_email_is_refused_on_edit_and_nothing_changes()
    {
        var p = P;
        await p.GotoAsync("?selectedId=P-001");
        await p.OpenEditAsync();
        await p.DisableBrowserValidationAsync();
        await p.Email.FillAsync("<a@b.com>");
        var result = await p.SubmitAsync();
        Assert.That(result.PostStatus, Is.EqualTo(200));
        await Expect(p.FormError).ToContainTextAsync("Enter a valid vendor email address.");
        Assert.That(DbHelper.Text("P-001", "VendorEmail") ?? "", Is.Empty);
        Assert.That(DbHelper.GetVersion("P-001"), Is.EqualTo(1));
    }
}

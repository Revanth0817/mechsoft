using System.Text.RegularExpressions;
using MechSoft.Tests.Shared;
using MechSoft.Web.UiTests.Fixtures;
using MechSoft.Web.UiTests.Pages;
using Microsoft.Playwright;
using NUnit.Framework;

namespace MechSoft.Web.UiTests.Products;

/// <summary>New Part and Edit modal: open and close, create, validation, specification rows, edit.</summary>
[TestFixture, Category("Regression")]
public class FormTests : UiTestBase
{
    private ProductsPage P => new(Page);

    // Banner wording comes from PartService: "{label} is required." and "{label} must be {max} characters or fewer."
    // The label spelling is matched case-insensitively and the older ASP.NET wording is accepted too.
    private static Regex Required(string labelPattern) =>
        new($@"(?is)Could not save the part:.*({labelPattern}).*(is required|field is required)");

    private static Regex TooLong(string labelPattern, int max) =>
        new($@"(?is)Could not save the part:.*({labelPattern}).*({max} characters or fewer|maximum length of {max})");

    // ------------------------------------------------------------------ AUT-PD-05 create

    [Test, Category("Smoke"), Category("Req"), Property("Covers", "TC-PD-019, TC-PD-020, PN-PD-01, CL-PD-15, CL-PD-22, CL-PD-25")]
    public async Task AUT_PD_05_New_Part_dialog_opens_empty_and_a_minimal_part_is_created()
    {
        var p = P;
        await p.GotoAsync();
        await Expect(p.Modal).ToBeHiddenAsync();
        await p.OpenNewAsync();

        await Expect(p.ModalTitle).ToHaveTextAsync("New Part");
        foreach (var field in new[] { p.Sku, p.Name, p.Material, p.Category, p.VendorName, p.Contact, p.Email, p.Phone, p.Notes })
            await Expect(field).ToHaveValueAsync("");
        await Expect(p.SpecRows).ToHaveCountAsync(2);
        await Expect(p.CancelButton).ToBeVisibleAsync();
        await Expect(p.SaveButton).ToBeVisibleAsync();
        await Expect(p.AddSpecButton).ToHaveTextAsync("+ Add spec");
        await Expect(p.Form).ToHaveAttributeAsync("action", new Regex("handler=Create"));
        await Expect(Page.Locator("#newPartModal label").Filter(new() { HasText = "Part Name" })).ToHaveCountAsync(1);

        await p.FillAsync(PartData.Minimal());
        var result = await p.SubmitAsync();
        Assert.That(result.PostStatus, Is.EqualTo(302));
        Assert.That(result.Url, Does.Match(@"(?i)/Products\?selectedId=P-011$"));

        Assert.That(await p.SkusAsync(), Has.Length.EqualTo(11));
        Assert.That((await p.SkusAsync()).Last(), Is.EqualTo("TST-MIN-1"));
        await Expect(p.SelectedRows).ToContainTextAsync("TST-MIN-1");
        await Expect(Page.GetByText("TST-MIN-1 \u00B7 Test")).ToBeVisibleAsync();
        await Expect(p.NoSpecs).ToBeVisibleAsync();
        Assert.That(DbHelper.Get("P-011"), Is.EqualTo((Stock: 0, Status: 2, Version: 1)));
    }

    [Test, Category("Req"), Property("Covers", "TC-PD-022")]
    public async Task AUT_PD_05_The_next_part_gets_the_next_P_number()
    {
        var p = P;
        await p.GotoAsync();
        await p.OpenNewAsync();
        await p.FillAsync(PartData.Minimal("TST-A"));
        await p.SubmitAsync();
        await p.OpenNewAsync();
        await p.FillAsync(PartData.Minimal("TST-B"));
        var result = await p.SubmitAsync();
        Assert.That(result.Url, Does.Match(@"(?i)selectedId=P-012$"));
        Assert.That(DbHelper.IdBySku("TST-B"), Is.EqualTo("P-012"));
    }

    [Test, Property("Covers", "TC-PD-021, PN-PD-04, EP-PD-31")]
    public async Task AUT_PD_05_A_full_part_is_saved_with_a_blank_spec_row_dropped()
    {
        var p = P;
        await p.GotoAsync();
        await p.OpenNewAsync();
        await p.FillAsync(new PartData
        {
            Sku = "TST-FULL-1", Name = "Full Part", Material = "Alloy 7075", Category = "Motion",
            VendorName = "Titanmet Alloys Pvt. Ltd.", Contact = "R. Kumar", Email = "sales@titanmet.example", Phone = "+91 99941 42288",
            Notes = "First line\nSecond line",
            Specs = new() { ("Torque", "45 N-m"), ("", ""), ("Weight", "0.18 kg"), ("Finish", "Anodized") },
        });
        var result = await p.SubmitAsync();
        Assert.That(result.PostStatus, Is.EqualTo(302));

        await Expect(Page.GetByText("TST-FULL-1 \u00B7 Motion")).ToBeVisibleAsync();
        await Expect(p.DetailTitle).ToHaveTextAsync("Full Part");
        await Expect(Page.GetByText("Alloy 7075", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(p.NotesBlock).ToContainTextAsync("First line Second line");
        Assert.That(await p.SpecsAsync(), Is.EqualTo(new[] { ("Torque", "45 N-m"), ("Weight", "0.18 kg"), ("Finish", "Anodized") }));
        Assert.That((await p.VendorPanel.Locator("dd").AllTextContentsAsync()).Select(t => t.Trim()).ToArray(),
            Is.EqualTo(new[] { "Titanmet Alloys Pvt. Ltd.", "R. Kumar", "sales@titanmet.example", "+91 99941 42288" }));
    }

    [Test, Property("Covers", "PN-PD-03, TD-19")]
    public async Task AUT_PD_05_Special_characters_in_the_name_are_shown_exactly()
    {
        const string name = "O'Brien \u00D8 12.5 mm 100% & more \U0001F600";
        var p = P;
        await p.GotoAsync();
        await p.OpenNewAsync();
        await p.FillAsync(new PartData { Sku = "TST-SPECIAL", Name = name, Material = "Steel", Category = "Test" });
        await p.SubmitAsync();
        await Expect(p.DetailTitle).ToHaveTextAsync(name);
        Assert.That(DbHelper.Text("P-011", "Name"), Is.EqualTo(name));
    }

    // ------------------------------------------------------------------ AUT-PD-06 validation

    [TestCase("Sku", "SKU|Sku", TestName = "AUT_PD_06_Empty_SKU_is_required")]
    [TestCase("Name", "Part Name|Name", TestName = "AUT_PD_06_Empty_name_is_required")]
    [TestCase("Material", "Material", TestName = "AUT_PD_06_Empty_material_is_required")]
    [TestCase("Category", "Category", TestName = "AUT_PD_06_Empty_category_is_required")]
    [Property("Covers", "TC-PD-023, PN-PD-09..12, CL-PD-18, CL-PD-21")]
    public async Task AUT_PD_06_Required_field_left_empty_is_refused(string field, string labelPattern)
    {
        var p = P;
        await p.GotoAsync();
        await p.OpenNewAsync();
        var data = PartData.Minimal("TST-REQ");
        switch (field)
        {
            case "Sku": data.Sku = ""; break;
            case "Name": data.Name = ""; break;
            case "Material": data.Material = ""; break;
            case "Category": data.Category = ""; break;
        }
        await p.FillAsync(data);
        var result = await p.SubmitAsync();
        Assert.That(result.PostStatus, Is.EqualTo(200));
        await Expect(p.FormError).ToBeVisibleAsync();
        Assert.That(await p.FormError.InnerTextAsync(), Does.Match(Required(labelPattern).ToString()));
        Assert.That(DbHelper.PartCount(), Is.EqualTo(10));
    }

    [TestCase(" ", TestName = "AUT_PD_06_Spaces_only_name_counts_as_empty")]
    [TestCase("\t", TestName = "AUT_PD_06_Tab_only_name_counts_as_empty")]
    [TestCase("\u00A0", TestName = "AUT_PD_06_Non_breaking_space_only_name_counts_as_empty")]
    [Property("Covers", "PN-PD-10, TD-18, CL-PD-18")]
    public async Task AUT_PD_06_Whitespace_only_required_field_counts_as_empty(string whitespace)
    {
        var p = P;
        await p.GotoAsync();
        await p.OpenNewAsync();
        var data = PartData.Minimal("TST-WS");
        data.Name = whitespace;
        await p.FillAsync(data);
        await p.SubmitAsync();
        await Expect(p.FormError).ToBeVisibleAsync();
        Assert.That(await p.FormError.InnerTextAsync(), Does.Match(Required("Part Name|Name").ToString()));
        Assert.That(DbHelper.PartCount(), Is.EqualTo(10));
    }

    // field, label regex, limit
    private static readonly (string Field, string Label, int Limit)[] Limits =
    {
        ("Sku", "SKU|Sku", 50), ("Name", "Part Name|Name", 200), ("Material", "Material", 100), ("Category", "Category", 100),
        ("VendorName", "Vendor", 200), ("Contact", "Contact", 100), ("Email", "Email", 200), ("Phone", "Phone|Contact number", 30),
        ("Notes", "Notes", 2000),
    };

    private static string Letters(int n) => new('a', n);

    /// <summary>Builds a valid part where <paramref name="field"/> has the given length (an email keeps a valid shape).</summary>
    private static PartData WithLength(string sku, string field, int length)
    {
        var d = PartData.Minimal(sku);
        switch (field)
        {
            case "Sku": d.Sku = Letters(length); break;
            case "Name": d.Name = Letters(length); break;
            case "Material": d.Material = Letters(length); break;
            case "Category": d.Category = Letters(length); break;
            case "VendorName": d.VendorName = Letters(length); break;
            case "Contact": d.Contact = Letters(length); break;
            case "Email": d.Email = Letters(length - "@b.co".Length) + "@b.co"; break;
            case "Phone": d.Phone = Letters(length); break;
            case "Notes": d.Notes = Letters(length); break;
        }
        return d;
    }

    public static IEnumerable<TestCaseData> OverLimitCases() =>
        Limits.Select(l => new TestCaseData(l.Field, l.Label, l.Limit).SetName($"AUT_PD_06_{l.Field}_with_{l.Limit + 1}_characters_is_refused"));

    [TestCaseSource(nameof(OverLimitCases)), Property("Covers", "PN-PD-13..19, BVA-PD-01..09 (limit + 1)")]
    public async Task AUT_PD_06_One_character_over_the_limit_is_refused(string field, string label, int limit)
    {
        var p = P;
        await p.GotoAsync();
        await p.OpenNewAsync();
        await p.DisableBrowserValidationAsync();
        await p.FillAsync(WithLength("TST-OVER", field, limit + 1));
        var result = await p.SubmitAsync();
        Assert.That(result.PostStatus, Is.EqualTo(200));
        await Expect(p.FormError).ToBeVisibleAsync();
        Assert.That(await p.FormError.InnerTextAsync(), Does.Match(TooLong(label, limit).ToString()));
        Assert.That(DbHelper.PartCount(), Is.EqualTo(10));
    }

    [TestCase(-1, TestName = "AUT_PD_06_Every_field_one_below_the_limit_is_saved")]
    [TestCase(0, TestName = "AUT_PD_06_Every_field_at_the_limit_is_saved")]
    [Property("Covers", "PN-PD-02, PN-PD-06, BVA-PD-01..09 (limit - 1 and limit)")]
    public async Task AUT_PD_06_Fields_at_or_just_below_the_limit_are_saved(int offset)
    {
        var d = PartData.Minimal();
        foreach (var (field, _, limit) in Limits)
        {
            var one = WithLength("x", field, limit + offset);
            switch (field)
            {
                case "Sku": d.Sku = one.Sku; break;
                case "Name": d.Name = one.Name; break;
                case "Material": d.Material = one.Material; break;
                case "Category": d.Category = one.Category; break;
                case "VendorName": d.VendorName = one.VendorName; break;
                case "Contact": d.Contact = one.Contact; break;
                case "Email": d.Email = one.Email; break;
                case "Phone": d.Phone = one.Phone; break;
                case "Notes": d.Notes = one.Notes; break;
            }
        }
        var p = P;
        await p.GotoAsync();
        await p.OpenNewAsync();
        await p.FillAsync(d);
        var result = await p.SubmitAsync();
        Assert.That(result.PostStatus, Is.EqualTo(302));
        Assert.That(DbHelper.PartCount(), Is.EqualTo(11));
        Assert.That(DbHelper.Text("P-011", "Sku")!.Length, Is.EqualTo(50 + offset));
        Assert.That(DbHelper.Text("P-011", "Notes")!.Length, Is.EqualTo(2000 + offset));
        Assert.That(DbHelper.Text("P-011", "VendorEmail")!.Length, Is.EqualTo(200 + offset));
    }

    [Test, Property("Covers", "PN-PD-05, BVA-PD-10, BVA-PD-11")]
    public async Task AUT_PD_06_Spec_label_of_100_and_value_of_200_is_saved()
    {
        var p = P;
        await p.GotoAsync();
        await p.OpenNewAsync();
        var d = PartData.Minimal();
        d.Specs.Add((Letters(100), Letters(200)));
        await p.FillAsync(d);
        var result = await p.SubmitAsync();
        Assert.That(result.PostStatus, Is.EqualTo(302));
        Assert.That(DbHelper.Specs("P-011").Single(), Is.EqualTo((Letters(100), Letters(200))));
    }

    [TestCase(101, 200, TestName = "AUT_PD_06_Spec_label_of_101_characters_gets_a_validation_message")]
    [TestCase(100, 201, TestName = "AUT_PD_06_Spec_value_of_201_characters_gets_a_validation_message")]
    [Category("KnownGap"), Property("Defect", "DEF-12"), Property("Covers", "PN-PD-26, PN-PD-27, BVA-PD-12, BVA-PD-13")]
    public async Task AUT_PD_06_Over_length_specification_text_is_refused_with_a_message(int labelLength, int valueLength)
    {
        var p = P;
        await p.GotoAsync();
        await p.OpenNewAsync();
        var d = PartData.Minimal();
        d.Specs.Add((Letters(labelLength), Letters(valueLength)));
        await p.FillAsync(d);
        await p.SubmitAsync();
        await Expect(p.FormError).ToBeVisibleAsync();
        Assert.That(DbHelper.PartCount(), Is.EqualTo(10));
    }

    // ------------------------------------------------------------------ AUT-PD-07 cancel, close, failure

    [Test, Property("Covers", "TC-PD-025, CL-PD-17")]
    public async Task AUT_PD_07_Cancel_and_the_X_button_close_the_dialog_without_saving()
    {
        var p = P;
        await p.GotoAsync();
        await p.OpenNewAsync();
        await p.Sku.FillAsync("TYPED-1");
        await p.CancelButton.ClickAsync();
        await Expect(p.Modal).ToBeHiddenAsync();

        await p.OpenNewAsync();
        await Expect(p.Sku).ToHaveValueAsync("");
        await p.Sku.FillAsync("TYPED-2");
        await p.CloseButton.ClickAsync();
        await Expect(p.Modal).ToBeHiddenAsync();
        await p.OpenNewAsync();
        await Expect(p.Sku).ToHaveValueAsync("");
        Assert.That(DbHelper.PartCount(), Is.EqualTo(10));
    }

    [Test, Property("Covers", "TC-PD-026, OBS-04")]
    public async Task AUT_PD_07_After_a_failed_save_the_dialog_is_closed_and_the_banner_is_on_top()
    {
        var p = P;
        await p.GotoAsync();
        await p.OpenNewAsync();
        var d = PartData.Minimal();
        d.Sku = "";
        await p.FillAsync(d);
        await p.SubmitAsync();
        await Expect(p.Modal).ToBeHiddenAsync();
        await Expect(p.FormError).ToBeVisibleAsync();
    }

    [Test, Category("KnownGap"), Property("Defect", "DEF-06"), Property("Covers", "TC-PD-045")]
    public async Task AUT_PD_08_A_second_part_with_an_existing_SKU_is_refused()
    {
        var p = P;
        await p.GotoAsync();
        await p.OpenNewAsync();
        await p.FillAsync(PartData.Minimal("TRL-4402-TI"));
        await p.SubmitAsync();
        Assert.That(DbHelper.PartCount(), Is.EqualTo(10), "duplicate SKU must not be saved (decision pending: DEF-06)");
    }

    // ------------------------------------------------------------------ AUT-PD-14 edit opens prefilled and saves

    [Test, Category("Smoke"), Category("Req"), Property("Covers", "TC-PD-036, CL-PD-16, CL-PD-34")]
    public async Task AUT_PD_14_Edit_opens_prefilled_and_posts_to_Update_with_id_and_version_in_the_URL()
    {
        var p = P;
        await p.GotoAsync("?selectedId=P-005");
        await p.OpenEditAsync();
        await Expect(p.ModalTitle).ToHaveTextAsync("Edit SRV-2274-HD");
        await Expect(p.Sku).ToHaveValueAsync("SRV-2274-HD");
        await Expect(p.Name).ToHaveValueAsync("Heavy-Duty Servo Motor");
        await Expect(p.Material).ToHaveValueAsync("Cast Iron / Copper Wound");
        await Expect(p.Category).ToHaveValueAsync("Drive");
        foreach (var f in new[] { p.VendorName, p.Contact, p.Email, p.Phone, p.Notes })
            await Expect(f).ToHaveValueAsync("");

        await Expect(p.SpecLabels).ToHaveCountAsync(4);
        var labels = (await Task.WhenAll(Enumerable.Range(0, 4).Select(i => p.SpecLabels.Nth(i).InputValueAsync()))).ToArray();
        var values = (await Task.WhenAll(Enumerable.Range(0, 4).Select(i => p.SpecValues.Nth(i).InputValueAsync()))).ToArray();
        Assert.That(labels, Is.EqualTo(new[] { "Voltage", "Torque", "RPM", "Frame" }));
        Assert.That(values[0], Is.EqualTo("480 VAC"));
        Assert.That(values[1], Does.Match(@"^12\.8 N.m$"));
        Assert.That(values[2], Is.EqualTo("3000"));
        Assert.That(values[3], Is.EqualTo("NEMA 34"));

        var action = await p.Form.GetAttributeAsync("action");
        Assert.That(action, Does.Contain("handler=Update"));
        Assert.That(action, Does.Contain("id=P-005"));
        Assert.That(action, Does.Contain("version=1"));
    }

    [Test, Category("Smoke"), Category("Req"), Property("Covers", "TC-PD-035, CL-PD-23")]
    public async Task AUT_PD_14_Editing_the_name_never_changes_stock_or_status()
    {
        var p = P;
        foreach (var (id, name, stock, status) in new[]
                 { ("P-002", "Calibrated Linear Actuator Rev B", 6, 1), ("P-004", "Hydraulic Cylinder Assembly Rev B", 0, 2) })
        {
            await p.GotoAsync($"?selectedId={id}");
            await p.OpenEditAsync();
            await p.Name.FillAsync(name);
            var result = await p.SubmitAsync();
            Assert.That(result.PostStatus, Is.EqualTo(302), id);
            Assert.That(DbHelper.Get(id), Is.EqualTo((Stock: stock, Status: status, Version: 2)), id);
            await Expect(p.DetailTitle).ToHaveTextAsync(name);
        }
    }

    [Test, Category("Req"), Property("Covers", "TC-PD-037")]
    public async Task AUT_PD_14_Edit_saves_new_values_and_keeps_the_photo_and_stock()
    {
        DbHelper.SetPhoto("P-001", FileFactory.Jpeg(3), "image/jpeg");
        var photoBefore = DbHelper.Photo("P-001");
        var p = P;
        await p.GotoAsync("?selectedId=P-001");
        await p.OpenEditAsync();
        await p.Name.FillAsync("Titanium Rocker Lever Rev B");
        await p.VendorName.FillAsync("Titanmet Alloys Pvt. Ltd.");
        await p.Email.FillAsync("sales@titanmet.example");
        await p.Notes.FillAsync("Updated notes");
        var result = await p.SubmitAsync();
        Assert.That(result.PostStatus, Is.EqualTo(302));

        await Expect(p.DetailTitle).ToHaveTextAsync("Titanium Rocker Lever Rev B");
        await Expect(p.NotesBlock).ToContainTextAsync("Updated notes");
        await Expect(p.SelectedRows).ToContainTextAsync("TRL-4402-TI");
        await p.WaitForImageLoadedAsync("main div.h-20.w-20 img");
        Assert.That(DbHelper.Photo("P-001"), Is.EqualTo(photoBefore));
        Assert.That(DbHelper.Get("P-001"), Is.EqualTo((Stock: 128, Status: 0, Version: 2)));
    }

    // ------------------------------------------------------------------ AUT-PD-15 / 16 / 17 specification rows

    [Test, Property("Covers", "TC-PD-038, CL-PD-24")]
    public async Task AUT_PD_15_Add_then_remove_the_last_spec_row_leaves_the_originals_and_keeping_it_adds_it_last()
    {
        var p = P;
        // first run: add Hardness, remove it again
        await p.GotoAsync("?selectedId=P-001");
        await p.OpenEditAsync();
        await p.AddSpecButton.ClickAsync();
        await Expect(p.SpecRows).ToHaveCountAsync(5);
        await p.SpecLabels.Nth(4).FillAsync("Hardness");
        await p.SpecValues.Nth(4).FillAsync("38 HRC");
        await p.RemoveSpecButton(4).ClickAsync();
        await Expect(p.SpecRows).ToHaveCountAsync(4);
        await p.SubmitAsync();
        Assert.That(DbHelper.Specs("P-001").Select(s => s.Label), Is.EqualTo(new[] { "Torque", "Weight", "Bore Dia.", "Finish" }));

        // second run: add Hardness and keep it
        await p.GotoAsync("?selectedId=P-001");
        await p.OpenEditAsync();
        await p.AddSpecButton.ClickAsync();
        await p.SpecLabels.Nth(4).FillAsync("Hardness");
        await p.SpecValues.Nth(4).FillAsync("38 HRC");
        await p.SubmitAsync();
        Assert.That(DbHelper.Specs("P-001").Last(), Is.EqualTo(("Hardness", "38 HRC")));
        Assert.That((await p.SpecsAsync()).Last(), Is.EqualTo(("Hardness", "38 HRC")));
    }

    [Test, Property("Covers", "TC-PD-039")]
    public async Task AUT_PD_15_Blank_label_rows_are_dropped_and_label_and_value_are_trimmed()
    {
        var p = P;
        await p.GotoAsync("?selectedId=P-001");
        await p.OpenEditAsync();
        await p.AddSpecButton.ClickAsync();
        await p.AddSpecButton.ClickAsync();
        await p.SpecLabels.Nth(4).FillAsync("");
        await p.SpecValues.Nth(4).FillAsync("x");
        await p.SpecLabels.Nth(5).FillAsync(" Material grade ");
        await p.SpecValues.Nth(5).FillAsync(" Gr5 ");
        await p.SubmitAsync();
        var specs = DbHelper.Specs("P-001");
        Assert.That(specs, Has.Count.EqualTo(5));
        Assert.That(specs.Last(), Is.EqualTo(("Material grade", "Gr5")));
        Assert.That(specs.Select(s => s.Value), Does.Not.Contain("x"));
    }

    [Test, Category("KnownGap"), Property("Defect", "DEF-04"), Property("Covers", "TC-PD-040")]
    public async Task AUT_PD_16_Removing_a_middle_spec_row_keeps_all_the_other_rows()
    {
        var p = P;
        await p.GotoAsync("?selectedId=P-001");
        await p.OpenEditAsync();
        await p.RemoveSpecButton(1).ClickAsync();          // Weight
        await p.SubmitAsync();
        Assert.That(DbHelper.Specs("P-001").Select(s => s.Label), Is.EqualTo(new[] { "Torque", "Bore Dia.", "Finish" }));
    }

    [Test, Category("KnownGap"), Property("Defect", "DEF-05"), Property("Covers", "TC-PD-041")]
    public async Task AUT_PD_17_Quotes_and_markup_in_specs_are_shown_as_text_and_run_nothing()
    {
        var dialogs = new List<string>();
        Page.Dialog += async (_, dialog) => { dialogs.Add(dialog.Message); await dialog.DismissAsync(); };
        const string label = "He said \"hi\"";
        const string value = "\"><img src=x onerror=alert(1)>";
        const string notes = "</script><b>x</b>";

        var p = P;
        await p.GotoAsync();
        await p.OpenNewAsync();
        var d = PartData.Minimal("TST-XSS");
        d.Notes = notes;
        d.Specs.Add((label, value));
        await p.FillAsync(d);
        await p.SubmitAsync();

        await Expect(p.SpecCards).ToHaveCountAsync(1);
        Assert.That(await p.SpecsAsync(), Is.EqualTo(new[] { (label, value) }));
        await Expect(p.NotesBlock).ToContainTextAsync(notes);

        await p.OpenEditAsync();
        Assert.That(await p.SpecLabels.First.InputValueAsync(), Is.EqualTo(label));
        Assert.That(await p.SpecValues.First.InputValueAsync(), Is.EqualTo(value));
        Assert.That(dialogs, Is.Empty, "no script may run");
    }
}

using System.Text.RegularExpressions;
using MechSoft.Infrastructure.Tests.Support;
using MechSoft.Tests.Shared;
using Microsoft.EntityFrameworkCore;

namespace MechSoft.Infrastructure.Tests;

/// <summary>Business rules of PartService against a real SQL Server database (no mocks): REQ-02, 04, 05, 06, 07.</summary>
[TestFixture, Category("Service")]
public class PartServiceTests : ServiceTestBase
{
    // ------------------------------------------------------------------ AUT-SVC-01 read

    [Test]
    public async Task AUT_SVC_01_GetAll_returns_the_baseline_in_id_order_with_the_right_fields()
    {
        var all = await Svc.GetAllAsync();
        Assert.That(all.Select(p => p.Id), Is.EqualTo(SeedData.AllIds));
        foreach (var (item, seed) in all.Zip(SeedData.Parts))
        {
            Assert.That(item.Sku, Is.EqualTo(seed.Sku));
            Assert.That(item.Name, Is.EqualTo(seed.Name));
            Assert.That(item.Material, Is.EqualTo(seed.Material));
            Assert.That(item.Category, Is.EqualTo(seed.Category));
            Assert.That(item.Stock, Is.EqualTo(seed.Stock));
            Assert.That((int)item.Status, Is.EqualTo(seed.Status));
            Assert.That(item.Version, Is.EqualTo(1));
            Assert.That(item.HasPhoto, Is.False);
        }
    }

    [Test]
    public async Task AUT_SVC_01_GetAll_reports_HasPhoto_for_a_part_with_a_photo()
    {
        BaselineDb.SetPhoto(Cs, "P-001", FileFactoryBytes(), "image/jpeg");
        var all = await Svc.GetAllAsync();
        Assert.That(all.Single(p => p.HasPhoto).Id, Is.EqualTo("P-001"));
    }

    [Test]
    public async Task AUT_SVC_01_GetById_returns_the_details_with_specs_in_SortOrder()
    {
        BaselineDb.InsertPart(Cs, "P-020", "TST-ORDER", "Order Part");
        BaselineDb.AddSpec(Cs, "P-020", "Third", "3", 2);
        BaselineDb.AddSpec(Cs, "P-020", "First", "1", 0);
        BaselineDb.AddSpec(Cs, "P-020", "Second", "2", 1);
        BaselineDb.SetVendor(Cs, "P-020", "Vendor Co", "R. Kumar", "sales@titanmet.example", "+91 99941 42288");

        var d = await Svc.GetByIdAsync("P-020");
        Assert.That(d, Is.Not.Null);
        Assert.That(d!.Specs.Select(s => s.Label), Is.EqualTo(new[] { "First", "Second", "Third" }));
        Assert.That(d.VendorName, Is.EqualTo("Vendor Co"));
        Assert.That(d.VendorContactPerson, Is.EqualTo("R. Kumar"));
        Assert.That(d.VendorEmail, Is.EqualTo("sales@titanmet.example"));
        Assert.That(d.VendorPhone, Is.EqualTo("+91 99941 42288"));
        Assert.That(d.Version, Is.EqualTo(1));
        Assert.That(await Svc.GetByIdAsync("P-999"), Is.Null);
    }

    // ------------------------------------------------------------------ AUT-SVC-02 search (REQ-06)

    public static IEnumerable<TestCaseData> BaselineSearch() =>
        SearchCases.Baseline.Select(c => new TestCaseData(c).SetName("AUT_SVC_02_Search_" + c.Label));

    public static IEnumerable<TestCaseData> LiteralSearch() =>
        SearchCases.Literal.Select(c => new TestCaseData(c).SetName("AUT_SVC_02_Literal_" + c.Label));

    [TestCaseSource(nameof(BaselineSearch))]
    public async Task AUT_SVC_02_Search_on_baseline(SearchCase c)
    {
        var result = await Svc.GetAllAsync(c.Term);
        Assert.That(result.Select(p => p.Id), Is.EqualTo(c.Ids ?? SeedData.AllIds));
    }

    [TestCaseSource(nameof(LiteralSearch))]
    public async Task AUT_SVC_02_Special_characters_are_literal_with_TD24(SearchCase c)
    {
        BaselineDb.AddLiteralCharacterParts(Cs);
        var result = await Svc.GetAllAsync(c.Term);
        Assert.That(result.Select(p => p.Id), Is.EqualTo(c.Ids));
    }

    [Test]
    public async Task AUT_SVC_02_Null_search_returns_everything_and_vendor_name_is_searched()
    {
        Assert.That((await Svc.GetAllAsync(null)).Count, Is.EqualTo(10));
        BaselineDb.SetVendor(Cs, "P-003", "Bearings Unlimited", "", "", "");
        Assert.That((await Svc.GetAllAsync("unlimited")).Select(p => p.Id), Is.EqualTo(new[] { "P-003" }));
    }

    // ------------------------------------------------------------------ AUT-SVC-03/04 create (REQ-04, REQ-07)

    [Test]
    public async Task AUT_SVC_03_Create_assigns_id_stock_status_and_version_itself()
    {
        var result = await Svc.CreateAsync(Dtos.Save(sku: "TST-MIN-1", name: "Minimal Part"));
        Assert.That(Dtos.Outcome(result), Is.EqualTo("Success"));
        Assert.That(Dtos.CreatedId(result), Is.EqualTo("P-011"));
        Assert.That(BaselineDb.Get(Cs, "P-011"), Is.EqualTo((Stock: 0, Status: 2, Version: 1)));
        Assert.That(BaselineDb.Count(Cs), Is.EqualTo(11));
    }

    [Test]
    public async Task AUT_SVC_03_Create_saves_vendor_notes_and_drops_blank_label_specs_with_contiguous_order()
    {
        var specs = new[] { ("Torque", "45 N-m"), ("", "ignored"), ("  ", "ignored too"), ("Weight", "0.18 kg") };
        var result = await Svc.CreateAsync(Dtos.Save(
            sku: "TST-FULL", notes: "Line one\nLine two", specs: specs,
            vendorName: "Vendor Co", contact: "R. Kumar", email: "sales@titanmet.example", phone: "+91 99941 42288"));
        Assert.That(Dtos.Outcome(result), Is.EqualTo("Success"));
        Assert.That(BaselineDb.Specs(Cs, "P-011"), Is.EqualTo(new[] { ("Torque", "45 N-m"), ("Weight", "0.18 kg") }));
        Assert.That(BaselineDb.Text(Cs, "P-011", "Notes"), Is.EqualTo("Line one\nLine two"));
        Assert.That(BaselineDb.Text(Cs, "P-011", "VendorName"), Is.EqualTo("Vendor Co"));
        Assert.That(BaselineDb.Text(Cs, "P-011", "VendorContactPerson"), Is.EqualTo("R. Kumar"));
        Assert.That(BaselineDb.Text(Cs, "P-011", "VendorPhone"), Is.EqualTo("+91 99941 42288"));
    }

    [Test]
    public async Task AUT_SVC_04_Create_trims_every_text_field_and_every_spec_label_and_value()
    {
        const string pad = " \t\r\n\u00A0";
        var result = await Svc.CreateAsync(Dtos.Save(
            sku: pad + "TST-TRIM" + pad, name: pad + "Trim Name" + pad, material: pad + "Alloy" + pad, category: pad + "Test" + pad,
            notes: pad + "Note" + pad, specs: new[] { (pad + "Torque" + pad, pad + "45 N-m" + pad) },
            vendorName: pad + "Vendor Co" + pad, contact: pad + "R. Kumar" + pad, email: pad + "a@b.co" + pad, phone: pad + "123" + pad));
        Assert.That(Dtos.Outcome(result), Is.EqualTo("Success"));
        foreach (var (col, expected) in new[]
                 {
                     ("Sku", "TST-TRIM"), ("Name", "Trim Name"), ("Material", "Alloy"), ("Category", "Test"), ("Notes", "Note"),
                     ("VendorName", "Vendor Co"), ("VendorContactPerson", "R. Kumar"), ("VendorEmail", "a@b.co"), ("VendorPhone", "123"),
                 })
            Assert.That(BaselineDb.Text(Cs, "P-011", col), Is.EqualTo(expected), col);
        Assert.That(BaselineDb.Specs(Cs, "P-011"), Is.EqualTo(new[] { ("Torque", "45 N-m") }));
    }

    // ------------------------------------------------------------------ AUT-SVC-05 validation

    private static Regex RequiredFor(string label) => new($@"(?i)({label}).*(is required|field is required)");
    private static Regex TooLongFor(string label, int max) => new($@"(?i)({label}).*({max} characters or fewer|maximum length of {max})");

    [TestCase("sku", "SKU|Sku", TestName = "AUT_SVC_05_Empty_SKU")]
    [TestCase("name", "Name", TestName = "AUT_SVC_05_Empty_name")]
    [TestCase("material", "Material", TestName = "AUT_SVC_05_Empty_material")]
    [TestCase("category", "Category", TestName = "AUT_SVC_05_Empty_category")]
    public async Task AUT_SVC_05_Required_field_empty_or_whitespace_is_refused(string field, string label)
    {
        foreach (var blank in new[] { "", " ", "\t", "\u00A0", " \r\n " })
        {
            var dto = field switch
            {
                "sku" => Dtos.Save(sku: blank),
                "name" => Dtos.Save(name: blank),
                "material" => Dtos.Save(material: blank),
                _ => Dtos.Save(category: blank),
            };
            var result = await Svc.CreateAsync(dto);
            Assert.That(Dtos.Outcome(result), Is.Not.EqualTo("Success"), $"blank '{blank}'");
            Assert.That(result.Errors.Select(e => e.Message), Has.Some.Matches<string>(m => RequiredFor(label).IsMatch(m)), $"blank '{blank}'");
        }
        Assert.That(BaselineDb.Count(Cs), Is.EqualTo(10));
    }

    private static readonly (string Field, string Label, int Max)[] Limits =
    {
        ("sku", "SKU|Sku", 50), ("name", "Name", 200), ("material", "Material", 100), ("category", "Category", 100),
        ("vendorName", "Vendor", 200), ("contact", "Contact", 100), ("email", "Email", 200), ("phone", "Phone|Contact number", 30),
        ("notes", "Notes", 2000),
    };

    private static PartSaveDto WithLength(string field, int length) => field switch
    {
        "sku" => Dtos.Save(sku: new string('a', length)),
        "name" => Dtos.Save(name: new string('a', length)),
        "material" => Dtos.Save(material: new string('a', length)),
        "category" => Dtos.Save(category: new string('a', length)),
        "vendorName" => Dtos.Save(vendorName: new string('a', length)),
        "contact" => Dtos.Save(contact: new string('a', length)),
        "email" => Dtos.Save(email: new string('a', length - 5) + "@b.co"),
        "phone" => Dtos.Save(phone: new string('a', length)),
        _ => Dtos.Save(notes: new string('a', length)),
    };

    public static IEnumerable<TestCaseData> LimitCases() =>
        Limits.Select(l => new TestCaseData(l.Field, l.Label, l.Max).SetName("AUT_SVC_05_Length_limit_of_" + l.Field));

    [TestCaseSource(nameof(LimitCases))]
    public async Task AUT_SVC_05_Length_limit_limit_minus_one_and_limit_pass_and_limit_plus_one_fails(string field, string label, int max)
    {
        foreach (var ok in new[] { max - 1, max })
        {
            var good = await Svc.CreateAsync(WithLength(field, ok));
            Assert.That(Dtos.Outcome(good), Is.EqualTo("Success"), $"{field} length {ok}");
        }
        var countBefore = BaselineDb.Count(Cs);
        var bad = await Svc.CreateAsync(WithLength(field, max + 1));
        Assert.That(Dtos.Outcome(bad), Is.Not.EqualTo("Success"), $"{field} length {max + 1}");
        Assert.That(bad.Errors.Select(e => e.Message), Has.Some.Matches<string>(m => TooLongFor(label, max).IsMatch(m)));
        Assert.That(BaselineDb.Count(Cs), Is.EqualTo(countBefore));
    }

    [Test]
    public async Task AUT_SVC_05_Length_is_measured_after_trimming()
    {
        var result = await Svc.CreateAsync(Dtos.Save(sku: "     " + new string('a', 50) + "     "));
        Assert.That(Dtos.Outcome(result), Is.EqualTo("Success"));
        Assert.That(BaselineDb.Text(Cs, "P-011", "Sku")!.Length, Is.EqualTo(50));
    }

    // ------------------------------------------------------------------ AUT-SVC-06 email (REQ-07, DT-PD-02)

    [TestCase("sales@titanmet.example")]
    [TestCase("first.last+tag@sub.domain.co.in")]
    [TestCase("a@b.co")]
    [TestCase("")]
    [TestCase("   ")]
    public async Task AUT_SVC_06_Valid_or_empty_email_is_accepted(string email)
    {
        var result = await Svc.CreateAsync(Dtos.Save(email: email));
        Assert.That(Dtos.Outcome(result), Is.EqualTo("Success"));
    }

    [TestCase("abc")]
    [TestCase("a@")]
    [TestCase("@b.com")]
    [TestCase("a b@c.com")]
    [TestCase("a@@b.com")]
    [TestCase("a@b")]
    [TestCase("Name <a@b.com>")]
    [TestCase("<a@b.com>")]
    [TestCase("\"Name\" <a@b.com>")]
    [TestCase("a@b.com, c@d.com")]
    public async Task AUT_SVC_06_Invalid_email_is_refused_with_the_standard_message(string email)
    {
        var result = await Svc.CreateAsync(Dtos.Save(email: email));
        Assert.That(Dtos.Outcome(result), Is.Not.EqualTo("Success"));
        Assert.That(result.Errors.Select(e => e.Message), Does.Contain("Enter a valid vendor email address."));
        Assert.That(BaselineDb.Count(Cs), Is.EqualTo(10));
    }

    // ------------------------------------------------------------------ AUT-SVC-07 update (REQ-04, REQ-05)

    [Test]
    public async Task AUT_SVC_07_Update_changes_only_the_editable_fields_and_bumps_the_version()
    {
        BaselineDb.SetPhoto(Cs, "P-002", FileFactoryBytes(), "image/jpeg");
        var result = await Svc.UpdateAsync("P-002", 1, Dtos.Save(sku: "ACT-9021-CAL", name: "Renamed", specs: new[] { ("Voltage", "12 VDC") }));
        Assert.That(Dtos.Outcome(result), Is.EqualTo("Success"));
        Assert.That(BaselineDb.Get(Cs, "P-002"), Is.EqualTo((Stock: 6, Status: 1, Version: 2)));
        Assert.That(BaselineDb.Text(Cs, "P-002", "Name"), Is.EqualTo("Renamed"));
        Assert.That(BaselineDb.Photo(Cs, "P-002"), Is.Not.Null, "the photo is untouched by an update");
        Assert.That(BaselineDb.Specs(Cs, "P-002"), Is.EqualTo(new[] { ("Voltage", "12 VDC") }));
        Assert.That(BaselineDb.Get(Cs, "P-001").Version, Is.EqualTo(1), "other parts are untouched");
    }

    [TestCase(0)]
    [TestCase(2)]
    [TestCase(5)]
    public async Task AUT_SVC_07_Update_with_a_wrong_version_is_a_conflict_and_changes_nothing(int version)
    {
        var result = await Svc.UpdateAsync("P-002", version, Dtos.Save(name: "Should not be saved"));
        Assert.That(Dtos.Outcome(result), Is.EqualTo("Conflict"));
        Assert.That(BaselineDb.Get(Cs, "P-002"), Is.EqualTo((Stock: 6, Status: 1, Version: 1)));
        Assert.That(BaselineDb.Text(Cs, "P-002", "Name"), Is.EqualTo("Calibrated Linear Actuator"));
        Assert.That(BaselineDb.Specs(Cs, "P-002"), Has.Count.EqualTo(4));
    }

    [Test]
    public async Task AUT_SVC_07_Update_of_an_unknown_part_is_NotFound_and_creates_nothing()
    {
        var result = await Svc.UpdateAsync("P-999", 1, Dtos.Save());
        Assert.That(Dtos.Outcome(result), Is.EqualTo("NotFound"));
        Assert.That(BaselineDb.Exists(Cs, "P-999"), Is.False);
        Assert.That(BaselineDb.Count(Cs), Is.EqualTo(10));
    }

    [Test]
    public async Task AUT_SVC_07_Invalid_update_changes_nothing_and_keeps_the_version()
    {
        var result = await Svc.UpdateAsync("P-001", 1, Dtos.Save(email: "not an email"));
        Assert.That(Dtos.Outcome(result), Is.Not.EqualTo("Success"));
        Assert.That(BaselineDb.Get(Cs, "P-001").Version, Is.EqualTo(1));
        Assert.That(BaselineDb.Text(Cs, "P-001", "Name"), Is.EqualTo("Titanium Rocker Lever"));
    }

    // ------------------------------------------------------------------ AUT-SVC-08 stock update (REQ-02)

    [Test]
    public async Task AUT_SVC_08_UpdateStock_succeeds_and_returns_the_new_values()
    {
        var r = await Svc.UpdateStockAsync("P-001", 1, 5, StockStatus.LowStock);
        Assert.That(Dtos.Outcome(r), Is.EqualTo("Success"));
        Assert.That((r.Stock, r.Status, r.Version), Is.EqualTo((5, StockStatus.LowStock, 2)));
        Assert.That(BaselineDb.Get(Cs, "P-001"), Is.EqualTo((Stock: 5, Status: 1, Version: 2)));
    }

    [Test]
    public async Task AUT_SVC_08_UpdateStock_with_a_stale_version_is_a_conflict_that_returns_the_current_values()
    {
        await Svc.UpdateStockAsync("P-001", 1, 10, StockStatus.LowStock);
        var r = await Svc.UpdateStockAsync("P-001", 1, 20, StockStatus.InStock);
        Assert.That(Dtos.Outcome(r), Is.EqualTo("Conflict"));
        Assert.That((r.Stock, r.Status, r.Version), Is.EqualTo((10, StockStatus.LowStock, 2)));
        Assert.That(BaselineDb.Get(Cs, "P-001"), Is.EqualTo((Stock: 10, Status: 1, Version: 2)));
    }

    [Test]
    public async Task AUT_SVC_08_UpdateStock_of_an_unknown_part_is_NotFound()
    {
        var r = await Svc.UpdateStockAsync("P-999", 1, 5, StockStatus.InStock);
        Assert.That(Dtos.Outcome(r), Is.EqualTo("NotFound"));
    }

    [Test]
    public async Task AUT_SVC_08_Stock_update_and_part_edit_conflict_with_each_other_in_both_directions()
    {
        // an edit after the stock changed
        await Svc.UpdateStockAsync("P-002", 1, 25, StockStatus.LowStock);
        var stale = await Svc.UpdateAsync("P-002", 1, Dtos.Save(name: "Stale edit"));
        Assert.That(Dtos.Outcome(stale), Is.EqualTo("Conflict"));

        // a stock change after the part was edited
        await Svc.UpdateAsync("P-003", 1, Dtos.Save(sku: "BRG-1188-SS", name: "Edited"));
        var staleStock = await Svc.UpdateStockAsync("P-003", 1, 300, StockStatus.InStock);
        Assert.That(Dtos.Outcome(staleStock), Is.EqualTo("Conflict"));
        Assert.That(BaselineDb.Get(Cs, "P-003").Stock, Is.EqualTo(342));
    }

    [Test]
    public async Task AUT_SVC_08_Two_parallel_updates_with_the_same_version_give_one_success_and_one_conflict()
    {
        await using var ctx1 = TestDatabase.NewContext();
        await using var ctx2 = TestDatabase.NewContext();
        var s1 = new PartService(ctx1);
        var s2 = new PartService(ctx2);

        var results = await Task.WhenAll(
            Task.Run(() => s1.UpdateStockAsync("P-001", 1, 10, StockStatus.LowStock)),
            Task.Run(() => s2.UpdateStockAsync("P-001", 1, 20, StockStatus.InStock)));

        Assert.That(results.Select(r => Dtos.Outcome(r)).OrderBy(x => x), Is.EqualTo(new[] { "Conflict", "Success" }));
        Assert.That(BaselineDb.Get(Cs, "P-001").Version, Is.EqualTo(2));
    }

    // ------------------------------------------------------------------ AUT-SVC-09 ids

    [Test]
    public async Task AUT_SVC_09_GenerateNextId_follows_the_highest_P_number()
    {
        Assert.That(await Svc.GenerateNextIdAsync(), Is.EqualTo("P-011"));
        BaselineDb.InsertPart(Cs, "P-020", "TST-GAP", "Gap Part");
        Assert.That(await Svc.GenerateNextIdAsync(), Is.EqualTo("P-021"));
        BaselineDb.InsertPart(Cs, "P-999", "TST-BIG", "Big Part");
        Assert.That(await Svc.GenerateNextIdAsync(), Is.EqualTo("P-1000"));
    }

    // ------------------------------------------------------------------ AUT-SVC-10 photo

    [Test]
    public async Task AUT_SVC_10_Photo_round_trip_replace_remove_and_version_is_not_touched()
    {
        var first = new byte[] { 1, 2, 3, 4 };
        var second = new byte[] { 9, 8, 7 };
        Assert.That(await Svc.GetPhotoAsync("P-001"), Is.Null);

        Assert.That(await Svc.UpdatePhotoAsync("P-001", "image/jpeg", first), Is.True);
        var photo = await Svc.GetPhotoAsync("P-001");
        Assert.That(Dtos.PhotoBytes(photo!), Is.EqualTo(first));
        Assert.That(Dtos.PhotoContentType(photo!), Is.EqualTo("image/jpeg"));

        Assert.That(await Svc.UpdatePhotoAsync("P-001", "image/png", second), Is.True);
        Assert.That(Dtos.PhotoBytes((await Svc.GetPhotoAsync("P-001"))!), Is.EqualTo(second));
        Assert.That(BaselineDb.Get(Cs, "P-001").Version, Is.EqualTo(1));

        Assert.That(await Svc.RemovePhotoAsync("P-001"), Is.True);
        Assert.That(await Svc.GetPhotoAsync("P-001"), Is.Null);
        Assert.That(BaselineDb.Get(Cs, "P-001").Version, Is.EqualTo(1));
    }

    [Test]
    public async Task AUT_SVC_10_Photo_actions_on_an_unknown_part_return_false()
    {
        Assert.That(await Svc.UpdatePhotoAsync("P-999", "image/jpeg", new byte[] { 1 }), Is.False);
        Assert.That(await Svc.RemovePhotoAsync("P-999"), Is.False);
        Assert.That(await Svc.GetPhotoAsync("P-999"), Is.Null);
    }

    // ------------------------------------------------------------------ helpers

    private static byte[] FileFactoryBytes() => new byte[] { 0xFF, 0xD8, 0xFF, 0xD9 };
}

using System.Net;
using MechSoft.Web.UiTests.Fixtures;
using NUnit.Framework;

namespace MechSoft.Web.UiTests.Inventory;

/// <summary>Crafted requests to POST /Inventory?handler=UpdateStock with the real cookie and antiforgery token (no browser).</summary>
[TestFixture, Category("Regression"), Category("Api")]
public class ApiTests
{
    [SetUp]
    public void Reset() => DbHelper.Reset();

    private const string Conflict128 =
        "This part was changed by someone else (now 128 units, In stock). Your change was not saved. Select Use latest values to continue.";

    // ------------------------------------------------------------------ AUT-API-01

    [Test, Property("Covers", "PN-INV-07, EP-INV-14")]
    public async Task AUT_API_01_Valid_update_succeeds_and_the_version_goes_up_by_one()
    {
        using var api = new ApiClient();
        var token = await api.TokenAsync("/Inventory");
        var res = await api.UpdateStockAsync(token, "P-001", "5", "0", "1");
        Assert.That(res.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var json = await ApiClient.JsonAsync(res);
        Assert.That(json.GetProperty("success").GetBoolean(), Is.True);
        Assert.That(json.GetProperty("version").GetInt32(), Is.EqualTo(2));
        Assert.That(DbHelper.Get("P-001"), Is.EqualTo((Stock: 5, Status: 0, Version: 2)));
    }

    [TestCase("P-001", "0", "0", "Stock 0 can only be saved as Out of stock.", TestName = "AUT_API_01_Zero_with_In_stock")]
    [TestCase("P-001", "0", "1", "Stock 0 can only be saved as Out of stock.", TestName = "AUT_API_01_Zero_with_Low_stock")]
    [TestCase("P-001", "5", "2", "Out of stock needs a stock of 0.", TestName = "AUT_API_01_Five_with_Out_of_stock")]
    [TestCase("P-001", "-1", "0", "Enter a whole number of 0 or more.", TestName = "AUT_API_01_Negative_stock")]
    [TestCase("P-999", "5", "0", "That part no longer exists.", TestName = "AUT_API_01_Unknown_part")]
    [Property("Covers", "PN-INV-13..17, DT-INV-01")]
    public async Task AUT_API_01_Invalid_combinations_are_refused_and_nothing_changes(string id, string stock, string status, string message)
    {
        using var api = new ApiClient();
        var token = await api.TokenAsync("/Inventory");
        var res = await api.UpdateStockAsync(token, id, stock, status, "1");
        Assert.That(res.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var json = await ApiClient.JsonAsync(res);
        Assert.That(json.GetProperty("success").GetBoolean(), Is.False);
        Assert.That(json.GetProperty("error").GetString(), Is.EqualTo(message));
        Assert.That(DbHelper.Get("P-001"), Is.EqualTo((Stock: 128, Status: 0, Version: 1)));
        Assert.That(DbHelper.PartCount(), Is.EqualTo(10));
    }

    // ------------------------------------------------------------------ AUT-API-02 (known defects)

    [Test, Category("KnownGap"), Property("Defect", "DEF-09"), Property("Covers", "PN-INV-18, BVA-INV-06")]
    public async Task AUT_API_02_Stock_above_the_int_range_is_rejected_with_a_clear_message()
    {
        using var api = new ApiClient();
        var token = await api.TokenAsync("/Inventory");
        var res = await api.UpdateStockAsync(token, "P-001", "2147483648", "0", "1");
        var json = await ApiClient.JsonAsync(res);
        Assert.That(json.GetProperty("success").GetBoolean(), Is.False);
        Assert.That(json.GetProperty("error").GetString(), Is.Not.EqualTo("Stock 0 can only be saved as Out of stock."),
            "a binding failure must not be reported as a stock-0 rule");
        Assert.That(DbHelper.Get("P-001"), Is.EqualTo((Stock: 128, Status: 0, Version: 1)));
    }

    [TestCase("7", TestName = "AUT_API_02_Undefined_status_number_is_rejected")]
    [TestCase("abc", TestName = "AUT_API_02_Status_text_is_rejected")]
    [Category("KnownGap"), Property("Defect", "DEF-09, DEF-10"), Property("Covers", "PN-INV-19, PN-INV-20, EP-INV-09")]
    public async Task AUT_API_02_Bad_status_is_rejected(string status)
    {
        using var api = new ApiClient();
        var token = await api.TokenAsync("/Inventory");
        var res = await api.UpdateStockAsync(token, "P-001", "5", status, "1");
        var json = await ApiClient.JsonAsync(res);
        Assert.That(json.GetProperty("success").GetBoolean(), Is.False);
        Assert.That(DbHelper.Get("P-001"), Is.EqualTo((Stock: 128, Status: 0, Version: 1)));
    }

    // ------------------------------------------------------------------ AUT-API-03

    [Test, Property("Covers", "PN-INV-21, PN-PD-33, TC-PD-055, EP-INV-13")]
    public async Task AUT_API_03_Every_write_handler_refuses_a_request_without_the_antiforgery_token()
    {
        using var api = new ApiClient();
        var token = await api.TokenAsync("/Products");     // sets the cookie; the token is deliberately not sent

        var responses = new Dictionary<string, HttpResponseMessage>
        {
            ["Inventory UpdateStock"] = await api.UpdateStockAsync(null, "P-001", "5", "0", "1"),
            ["Products Create"] = await api.SavePartAsync(null, PartData.Minimal("TST-NOTOKEN")),
            ["Products Update"] = await api.SavePartAsync(null, PartData.Minimal("TST-NOTOKEN"), "P-001", "1"),
            ["Products UploadPhoto"] = await api.PostPhotoAsync(null, "P-001", FileFactory.Jpeg(), "image/jpeg"),
            ["Products RemovePhoto"] = await api.RemovePhotoAsync(null, "P-001"),
        };
        Assert.That(token, Is.Not.Empty);
        foreach (var (name, res) in responses)
            Assert.That((int)res.StatusCode, Is.EqualTo(400), name);

        Assert.That(DbHelper.PartCount(), Is.EqualTo(10));
        Assert.That(DbHelper.Get("P-001"), Is.EqualTo((Stock: 128, Status: 0, Version: 1)));
        Assert.That(DbHelper.Photo("P-001"), Is.Null);
    }

    // ------------------------------------------------------------------ AUT-API-04 / AUT-INV-25

    [Test, Category("Req"), Property("Covers", "PN-INV-22, EP-INV-16")]
    public async Task AUT_API_04_Missing_version_is_a_400()
    {
        using var api = new ApiClient();
        var token = await api.TokenAsync("/Inventory");
        var res = await api.UpdateStockAsync(token, "P-001", "5", "0", null);
        Assert.That((int)res.StatusCode, Is.EqualTo(400));
        Assert.That((await ApiClient.JsonAsync(res)).GetProperty("error").GetString(), Is.EqualTo("Invalid request. Nothing was saved."));
        Assert.That(DbHelper.Get("P-001"), Is.EqualTo((Stock: 128, Status: 0, Version: 1)));
    }

    [Test, Category("Req"), Property("Covers", "PN-INV-24, EP-INV-16")]
    public async Task AUT_API_04_Non_numeric_version_is_a_400()
    {
        using var api = new ApiClient();
        var token = await api.TokenAsync("/Inventory");
        var res = await api.UpdateStockAsync(token, "P-001", "5", "0", "abc");
        Assert.That((int)res.StatusCode, Is.EqualTo(400));
        Assert.That((await ApiClient.JsonAsync(res)).GetProperty("error").GetString(), Is.EqualTo("Invalid request. Nothing was saved."));
        Assert.That(DbHelper.Get("P-001"), Is.EqualTo((Stock: 128, Status: 0, Version: 1)));
    }

    [Test, Category("Req"), Property("Covers", "PN-INV-23, BVA-INV-14, EP-INV-15")]
    public async Task AUT_API_04_Stale_version_is_a_409_with_the_current_values()
    {
        using var api = new ApiClient();
        var token = await api.TokenAsync("/Inventory");
        var res = await api.UpdateStockAsync(token, "P-001", "5", "0", "0");
        Assert.That((int)res.StatusCode, Is.EqualTo(409));
        var json = await ApiClient.JsonAsync(res);
        Assert.That(json.GetProperty("success").GetBoolean(), Is.False);
        Assert.That(json.GetProperty("conflict").GetBoolean(), Is.True);
        Assert.That(json.GetProperty("error").GetString(), Is.EqualTo(Conflict128));
        Assert.That(json.GetProperty("stock").GetInt32(), Is.EqualTo(128));
        Assert.That(json.GetProperty("status").GetInt32(), Is.EqualTo(0));
        Assert.That(json.GetProperty("version").GetInt32(), Is.EqualTo(1));
        Assert.That(DbHelper.Get("P-001"), Is.EqualTo((Stock: 128, Status: 0, Version: 1)));
    }

    [Test, Category("Req"), Property("Covers", "TC-INV-061, ST-VER-08")]
    public async Task AUT_INV_25_Two_parallel_saves_with_the_same_version_give_one_200_and_one_409()
    {
        using var first = new ApiClient();
        using var second = new ApiClient();
        var t1 = await first.TokenAsync("/Inventory");
        var t2 = await second.TokenAsync("/Inventory");

        var r1 = first.UpdateStockAsync(t1, "P-001", "10", "1", "1");
        var r2 = second.UpdateStockAsync(t2, "P-001", "20", "0", "1");
        var results = await Task.WhenAll(r1, r2);

        var codes = results.Select(r => (int)r.StatusCode).OrderBy(c => c).ToArray();
        Assert.That(codes, Is.EqualTo(new[] { 200, 409 }));

        var winner = results.Single(r => r.StatusCode == HttpStatusCode.OK);
        var json = await ApiClient.JsonAsync(winner);
        var db = DbHelper.Get("P-001");
        Assert.That(db.Version, Is.EqualTo(2));
        Assert.That(db.Stock, Is.EqualTo(json.GetProperty("stock").GetInt32()));
    }
}

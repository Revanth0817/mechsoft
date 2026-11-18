using System.Net;
using MechSoft.Tests.Shared;
using MechSoft.Web.UiTests.Fixtures;
using MechSoft.Web.UiTests.Pages;
using Microsoft.Playwright;
using NUnit.Framework;

namespace MechSoft.Web.UiTests.Products;

/// <summary>Part photo: upload, replace, remove, type and size rules (REQ-03), and the photo endpoint.</summary>
[TestFixture, Category("Regression")]
public class PhotoTests : UiTestBase
{
    private ProductsPage P => new(Page);

    private const string TypeMessage = "Photos must be JPEG, PNG, WEBP or GIF.";
    private const string SizeMessage = "Photo is too large (max 8 MB).";

    // ------------------------------------------------------------------ AUT-PD-22 valid photos

    public static IEnumerable<TestCaseData> ValidFormats() => new[]
    {
        new TestCaseData("jpeg", "image/jpeg").SetName("AUT_PD_22_Valid_JPEG_is_accepted"),
        new TestCaseData("png", "image/png").SetName("AUT_PD_22_Valid_PNG_is_accepted"),
        new TestCaseData("webp", "image/webp").SetName("AUT_PD_22_Valid_WEBP_is_accepted"),
        new TestCaseData("gif", "image/gif").SetName("AUT_PD_22_Valid_GIF_is_accepted"),
    };

    private static byte[] Make(string format, int seed = 1) => format switch
    {
        "jpeg" => FileFactory.Jpeg(seed),
        "png" => FileFactory.Png(seed),
        "webp" => FileFactory.Webp(seed),
        _ => FileFactory.Gif(seed),
    };

    [TestCaseSource(nameof(ValidFormats)), Category("Smoke"), Category("Req"), Property("Covers", "TC-PD-046, PN-PD-34..37, CL-PD-29..31")]
    public async Task AUT_PD_22_Valid_photo_is_shown_in_the_detail_pane_and_the_list(string format, string mime)
    {
        var p = P;
        await p.GotoAsync("?selectedId=P-001");
        await Expect(p.PhotoLabel).ToContainTextAsync("Add Photo");
        await Expect(p.RemovePhotoButton).ToHaveCountAsync(0);

        var bytes = Make(format);
        var result = await p.UploadAsync(FileFactory.Payload("part." + format, mime, bytes));
        Assert.That(result.PostStatus, Is.Not.EqualTo(413));
        Assert.That(result.PostStatus, Is.EqualTo(302));

        await Expect(p.GreenBanner).ToHaveTextAsync("Photo updated.");
        await Expect(p.PhotoLabel).ToContainTextAsync("Change");
        await Expect(p.RemovePhotoButton).ToBeVisibleAsync();
        await Expect(p.DetailImage).ToHaveAttributeAsync("alt", "Titanium Rocker Lever");
        await p.WaitForImageLoadedAsync("main div.h-20.w-20 img");
        await p.WaitForImageLoadedAsync("main table tbody tr[onclick] img");
        Assert.That(await p.PartRow("TRL-4402-TI").Locator("img").CountAsync(), Is.EqualTo(1));
        Assert.That(DbHelper.Photo("P-001"), Is.EqualTo((bytes.Length, mime)));
        Assert.That(DbHelper.Get("P-001").Version, Is.EqualTo(1), "a photo change must not bump the version");
    }

    [Test, Property("Covers", "TC-PD-047, TC-PD-052")]
    public async Task AUT_PD_22_Photo_endpoint_returns_the_uploaded_bytes_and_404_when_there_is_none()
    {
        var p = P;
        await p.GotoAsync("?selectedId=P-001");
        var first = FileFactory.Jpeg(1);
        await p.UploadAsync(FileFactory.Payload("a.jpg", "image/jpeg", first));

        var second = FileFactory.Png(2);
        await p.UploadAsync(FileFactory.Payload("b.png", "image/png", second));          // replace

        using var api = new ApiClient();
        var ok = await api.GetAsync("/Products?handler=Photo&id=P-001");
        Assert.That(ok.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(ok.Content.Headers.ContentType?.MediaType, Is.EqualTo("image/png"));
        Assert.That(await ok.Content.ReadAsByteArrayAsync(), Is.EqualTo(second));

        Assert.That((await api.GetAsync("/Products?handler=Photo&id=P-002")).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That((await api.GetAsync("/Products?handler=Photo&id=P-999")).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    // ------------------------------------------------------------------ AUT-PD-23 rejected files

    public static IEnumerable<TestCaseData> RejectedTypes() => new[]
    {
        new TestCaseData("doc.pdf", "application/pdf", "pdf").SetName("AUT_PD_23_PDF_is_refused"),
        new TestCaseData("logo.svg", "image/svg+xml", "svg").SetName("AUT_PD_23_SVG_is_refused"),
        new TestCaseData("pic.bmp", "image/bmp", "bmp").SetName("AUT_PD_23_BMP_is_refused"),
        new TestCaseData("pic.tiff", "image/tiff", "tiff").SetName("AUT_PD_23_TIFF_is_refused"),
    };

    private static byte[] Bytes(string kind) => kind switch
    {
        "pdf" => FileFactory.Pdf(),
        "svg" => FileFactory.Svg(),
        "bmp" => FileFactory.Bmp(),
        _ => FileFactory.Tiff(),
    };

    [TestCaseSource(nameof(RejectedTypes)), Category("Req"), Property("Covers", "TC-PD-048, PN-PD-38..41, EP-PD-41..44")]
    public async Task AUT_PD_23_File_types_other_than_JPEG_PNG_WEBP_GIF_are_refused_and_the_old_photo_stays(string name, string mime, string kind)
    {
        var original = FileFactory.Jpeg(9);
        DbHelper.SetPhoto("P-001", original, "image/jpeg");
        var p = P;
        await p.GotoAsync("?selectedId=P-001");
        var result = await p.UploadAsync(FileFactory.Payload(name, mime, Bytes(kind)));
        Assert.That(result.PostStatus, Is.EqualTo(302));
        await Expect(p.RedBanner).ToContainTextAsync(TypeMessage);
        Assert.That(DbHelper.Photo("P-001"), Is.EqualTo((original.Length, "image/jpeg")));
    }

    [Test, Category("Req"), Property("Covers", "TC-PD-049, PN-PD-42, BVA-PD-15")]
    public async Task AUT_PD_23_Empty_file_gets_the_choose_a_photo_message()
    {
        var p = P;
        await p.GotoAsync("?selectedId=P-001");
        await p.UploadAsync(FileFactory.Payload("empty.jpg", "image/jpeg", Array.Empty<byte>()));
        await Expect(p.RedBanner).ToContainTextAsync("Choose a photo to upload.");
        Assert.That(DbHelper.Photo("P-001"), Is.Null);
    }

    [Test, Property("Covers", "PN-PD-43, BVA-PD-16, OBS-05 (current behaviour: content is not inspected)")]
    public async Task AUT_PD_23_A_one_byte_file_and_a_text_file_named_jpg_are_accepted_today()
    {
        var p = P;
        await p.GotoAsync("?selectedId=P-001");
        await p.UploadAsync(FileFactory.Payload("one.jpg", "image/jpeg", FileFactory.JpegOfSize(1)));
        await Expect(p.GreenBanner).ToHaveTextAsync("Photo updated.");

        await p.UploadAsync(FileFactory.Payload("notes.jpg", "image/jpeg", FileFactory.Text()));
        await Expect(p.GreenBanner).ToHaveTextAsync("Photo updated.");
    }

    // ------------------------------------------------------------------ AUT-PD-24 size limit

    [TestCase(8_388_000L, true, TestName = "AUT_PD_24_Just_under_8_MB_is_accepted")]
    [TestCase(8_388_608L, true, TestName = "AUT_PD_24_Exactly_8_MB_is_accepted")]
    [TestCase(8_388_609L, false, TestName = "AUT_PD_24_One_byte_over_8_MB_is_refused")]
    [TestCase(9_437_184L, false, TestName = "AUT_PD_24_9_MB_is_refused_with_a_message_and_not_a_413")]
    [Category("Req"), Property("Covers", "TC-PD-050, PN-PD-44..47, BVA-PD-17..19, CL-PD-33")]
    public async Task AUT_PD_24_Size_limit_is_8_MB(long size, bool accepted)
    {
        var p = P;
        await p.GotoAsync("?selectedId=P-001");
        var result = await p.UploadAsync(FileFactory.Payload("big.jpg", "image/jpeg", FileFactory.JpegOfSize(size)));
        Assert.That(result.PostStatus, Is.Not.EqualTo(413));
        Assert.That(result.PostStatus, Is.EqualTo(302));
        if (accepted)
        {
            await Expect(p.GreenBanner).ToHaveTextAsync("Photo updated.");
            Assert.That(DbHelper.Photo("P-001")!.Value.Length, Is.EqualTo((int)size));
        }
        else
        {
            await Expect(p.RedBanner).ToContainTextAsync(SizeMessage);
            Assert.That(DbHelper.Photo("P-001"), Is.Null);
        }
    }

    // ------------------------------------------------------------------ AUT-PD-25 remove

    [Test, Category("Req"), Property("Covers", "TC-PD-051, CL-PD-32")]
    public async Task AUT_PD_25_Remove_photo_brings_back_the_placeholder()
    {
        DbHelper.SetPhoto("P-001", FileFactory.Jpeg(4), "image/jpeg");
        var p = P;
        await p.GotoAsync("?selectedId=P-001");
        await Expect(p.RemovePhotoButton).ToBeVisibleAsync();
        await p.WaitForImageLoadedAsync("main div.h-20.w-20 img");

        var result = await p.RemovePhotoAsync();
        Assert.That(result.PostStatus, Is.EqualTo(302));
        await Expect(p.GreenBanner).ToHaveTextAsync("Photo removed.");
        await Expect(p.RemovePhotoButton).ToHaveCountAsync(0);
        await Expect(p.DetailImage).ToHaveCountAsync(0);
        await Expect(p.PhotoBox.GetByText("\U0001F4F7")).ToBeVisibleAsync();
        await Expect(p.PhotoLabel).ToContainTextAsync("Add Photo");
        Assert.That(DbHelper.Photo("P-001"), Is.Null);
    }

    [TestCase("upload", TestName = "AUT_PD_25_Upload_for_an_unknown_part_says_part_not_found")]
    [TestCase("remove", TestName = "AUT_PD_25_Remove_for_an_unknown_part_says_part_not_found")]
    [Category("KnownGap"), Property("Defect", "DEF-08"), Property("Covers", "TC-PD-053")]
    public async Task AUT_PD_25_Photo_actions_on_an_unknown_part_are_reported_honestly(string action)
    {
        using var api = new ApiClient();
        var token = await api.TokenAsync("/Products");
        var res = action == "upload"
            ? await api.PostPhotoAsync(token, "P-999", FileFactory.Jpeg(), "image/jpeg")
            : await api.RemovePhotoAsync(token, "P-999");
        Assert.That((int)res.StatusCode, Is.EqualTo(302));
        var page = await api.FollowRedirectBodyAsync(res);
        Assert.That(page, Does.Contain("Part not found."));
        Assert.That(page, Does.Not.Contain("Photo updated."));
        Assert.That(page, Does.Not.Contain("Photo removed."));
    }

    // ------------------------------------------------------------------ AUT-PD-26 version not touched

    [Test, Category("Req"), Property("Covers", "TC-PD-054, OBS-12, ST-VER-07")]
    public async Task AUT_PD_26_Changing_the_photo_does_not_make_an_open_Inventory_row_stale()
    {
        var inv = new InventoryPage(await NewIsolatedPageAsync());
        await inv.GotoAsync();                                             // holds version 1 of P-001

        var p = P;
        await p.GotoAsync("?selectedId=P-001");
        await p.UploadAsync(FileFactory.Payload("a.jpg", "image/jpeg", FileFactory.Jpeg(1)));
        await p.RemovePhotoAsync();
        Assert.That(DbHelper.GetVersion("P-001"), Is.EqualTo(1));

        var res = await inv.SaveAsync("P-001", "130");
        Assert.That(res.Status, Is.EqualTo(200));
        Assert.That(DbHelper.Get("P-001"), Is.EqualTo((Stock: 130, Status: 0, Version: 2)));
    }
}

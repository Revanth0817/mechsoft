using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Moq;

namespace MechSoft.Web.Tests;

/// <summary>Product Details page model: structure rules (REQ-03, REQ-04) and the photo upload checks, with a mocked service.</summary>
[TestFixture, Category("Handler")]
public class ProductsHandlerTests
{
    private Mock<IPartService> _svc = null!;
    private ProductsIndexModel _model = null!;

    [SetUp]
    public void Setup()
    {
        _svc = new Mock<IPartService>();
        _svc.Setup(s => s.UpdatePhotoAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _model = new ProductsIndexModel(_svc.Object)
        {
            TempData = new TempDataDictionary(new DefaultHttpContext(), Mock.Of<ITempDataProvider>()),
        };
    }

    // ------------------------------------------------------------------ structure

    [Test]
    public void AUT_HND_10_The_form_model_has_no_Id_Stock_Status_or_Version_member()
    {
        var formType = typeof(ProductsIndexModel).GetProperty("NewPart")!.PropertyType;
        var names = formType.GetProperties().Select(p => p.Name).ToArray();
        foreach (var forbidden in new[] { "Id", "Stock", "Status", "Version" })
            Assert.That(names, Does.Not.Contain(forbidden), $"{forbidden} must never be bound from the form (REQ-04)");
    }

    [Test]
    public void AUT_HND_11_No_request_size_limit_attribute_is_applied_so_the_8_MB_rule_is_ours_to_enforce()
    {
        var type = typeof(ProductsIndexModel);
        var attributes = type.GetCustomAttributes(true)
            .Concat(type.GetMethods().SelectMany(m => m.GetCustomAttributes(true))).ToArray();
        Assert.That(attributes.OfType<RequestSizeLimitAttribute>(), Is.Empty);
        Assert.That(attributes.OfType<RequestFormLimitsAttribute>(), Is.Empty);
        Assert.That(attributes.OfType<DisableRequestSizeLimitAttribute>(), Is.Empty);
    }

    // ------------------------------------------------------------------ photo upload checks

    private static IFormFile MakeFile(long length, string contentType)
    {
        var f = new Mock<IFormFile>();
        f.SetupGet(x => x.Length).Returns(length);
        f.SetupGet(x => x.ContentType).Returns(contentType);
        f.SetupGet(x => x.FileName).Returns("photo.bin");
        return f.Object;
    }

    private string Message() =>
        (_model.PhotoError ?? "") + " " + (_model.PhotoMessage ?? "") + " " +
        string.Join(" ", _model.TempData.Values.OfType<string>());

    private void VerifySaved(Times times) =>
        _svc.Verify(s => s.UpdatePhotoAsync("P-001", It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<CancellationToken>()), times);

    [TestCase("image/jpeg")]
    [TestCase("image/png")]
    [TestCase("image/webp")]
    [TestCase("image/gif")]
    public async Task AUT_HND_12_Allowed_types_are_saved(string contentType)
    {
        var result = await _model.OnPostUploadPhotoAsync("P-001", MakeFile(60_000, contentType), CancellationToken.None);
        Assert.That(result, Is.InstanceOf<RedirectToPageResult>());
        VerifySaved(Times.Once());
    }

    [TestCase("application/pdf")]
    [TestCase("image/svg+xml")]
    [TestCase("image/bmp")]
    [TestCase("image/tiff")]
    [TestCase("text/plain")]
    public async Task AUT_HND_13_Other_types_are_refused_with_the_type_message(string contentType)
    {
        var result = await _model.OnPostUploadPhotoAsync("P-001", MakeFile(60_000, contentType), CancellationToken.None);
        Assert.That(result, Is.InstanceOf<RedirectToPageResult>());
        VerifySaved(Times.Never());
        Assert.That(Message(), Does.Contain("Photos must be JPEG, PNG, WEBP or GIF."));
    }

    [TestCase(8_388_608L, true)]
    [TestCase(8_388_609L, false)]
    [TestCase(9_437_184L, false)]
    public async Task AUT_HND_14_Size_limit_is_8_MB_inclusive(long length, bool saved)
    {
        var result = await _model.OnPostUploadPhotoAsync("P-001", MakeFile(length, "image/jpeg"), CancellationToken.None);
        Assert.That(result, Is.InstanceOf<RedirectToPageResult>());
        VerifySaved(saved ? Times.Once() : Times.Never());
        if (!saved) Assert.That(Message(), Does.Contain("Photo is too large (max 8 MB)."));
    }

    [Test]
    public async Task AUT_HND_15_Empty_file_and_no_file_get_the_choose_a_photo_message()
    {
        await _model.OnPostUploadPhotoAsync("P-001", MakeFile(0, "image/jpeg"), CancellationToken.None);
        Assert.That(Message(), Does.Contain("Choose a photo to upload."));

        await _model.OnPostUploadPhotoAsync("P-001", null, CancellationToken.None);
        Assert.That(Message(), Does.Contain("Choose a photo to upload."));
        VerifySaved(Times.Never());
    }
}

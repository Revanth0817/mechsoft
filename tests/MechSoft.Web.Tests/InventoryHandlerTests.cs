using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Moq;

namespace MechSoft.Web.Tests;

/// <summary>
/// Inventory UpdateStock handler with a mocked service: what the server answers for each request, and
/// whether the service is called at all (REQ-02, DT-INV-01, PN-INV-13..24). Needs no database or browser.
/// </summary>
[TestFixture, Category("Handler")]
public class InventoryHandlerTests
{
    private Mock<IPartService> _svc = null!;
    private InventoryIndexModel _model = null!;

    [SetUp]
    public void Setup()
    {
        _svc = new Mock<IPartService>(MockBehavior.Strict);
        _model = new InventoryIndexModel(_svc.Object);
    }

    private static int? StatusOf(IActionResult r) => (r as IStatusCodeActionResult)?.StatusCode;

    private static JsonElement BodyOf(IActionResult r)
    {
        object? value = r switch { JsonResult j => j.Value, ObjectResult o => o.Value, _ => null };
        Assert.That(value, Is.Not.Null, "the response must carry a JSON body");
        return JsonSerializer.SerializeToElement(value);
    }

    private void VerifyServiceNeverCalled() =>
        _svc.Verify(s => s.UpdateStockAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<StockStatus>(), It.IsAny<CancellationToken>()), Times.Never);

    // ------------------------------------------------------------------ request checks before the service

    [TestCase(null)]
    [TestCase("")]
    [TestCase("abc")]
    [TestCase("1.5")]
    public async Task AUT_HND_01_Missing_or_non_numeric_version_is_a_400_and_the_service_is_not_called(string? version)
    {
        var result = await _model.OnPostUpdateStockAsync("P-001", version, 5, StockStatus.InStock, CancellationToken.None);
        Assert.That(StatusOf(result), Is.EqualTo(400));
        Assert.That(BodyOf(result).GetProperty("error").GetString(), Is.EqualTo("Invalid request. Nothing was saved."));
        VerifyServiceNeverCalled();
    }

    [TestCase(0, StockStatus.InStock, "Stock 0 can only be saved as Out of stock.")]
    [TestCase(0, StockStatus.LowStock, "Stock 0 can only be saved as Out of stock.")]
    [TestCase(5, StockStatus.OutOfStock, "Out of stock needs a stock of 0.")]
    [TestCase(-1, StockStatus.InStock, "Enter a whole number of 0 or more.")]
    public async Task AUT_HND_02_Stock_and_status_rules_refuse_before_the_service_is_called(int stock, StockStatus status, string message)
    {
        var result = await _model.OnPostUpdateStockAsync("P-001", "1", stock, status, CancellationToken.None);
        var code = StatusOf(result);
        Assert.That(code is null or 200, Is.True, "a rule failure is a normal 200 with success=false");
        var body = BodyOf(result);
        Assert.That(body.GetProperty("success").GetBoolean(), Is.False);
        Assert.That(body.GetProperty("error").GetString(), Is.EqualTo(message));
        VerifyServiceNeverCalled();
    }

    // ------------------------------------------------------------------ results of the service

    [Test]
    public async Task AUT_HND_03_Success_returns_the_new_stock_status_and_version()
    {
        _svc.Setup(s => s.UpdateStockAsync("P-002", 1, 25, StockStatus.LowStock, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StockUpdateResult(StockUpdateOutcome.Success, 25, StockStatus.LowStock, 2));

        var result = await _model.OnPostUpdateStockAsync("P-002", "1", 25, StockStatus.LowStock, CancellationToken.None);
        var body = BodyOf(result);
        Assert.That(body.GetProperty("success").GetBoolean(), Is.True);
        Assert.That(body.GetProperty("stock").GetInt32(), Is.EqualTo(25));
        Assert.That(body.GetProperty("status").GetInt32(), Is.EqualTo((int)StockStatus.LowStock));
        Assert.That(body.GetProperty("version").GetInt32(), Is.EqualTo(2));
        _svc.VerifyAll();
    }

    [Test]
    public async Task AUT_HND_04_Conflict_is_a_409_with_the_message_and_the_current_values()
    {
        _svc.Setup(s => s.UpdateStockAsync("P-001", 1, 20, StockStatus.InStock, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StockUpdateResult(StockUpdateOutcome.Conflict, 10, StockStatus.LowStock, 2));

        var result = await _model.OnPostUpdateStockAsync("P-001", "1", 20, StockStatus.InStock, CancellationToken.None);
        Assert.That(StatusOf(result), Is.EqualTo(409));
        var body = BodyOf(result);
        Assert.That(body.GetProperty("success").GetBoolean(), Is.False);
        Assert.That(body.GetProperty("conflict").GetBoolean(), Is.True);
        Assert.That(body.GetProperty("error").GetString(), Is.EqualTo(
            "This part was changed by someone else (now 10 units, Low stock). Your change was not saved. Select Use latest values to continue."));
        Assert.That(body.GetProperty("stock").GetInt32(), Is.EqualTo(10));
        Assert.That(body.GetProperty("status").GetInt32(), Is.EqualTo((int)StockStatus.LowStock));
        Assert.That(body.GetProperty("version").GetInt32(), Is.EqualTo(2));
    }

    [Test]
    public async Task AUT_HND_05_Unknown_part_says_that_part_no_longer_exists()
    {
        _svc.Setup(s => s.UpdateStockAsync("P-999", 1, 5, StockStatus.InStock, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StockUpdateResult(StockUpdateOutcome.NotFound, 0, StockStatus.OutOfStock, 0));

        var result = await _model.OnPostUpdateStockAsync("P-999", "1", 5, StockStatus.InStock, CancellationToken.None);
        var body = BodyOf(result);
        Assert.That(body.GetProperty("success").GetBoolean(), Is.False);
        Assert.That(body.GetProperty("error").GetString(), Is.EqualTo("That part no longer exists."));
    }

    [Test]
    public async Task AUT_HND_06_The_version_text_is_parsed_and_passed_to_the_service()
    {
        _svc.Setup(s => s.UpdateStockAsync("P-001", 7, 3, StockStatus.LowStock, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StockUpdateResult(StockUpdateOutcome.Success, 3, StockStatus.LowStock, 8));
        await _model.OnPostUpdateStockAsync("P-001", "7", 3, StockStatus.LowStock, CancellationToken.None);
        _svc.Verify(s => s.UpdateStockAsync("P-001", 7, 3, StockStatus.LowStock, It.IsAny<CancellationToken>()), Times.Once);
    }
}

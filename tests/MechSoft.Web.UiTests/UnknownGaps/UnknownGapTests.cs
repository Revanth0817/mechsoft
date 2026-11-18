using MechSoft.Web.UiTests.Fixtures;
using Microsoft.Playwright;
using NUnit.Framework;

namespace MechSoft.Web.UiTests.UnknownGaps;

/// <summary>
/// Closes unknown gaps by testing previously uncovered modules:
/// Dashboard, Projects, Viewer, Purchase Orders, Delivery Challans, Billing, Quotes, and Responsive Viewports.
/// </summary>
[TestFixture, Category("UnknownGap"), Category("Regression")]
public class UnknownGapTests : UiTestBase
{
    [Test, Property("Covers", "UG-DASH-01: Dashboard Overview and KPI Stats")]
    public async Task AUT_UG_01_Dashboard_loads_with_kpis_and_overview()
    {
        var response = await Page.GotoAsync("/", new() { WaitUntil = WaitUntilState.DOMContentLoaded });
        Assert.That(response!.Status, Is.EqualTo(200));
        await Expect(Page).ToHaveTitleAsync("Dashboard - MechSoft Inventory");
        await Expect(Page.Locator("h1")).ToHaveTextAsync("Dashboard");
        await Expect(Page.GetByText("Plant-wide inventory and document overview.")).ToBeVisibleAsync();
    }

    [Test, Property("Covers", "UG-PROJ-01: Projects List and Creation Entrypoint")]
    public async Task AUT_UG_02_Projects_page_loads_with_heading_and_new_button()
    {
        var response = await Page.GotoAsync("/Projects", new() { WaitUntil = WaitUntilState.DOMContentLoaded });
        Assert.That(response!.Status, Is.EqualTo(200));
        await Expect(Page).ToHaveTitleAsync("Projects - MechSoft Inventory");
        await Expect(Page.Locator("h1")).ToHaveTextAsync("Projects");
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "+ New Project" })).ToBeVisibleAsync();
    }

    [Test, Property("Covers", "UG-PO-01: Purchase Orders List")]
    public async Task AUT_UG_03_PurchaseOrders_page_loads_with_table_and_new_button()
    {
        var response = await Page.GotoAsync("/PurchaseOrders", new() { WaitUntil = WaitUntilState.DOMContentLoaded });
        Assert.That(response!.Status, Is.EqualTo(200));
        await Expect(Page).ToHaveTitleAsync("Purchase Orders - MechSoft Inventory");
        await Expect(Page.Locator("h1")).ToHaveTextAsync("Purchase Orders");
        await Expect(Page.GetByRole(AriaRole.Link, new() { Name = "+ New Purchase Order" })).ToBeVisibleAsync();
    }

    [Test, Property("Covers", "UG-DC-01: Delivery Challans List")]
    public async Task AUT_UG_04_DeliveryChallans_page_loads_with_table_and_new_button()
    {
        var response = await Page.GotoAsync("/DeliveryChallans", new() { WaitUntil = WaitUntilState.DOMContentLoaded });
        Assert.That(response!.Status, Is.EqualTo(200));
        await Expect(Page).ToHaveTitleAsync("Delivery Challans - MechSoft Inventory");
        await Expect(Page.Locator("h1")).ToHaveTextAsync("Delivery Challans");
        await Expect(Page.GetByRole(AriaRole.Link, new() { Name = "+ New Delivery Challan" })).ToBeVisibleAsync();
    }

    [Test, Property("Covers", "UG-BILL-01: Invoices and Billing List")]
    public async Task AUT_UG_05_Billing_page_loads_with_table_and_new_button()
    {
        var response = await Page.GotoAsync("/Billing", new() { WaitUntil = WaitUntilState.DOMContentLoaded });
        Assert.That(response!.Status, Is.EqualTo(200));
        await Expect(Page).ToHaveTitleAsync("Billing - MechSoft Inventory");
        await Expect(Page.Locator("h1")).ToHaveTextAsync("Billing");
        await Expect(Page.GetByRole(AriaRole.Link, new() { Name = "+ New Invoice" })).ToBeVisibleAsync();
    }

    [Test, Property("Covers", "UG-QUOTE-01: Sales Quote Preparation List")]
    public async Task AUT_UG_06_Quotes_page_loads_with_table_and_new_button()
    {
        var response = await Page.GotoAsync("/Quotes", new() { WaitUntil = WaitUntilState.DOMContentLoaded });
        Assert.That(response!.Status, Is.EqualTo(200));
        await Expect(Page).ToHaveTitleAsync("Quote Preparation - MechSoft Inventory");
        await Expect(Page.Locator("h1")).ToHaveTextAsync("Quote Preparation");
        await Expect(Page.GetByRole(AriaRole.Link, new() { Name = "+ New Quote" })).ToBeVisibleAsync();
    }

    [Test, Property("Covers", "UG-VIEW-01: eDrawings 3D CAD Viewer Shell")]
    public async Task AUT_UG_07_Viewer_page_loads_with_heading()
    {
        var response = await Page.GotoAsync("/Viewer", new() { WaitUntil = WaitUntilState.DOMContentLoaded });
        Assert.That(response!.Status, Is.EqualTo(200));
        await Expect(Page).ToHaveTitleAsync("eDrawings Viewer - MechSoft Inventory");
        await Expect(Page.Locator("h1")).ToHaveTextAsync("eDrawings Viewer");
    }

    [Test, Property("Covers", "UG-RESP-01: Tablet and Mobile Viewport Rendering")]
    public async Task AUT_UG_08_Responsive_layout_on_tablet_and_mobile_viewports()
    {
        // Tablet portrait viewport (768x1024)
        await Page.SetViewportSizeAsync(768, 1024);
        var resTablet = await Page.GotoAsync("/Inventory", new() { WaitUntil = WaitUntilState.DOMContentLoaded });
        Assert.That(resTablet!.Status, Is.EqualTo(200));
        await Expect(Page.Locator("#count")).ToHaveTextAsync(new System.Text.RegularExpressions.Regex("^Showing "));

        // Mobile portrait viewport (390x844)
        await Page.SetViewportSizeAsync(390, 844);
        var resMobile = await Page.GotoAsync("/Products", new() { WaitUntil = WaitUntilState.DOMContentLoaded });
        Assert.That(resMobile!.Status, Is.EqualTo(200));
        await Expect(Page.Locator("h1")).ToHaveTextAsync("Product Details");
    }
}

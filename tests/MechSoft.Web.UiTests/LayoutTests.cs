using MechSoft.Web.UiTests.Fixtures;
using Microsoft.Playwright;
using NUnit.Framework;

namespace MechSoft.Web.UiTests;

/// <summary>Shared layout: brand, sidebar links and icons, header, status chip. Checked on both pages in scope.</summary>
[TestFixture, Category("Regression")]
public class LayoutTests : UiTestBase
{
    [TestCase("/Inventory", TestName = "AUT_LAY_01_Layout_on_Inventory")]
    [TestCase("/Products", TestName = "AUT_LAY_01_Layout_on_Product_Details")]
    [Category("Smoke"), Property("Covers", "CL-INV-02, CL-PD-02 (sidebar, brand, header)")]
    public async Task AUT_LAY_01_Brand_sidebar_icons_header_and_status_chip(string path)
    {
        await Page.GotoAsync(path, new() { WaitUntil = WaitUntilState.DOMContentLoaded });

        await Expect(Page.Locator("aside .brand-mark")).ToHaveTextAsync("F");
        await Expect(Page.Locator("aside").GetByText("Ferrowatt PLM", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(Page.Locator("aside").GetByText("Manufacturing Inventory", new() { Exact = true })).ToBeVisibleAsync();

        var links = (await Page.Locator("aside nav a").AllTextContentsAsync()).Select(t => t.Trim()).ToArray();
        Assert.That(links, Is.EqualTo(new[]
        {
            "Dashboard", "Inventory", "Product Details", "Projects", "eDrawings Viewer",
            "Purchase Orders", "Delivery Challans", "Billing", "Quote Preparation",
        }));
        await Expect(Page.Locator("aside nav svg.nav-icon")).ToHaveCountAsync(9);   // one icon per link
        await Expect(Page.Locator("aside a.nav-link-active")).ToHaveCountAsync(1);

        await Expect(Page.Locator("header input[type=text]"))
            .ToHaveAttributeAsync("placeholder", "Search parts, orders, documents...");
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Notifications" })).ToBeVisibleAsync();
        await Expect(Page.Locator("header .avatar-chip")).ToHaveTextAsync("RK");
        await Expect(Page.Locator("header").GetByText("R. Kannan", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(Page.Locator("header").GetByText("Inventory Controller", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(Page.Locator("aside").GetByText("Plant Floor Sync \u2014 Online")).ToBeVisibleAsync();
    }

    [TestCase("Dashboard", "/Products", "Dashboard - MechSoft Inventory", "Dashboard", TestName = "AUT_LAY_02_Sidebar_opens_Dashboard")]
    [TestCase("Inventory", "/Products", "Inventory - MechSoft Inventory", "Inventory", TestName = "AUT_LAY_02_Sidebar_opens_Inventory")]
    [TestCase("Product Details", "/Inventory", "Product Details - MechSoft Inventory", "Product Details", TestName = "AUT_LAY_02_Sidebar_opens_Product_Details")]
    [Property("Covers", "navigation between the pages in scope")]
    public async Task AUT_LAY_02_Sidebar_links_open_the_page(string link, string startPath, string title, string heading)
    {
        await Page.GotoAsync(startPath, new() { WaitUntil = WaitUntilState.DOMContentLoaded });
        await Page.Locator("aside").GetByRole(AriaRole.Link, new() { Name = link, Exact = true }).ClickAsync();
        await Page.WaitForLoadStateAsync(LoadState.DOMContentLoaded);
        await Expect(Page).ToHaveTitleAsync(title);
        await Expect(Page.Locator("h1")).ToHaveTextAsync(heading);
        await Expect(Page.Locator("aside a.nav-link-active")).ToHaveTextAsync(link);
    }
}

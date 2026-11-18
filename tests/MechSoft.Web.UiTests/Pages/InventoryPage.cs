using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace MechSoft.Web.UiTests.Pages;

/// <summary>Locators use ids and attributes that exist in Pages/Inventory/Index.cshtml today.</summary>
public sealed class InventoryPage
{
    public InventoryPage(IPage page) => Page = page;
    public IPage Page { get; }

    public ILocator Heading => Page.Locator("h1");
    public ILocator Summary => Page.Locator("#cat");
    public ILocator Search => Page.Locator("#q");
    public ILocator CategorySelect => Page.Locator("#catSel");
    public ILocator StatusSelect => Page.Locator("#stSel");
    public ILocator SortSelect => Page.Locator("#sortSel");
    public ILocator PageSize => Page.Locator("#ps");
    public ILocator ClearAll => Page.Locator("#clear");
    public ILocator Scope => Page.Locator("#scope");
    public ILocator ScopeClear => Page.Locator("#sc");
    public ILocator Cards => Page.Locator("#tabs .tab[data-st]");
    public ILocator Card(string st) => Page.Locator($"#tabs .tab[data-st='{st}']");
    public ILocator UnitsCard => Page.Locator("#tabs .tab.static");
    public ILocator Rows => Page.Locator("#rows tr");
    public ILocator Row(string id) => Page.Locator($"#rows tr[data-id='{id}']");
    public ILocator Stock(string id) => Row(id).Locator("input[type=number]");
    public ILocator Status(string id) => Row(id).Locator("select");
    public ILocator Save(string id) => Row(id).Locator(".sv");
    public ILocator RowError(string id) => Row(id).Locator(".rerr");
    public ILocator UseLatest(string id) => Row(id).Locator(".uselatest");
    public ILocator DetailsButton(string id) => Row(id).Locator(".dt");
    public ILocator Toast => Page.Locator("#msgIn .msg");
    public ILocator Count => Page.Locator("#count");
    public ILocator Pager => Page.Locator("#pager");
    public ILocator Empty => Page.Locator("#empty");
    public ILocator Dialog => Page.Locator("#dlg");
    public ILocator DialogTitle => Page.Locator("#dT");
    public ILocator DialogBody => Page.Locator("#dB");
    public ILocator DialogLink => Page.Locator("#dLink");
    public ILocator DialogClose => Page.Locator("#dX");
    public ILocator CurrentPageButton => Page.Locator("#pager button[aria-current='page']");

    public async Task GotoAsync(string query = "")
    {
        try
        {
            await Page.GotoAsync("/Inventory" + query, new() { WaitUntil = WaitUntilState.DOMContentLoaded });
        }
        catch (TimeoutException)
        {
            await Page.GotoAsync("/Inventory" + query, new() { WaitUntil = WaitUntilState.DOMContentLoaded });
        }
        await Assertions.Expect(Count).ToHaveTextAsync(new Regex("^Showing "));
    }

    public async Task<string[]> RowIdsAsync() =>
        await Rows.EvaluateAllAsync<string[]>("els => els.map(e => e.getAttribute('data-id'))");

    public async Task<string[]> SkusAsync() =>
        (await Rows.Locator("td[data-l='SKU']").AllTextContentsAsync()).ToArray();

    public async Task<string[]> CardCountsAsync() =>
        (await Cards.Locator(".n").AllTextContentsAsync()).ToArray();

    /// <summary>Button labels of the pager in order, with the gap marker as an ellipsis.</summary>
    public async Task<string[]> PagerLabelsAsync() =>
        await Pager.EvaluateAsync<string[]>(
            "el => Array.from(el.children).map(c => c.classList.contains('gap') ? '\u2026' : c.textContent.trim())");

    public Task<IResponse> ClickSaveAsync(string id) =>
        Page.RunAndWaitForResponseAsync(async () => await Save(id).ClickAsync(), r => r.Url.Contains("handler=UpdateStock"));

    public async Task<IResponse> SaveAsync(string id, string stock, string? status = null)
    {
        await Stock(id).FillAsync(stock);
        if (status is not null) await Status(id).SelectOptionAsync(status);
        return await ClickSaveAsync(id);
    }
}

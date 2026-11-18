using System.Text.RegularExpressions;
using Microsoft.Playwright;
using MechSoft.Web.UiTests.Fixtures;

namespace MechSoft.Web.UiTests.Pages;

public sealed record SubmitResult(int PostStatus, string Url);

/// <summary>
/// The Products page has no data-testid hooks today, so locators use ids, input names, roles and visible text
/// that exist in Pages/Products/Index.cshtml.
/// </summary>
public sealed class ProductsPage
{
    public ProductsPage(IPage page) => Page = page;
    public IPage Page { get; }

    // ---- list and search
    public ILocator Heading => Page.Locator("h1");
    public ILocator SearchBox => Page.Locator("input[name='Search']");
    public ILocator SearchButton => Page.GetByRole(AriaRole.Button, new() { Name = "Search", Exact = true });
    public ILocator ClearLink => Page.GetByRole(AriaRole.Link, new() { Name = "Clear", Exact = true });
    public ILocator PartRows => Page.Locator("main table tbody tr[onclick]");
    public ILocator PartRow(string sku) => PartRows.Filter(new() { HasText = sku });
    public ILocator SelectedRows => Page.Locator("main table tbody tr.bg-sky-50");
    public ILocator EmptyListMessage => Page.GetByText("No parts match your search.");
    public ILocator Placeholder => Page.GetByText("Select a part to view its details.");

    // ---- detail
    public ILocator DetailTitle => Page.Locator("main h2");
    public ILocator SpecCards => Page.Locator("main div.mt-4.grid > div.rounded-md");
    public ILocator NoSpecs => Page.GetByText("No specifications recorded.");
    public ILocator NotesBlock => Page.Locator("main div.rounded-md.bg-slate-50.p-3");
    public ILocator VendorPanel => Page.Locator("div.rounded-lg.border.bg-white.p-4")
        .Filter(new() { Has = Page.GetByText("Vendor Details", new() { Exact = true }) });
    public ILocator VendorEmptyMessage => Page.GetByText("No vendor recorded for this product. Use Edit to add the vendor, email and contact number.");
    public ILocator EditButton => Page.GetByRole(AriaRole.Button, new() { Name = "Edit", Exact = true });
    public ILocator InventoryLink => Page.GetByRole(AriaRole.Link, new() { Name = "View stock in Inventory" });

    // ---- banners
    public ILocator FormError => Page.Locator("div.bg-red-50").Filter(new() { HasText = "Could not save the part" });
    public ILocator RedBanner => Page.Locator("div.bg-red-50");
    public ILocator GreenBanner => Page.Locator("div.bg-emerald-50");

    // ---- photo
    public ILocator PhotoBox => Page.Locator("main div.h-20.w-20");
    public ILocator DetailImage => Page.Locator("main div.h-20.w-20 img");
    public ILocator PhotoForm => Page.Locator("form[action*='handler=UploadPhoto']");
    public ILocator PhotoInput => PhotoForm.Locator("input[type=file]");
    public ILocator PhotoLabel => PhotoForm.Locator("label");
    public ILocator RemovePhotoButton => Page.GetByRole(AriaRole.Button, new() { Name = "Remove photo" });

    // ---- modal and form
    public ILocator NewPartButton => Page.GetByRole(AriaRole.Button, new() { Name = "+ New Part" });
    public ILocator Modal => Page.Locator("#newPartModal");
    public ILocator ModalTitle => Page.Locator("#partModalTitle");
    public ILocator Form => Page.Locator("#partForm");
    public ILocator Sku => Page.Locator("#NewPart_Sku");
    public ILocator Name => Page.Locator("#NewPart_Name");
    public ILocator Material => Page.Locator("#NewPart_Material");
    public ILocator Category => Page.Locator("#NewPart_Category");
    public ILocator VendorName => Page.Locator("#NewPart_VendorName");
    public ILocator Contact => Page.Locator("#NewPart_VendorContactPerson");
    public ILocator Email => Page.Locator("#NewPart_VendorEmail");
    public ILocator Phone => Page.Locator("#NewPart_VendorPhone");
    public ILocator Notes => Page.Locator("#NewPart_Notes");
    public ILocator SpecRows => Page.Locator("#specRows > div");
    public ILocator SpecLabels => Page.Locator("#specRows input[name^='NewPart.SpecLabels']");
    public ILocator SpecValues => Page.Locator("#specRows input[name^='NewPart.SpecValues']");
    public ILocator AddSpecButton => Page.Locator("#addSpecRow");
    public ILocator SaveButton => Modal.GetByRole(AriaRole.Button, new() { Name = "Save Part" });
    public ILocator CancelButton => Modal.GetByRole(AriaRole.Button, new() { Name = "Cancel" });
    public ILocator CloseButton => Modal.Locator("button:has-text('\u2715')");
    public ILocator RemoveSpecButton(int index) => SpecRows.Nth(index).GetByRole(AriaRole.Button, new() { Name = "Remove" });

    public async Task GotoAsync(string query = "")
    {
        try
        {
            await Page.GotoAsync("/Products" + query, new() { WaitUntil = WaitUntilState.DOMContentLoaded });
        }
        catch (TimeoutException)
        {
            await Page.GotoAsync("/Products" + query, new() { WaitUntil = WaitUntilState.DOMContentLoaded });
        }
        await Assertions.Expect(Heading).ToBeVisibleAsync();
    }

    /// <summary>Types the term and presses the Search button (a normal GET form submit).</summary>
    public async Task SearchAsync(string term)
    {
        await SearchBox.FillAsync(term);
        await Page.RunAndWaitForNavigationAsync(
            async () => await SearchButton.ClickAsync(),
            new() { UrlRegex = new Regex(@"[?&]Search=", RegexOptions.IgnoreCase), WaitUntil = WaitUntilState.DOMContentLoaded });
    }

    public async Task<string[]> SkusAsync() =>
        (await PartRows.Locator("span.font-medium").AllTextContentsAsync()).ToArray();

    /// <summary>Label and value of each specification card, in order.</summary>
    public async Task<(string Label, string Value)[]> SpecsAsync()
    {
        var pairs = await SpecCards.EvaluateAllAsync<string[][]>(
            "els => els.map(e => [e.children[1].textContent.trim(), e.children[2].textContent.trim()])");
        return pairs.Select(p => (p[0], p[1])).ToArray();
    }

    public async Task<string[]> SpecIconsAsync() =>
        await SpecCards.EvaluateAllAsync<string[]>("els => els.map(e => e.children[0].textContent.trim())");

    public async Task OpenNewAsync()
    {
        await NewPartButton.ClickAsync();
        await Assertions.Expect(Modal).ToBeVisibleAsync();
    }

    public async Task OpenEditAsync()
    {
        await EditButton.ClickAsync();
        await Assertions.Expect(Modal).ToBeVisibleAsync();
    }

    /// <summary>Types the given values (null fields are left alone) and adds spec rows as needed.</summary>
    public async Task FillAsync(PartData d)
    {
        if (d.Sku is not null) await Sku.FillAsync(d.Sku);
        if (d.Name is not null) await Name.FillAsync(d.Name);
        if (d.Material is not null) await Material.FillAsync(d.Material);
        if (d.Category is not null) await Category.FillAsync(d.Category);
        if (d.VendorName is not null) await VendorName.FillAsync(d.VendorName);
        if (d.Contact is not null) await Contact.FillAsync(d.Contact);
        if (d.Email is not null) await Email.FillAsync(d.Email);
        if (d.Phone is not null) await Phone.FillAsync(d.Phone);
        if (d.Notes is not null) await Notes.FillAsync(d.Notes);
        await FillSpecsAsync(d.Specs);
    }

    public async Task FillSpecsAsync(IReadOnlyList<(string Label, string Value)> specs)
    {
        while (await SpecRows.CountAsync() < specs.Count) await AddSpecButton.ClickAsync();
        for (var i = 0; i < specs.Count; i++)
        {
            await SpecLabels.Nth(i).FillAsync(specs[i].Label);
            await SpecValues.Nth(i).FillAsync(specs[i].Value);
        }
    }

    /// <summary>The email box is type=email; tests that need the server rule switch the browser check off.</summary>
    public Task DisableBrowserValidationAsync() =>
        Page.EvaluateAsync("() => { document.getElementById('partForm').noValidate = true; }");

    /// <summary>Clicks Save Part, waits for the resulting page and reports the status of the POST (302 or 200).</summary>
    public async Task<SubmitResult> SubmitAsync()
    {
        int postStatus = 0;
        void OnResponse(object? sender, IResponse r)
        {
            if (r.Request.Method == "POST" && postStatus == 0) postStatus = r.Status;
        }
        Page.Response += OnResponse;
        try
        {
            await SaveButton.ScrollIntoViewIfNeededAsync();
            await Page.RunAndWaitForNavigationAsync(async () => await SaveButton.ClickAsync(), new() { WaitUntil = WaitUntilState.DOMContentLoaded });
        }
        finally
        {
            Page.Response -= OnResponse;
        }
        return new SubmitResult(postStatus, Page.Url);
    }

    /// <summary>Chooses a file in the photo control (it submits on change) and reports the POST status.</summary>
    public async Task<SubmitResult> UploadAsync(FilePayload file)
    {
        int postStatus = 0;
        void OnResponse(object? sender, IResponse r)
        {
            if (r.Request.Method == "POST" && postStatus == 0) postStatus = r.Status;
        }
        Page.Response += OnResponse;
        try
        {
            await Page.RunAndWaitForNavigationAsync(async () => await PhotoInput.SetInputFilesAsync(file));
        }
        finally
        {
            Page.Response -= OnResponse;
        }
        return new SubmitResult(postStatus, Page.Url);
    }

    public async Task<SubmitResult> RemovePhotoAsync()
    {
        int postStatus = 0;
        void OnResponse(object? sender, IResponse r)
        {
            if (r.Request.Method == "POST" && postStatus == 0) postStatus = r.Status;
        }
        Page.Response += OnResponse;
        try
        {
            await Page.RunAndWaitForNavigationAsync(async () => await RemovePhotoButton.ClickAsync());
        }
        finally
        {
            Page.Response -= OnResponse;
        }
        return new SubmitResult(postStatus, Page.Url);
    }

    /// <summary>Waits until the image matching the selector has really been decoded by the browser.</summary>
    public Task WaitForImageLoadedAsync(string selector) =>
        Page.WaitForFunctionAsync(
            "sel => { const i = document.querySelector(sel); return !!i && i.complete && i.naturalWidth > 0; }", selector);
}

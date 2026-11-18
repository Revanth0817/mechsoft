using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Microsoft.Playwright.NUnit;
using NUnit.Framework;
using NUnit.Framework.Interfaces;

namespace MechSoft.Web.UiTests.Fixtures;

/// <summary>
/// Base class of every browser test: fixed 1366x768 desktop viewport, database reset to TD-00 before each test,
/// screenshot attached on failure, helper to open a second, independent browser session (two users).
/// Pick the browser with the BROWSER environment variable (chromium by default, firefox, webkit).
/// </summary>
public abstract class UiTestBase : PageTest
{
    private readonly List<IBrowserContext> _extraContexts = new();

    public override BrowserNewContextOptions ContextOptions() => new()
    {
        BaseURL = TestConfig.BaseUrl,
        ViewportSize = new ViewportSize { Width = 1366, Height = 768 },
        IgnoreHTTPSErrors = true,
    };

    private static readonly string? TailwindContent = LoadScript("tailwind.js");
    private static readonly string? AlpineContent = LoadScript("alpine.js");

    private static string? LoadScript(string name)
    {
        try
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "MechSoft.sln"))) dir = dir.Parent;
            if (dir is not null)
            {
                var candidate = Path.Combine(dir.FullName, "tests", name);
                if (File.Exists(candidate)) return File.ReadAllText(candidate);
            }
        }
        catch { }
        return null;
    }

    private static async Task RouteCommonAsync(IBrowserContext ctx)
    {
        await ctx.RouteAsync("https://fonts.googleapis.com/**", route => route.AbortAsync());
        await ctx.RouteAsync("https://fonts.gstatic.com/**", route => route.AbortAsync());
        if (!string.IsNullOrEmpty(TailwindContent))
        {
            await ctx.RouteAsync("https://cdn.tailwindcss.com**", route =>
                route.FulfillAsync(new() { Status = 200, ContentType = "application/javascript", Body = TailwindContent }));
        }
        if (!string.IsNullOrEmpty(AlpineContent))
        {
            await ctx.RouteAsync("https://cdn.jsdelivr.net/**", route =>
                route.FulfillAsync(new() { Status = 200, ContentType = "application/javascript", Body = AlpineContent }));
        }
    }

    [SetUp]
    public async Task SetupBrowserAsync()
    {
        Page.SetDefaultNavigationTimeout(60000);
        Page.SetDefaultTimeout(45000);
        Assertions.SetDefaultExpectTimeout(30000);
        await RouteCommonAsync(Context);
        DbHelper.Reset();
    }

    /// <summary>A second browser session with its own cookies, as a second user.</summary>
    protected async Task<IPage> NewIsolatedPageAsync()
    {
        var ctx = await Browser.NewContextAsync(ContextOptions());
        _extraContexts.Add(ctx);
        await RouteCommonAsync(ctx);
        var page = await ctx.NewPageAsync();
        page.SetDefaultNavigationTimeout(60000);
        page.SetDefaultTimeout(45000);
        return page;
    }

    protected static string QueryOf(IPage page) => new Uri(page.Url).Query;

    [TearDown]
    public async Task CaptureFailureAndCloseExtraSessions()
    {
        if (TestContext.CurrentContext.Result.Outcome.Status == TestStatus.Failed)
        {
            try
            {
                var dir = Path.Combine(TestContext.CurrentContext.WorkDirectory, "artifacts");
                Directory.CreateDirectory(dir);
                var name = Regex.Replace(TestContext.CurrentContext.Test.Name, @"[^\w\-]+", "_");
                if (name.Length > 100) name = name[..100];
                var path = Path.Combine(dir, name + ".png");
                await Page.ScreenshotAsync(new PageScreenshotOptions { Path = path, FullPage = true });
                TestContext.AddTestAttachment(path, "Screenshot at failure");
            }
            catch (Exception) { /* the page may already be closed */ }
        }
        foreach (var ctx in _extraContexts)
        {
            try { await ctx.CloseAsync(); } catch (Exception) { }
        }
        _extraContexts.Clear();
    }
}

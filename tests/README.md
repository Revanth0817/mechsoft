# MechSoft Inventory + Product Details: test scripts

Three NUnit projects. Copy the whole `tests` folder next to `src` in the repository (so `MechSoft.sln` is above it).

| Project | What it tests | Needs | Speed |
|---|---|---|---|
| `MechSoft.Web.UiTests` | **Playwright, real browser.** Pages, text, buttons, dropdowns, pictures (photo and icons), search, filters, sorting, paging, dialog, forms, validation, two-user conflicts, plus raw HTTP "API" tests | SQL Server (LocalDB), Chromium | slow |
| `MechSoft.Infrastructure.Tests` | **Logic.** `PartService` rules on a real SQL Server database: search, trim, validation, email, versions, concurrency, ids, photos | SQL Server (LocalDB) | fast |
| `MechSoft.Web.Tests` | **Logic.** Page-model handlers with a mocked service: stock rules, 400/409 answers, photo type and size checks, "no Id/Stock/Status/Version on the form" | nothing | fastest |

`Shared/` holds the baseline data (TD-00), the search expectations (section 5.3) and the SQL helpers. It is compiled into the first two projects.

## One-time setup

```powershell
dotnet sln MechSoft.sln add tests/MechSoft.Web.UiTests tests/MechSoft.Infrastructure.Tests tests/MechSoft.Web.Tests
dotnet build tests/MechSoft.Web.UiTests
pwsh tests/MechSoft.Web.UiTests/bin/Debug/net8.0/playwright.ps1 install chromium firefox webkit
```

## Settings (environment variables, all optional)

| Variable | Default | Meaning |
|---|---|---|
| `MECHSOFT_BASE_URL` | `http://localhost:5069` | Site address. Use **http** only (an https redirect breaks the API tests). |
| `MECHSOFT_TEST_CONNECTION` | LocalDB `MechSoftInventory_UiTests` / `..._ServiceTests` | SQL Server of the **test** database. It is dropped and re-created at the start, so never point it at real data. |
| `MECHSOFT_START_SITE` | `1` | `1`: the tests start the site (`dotnet run`) on the test database. `0`: you start it yourself on a fresh test database. |
| `BROWSER` | `chromium` | `firefox` or `webkit` for the Smoke run on the other browsers. |

The browser tests need internet access: the layout loads Tailwind and Alpine from a CDN, and `hidden` modals depend on it.

## Commands

```powershell
# Fast feedback, every PR
dotnet test tests/MechSoft.Infrastructure.Tests
dotnet test tests/MechSoft.Web.Tests
dotnet test tests/MechSoft.Web.UiTests --filter "TestCategory=Smoke"

# Smoke on the other browsers
$env:BROWSER="firefox"; dotnet test tests/MechSoft.Web.UiTests --filter "TestCategory=Smoke"
$env:BROWSER="webkit";  dotnet test tests/MechSoft.Web.UiTests --filter "TestCategory=Smoke"

# Acceptance run for REQ-01 to REQ-07
dotnet test tests/MechSoft.Web.UiTests --filter "TestCategory=Req|TestCategory=Api"

# Full regression (nightly)
dotnet test tests/MechSoft.Web.UiTests --filter "TestCategory=Regression"

# Known defects, separate job so red does not block merges
dotnet test tests/MechSoft.Web.UiTests --filter "TestCategory=KnownGap"
```

Tests run one at a time on purpose (one database, one site). A failure saves a screenshot to `bin/.../artifacts/` and attaches it to the test result.

## Categories

`Smoke` fast core checks. `Req` acceptance checks for REQ-01..07. `Api` crafted HTTP requests (no browser). `Bulk` needs TD-01 (60 parts, loaded by the test itself). `KnownGap` tests that assert the **intended** behaviour of a defect in the design (DEF-04, 05, 06, 08, 09, 10, 12): **they are expected to fail until the defect is fixed**; a pass means it was fixed. `Regression` every browser test. `Service` and `Handler` are the logic projects.

Test names start with the design id (`AUT_INV_21_...`, `AUT_PD_18_...`, `AUT_SVC_..`, `AUT_HND_..`); the `Covers` property lists the TC/CL/PN/BVA ids.

## How the tests keep data clean

On start the database is dropped, the site migrates and seeds it, and the fixture checks that it equals TD-00 (10 parts, 781 units). It then snapshots `Parts` and `PartSpecs`. Before **every** test the snapshot is restored (test-created parts removed, baseline parts reset), so no test depends on another. Parts are never deleted from the baseline because purchase-order lines reference them; the "part deleted" test (TC-INV-055) therefore deletes a part it inserted itself.

## Where the code differs from the design document (tests follow the code)

| Topic | Document says | Code does | In the tests |
|---|---|---|---|
| Footer text | `Showing 1-10 of 10 items` | en dash: `Showing 1–10 of 10 items` | en dash asserted |
| Validation wording | `The Sku field is required.` | `{label} is required.` / `{label} must be {max} characters or fewer.` | matched case-insensitively, old wording also accepted |
| "Use latest values" hook | `.rl` | `.uselatest` | `.uselatest` |
| Save after a 409 | disabled (TC-INV-057) | stays enabled | separate `KnownGap` test `AUT_INV_21_Save_is_disabled...` |
| Test hooks | `data-testid` on Products page | none exist | locators use ids, input names, roles, visible text |
| Email validator | class `VendorEmailValidator` | private method in `PartService` | tested through `CreateAsync` (`AUT_SVC_06`) |

## Read this before the first run

I could not compile or run anything while writing these tests (no .NET SDK or NuGet in my sandbox). Every file was syntax-checked, and every selector, id, message and URL was checked against the code in your repository snapshot. Please expect to fix a few small things on the first build. Known points:

1. **Hidden code in the snapshot.** Your repository file only keeps signatures, so I could not see the `PartSaveDto` declaration, the exact text of the photo messages, or which namespaces the Infrastructure classes use. `Support/Dtos.cs` builds `PartSaveDto` by parameter name for that reason. Namespaces are in one `GlobalUsings.cs` per logic project (assumed `MechSoft.Infrastructure.Services`, `.Persistence`, `.Persistence.Seed`). The photo and conflict messages are taken from the design document.
2. **Constructors assumed**: `new PartService(ApplicationDbContext)`, `new IndexModel(IPartService)` for both pages, `DbInitializer.InitializeAsync(context, ILogger)`, handler `OnPostUpdateStockAsync(string id, string? version, int stock, StockStatus status, CancellationToken)`.
3. **Tests that may fail on day one by design** (the document is the contract): missing/non-numeric `version` on Products `Update` must be HTTP 400 (`AUT_PD_21`), Inventory 400 body text, `AUT_PD_12/13` extra form fields ignored.
4. `Microsoft.Playwright.NUnit` brings NUnit in transitively. If restore reports a version clash, add an explicit `NUnit` reference matching it.
5. Special characters such as the `·` in `N·m` are matched with a wildcard on purpose, because I could not see the seed bytes.

## Not covered

Dashboard beyond the stock tile and attention list, the other modules (Projects, Purchase Orders, Billing...), mobile layout, accessibility scans, and load tests.

using MechSoft.Tests.Shared;

namespace MechSoft.Web.UiTests.Fixtures;

/// <summary>
/// Environment variables:
///   MECHSOFT_BASE_URL         site address, default http://localhost:5069 (use http, not https, so no redirect happens)
///   MECHSOFT_TEST_CONNECTION  SQL Server connection string of the TEST database (default: LocalDB, database MechSoftInventory_UiTests)
///   MECHSOFT_START_SITE       1 (default): the fixture drops the test database and starts the site itself.
///                             0: the site is already running against a fresh test database.
/// </summary>
public static class TestConfig
{
    public static string BaseUrl =>
        (Environment.GetEnvironmentVariable("MECHSOFT_BASE_URL") ?? "http://localhost:5069").TrimEnd('/');

    public static string ConnectionString =>
        Environment.GetEnvironmentVariable("MECHSOFT_TEST_CONNECTION") ?? BaselineDb.DefaultConnection("MechSoftInventory_UiTests");

    public static bool StartSite => Environment.GetEnvironmentVariable("MECHSOFT_START_SITE") != "0";
}

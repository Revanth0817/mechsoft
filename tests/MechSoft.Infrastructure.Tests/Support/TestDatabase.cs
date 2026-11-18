using MechSoft.Tests.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace MechSoft.Infrastructure.Tests;

/// <summary>
/// Creates the test database once (migrations + the application's own seed), checks it is the TD-00 baseline and snapshots it.
/// Connection: MECHSOFT_TEST_CONNECTION, otherwise LocalDB database MechSoftInventory_ServiceTests (it is dropped at the start).
/// Docker/CI: MECHSOFT_TEST_CONNECTION="Server=localhost,1433;Database=MechSoftServiceTests;User Id=sa;Password=...;TrustServerCertificate=True".
/// </summary>
[SetUpFixture]
public class TestDatabase
{
    public static string ConnectionString =>
        Environment.GetEnvironmentVariable("MECHSOFT_TEST_CONNECTION") ?? BaselineDb.DefaultConnection("MechSoftInventory_ServiceTests");

    public static ApplicationDbContext NewContext() =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(ConnectionString).Options);

    [OneTimeSetUp]
    public async Task CreateAndSeedAsync()
    {
        BaselineDb.DropDatabase(ConnectionString);
        await using (var ctx = NewContext())
        {
            await ctx.Database.MigrateAsync();
            await DbInitializer.InitializeAsync(ctx, NullLogger.Instance);
        }
        BaselineDb.VerifyBaseline(ConnectionString);
        BaselineDb.Snapshot(ConnectionString);
    }
}

/// <summary>Resets the data to TD-00 before every test and gives each test its own context and service.</summary>
public abstract class ServiceTestBase
{
    protected ApplicationDbContext Ctx = null!;
    protected PartService Svc = null!;
    protected static string Cs => TestDatabase.ConnectionString;

    [SetUp]
    public void ResetAndCreateService()
    {
        BaselineDb.Reset(Cs);
        Ctx = TestDatabase.NewContext();
        Svc = new PartService(Ctx);
    }

    [TearDown]
    public void DisposeContext() => Ctx.Dispose();
}

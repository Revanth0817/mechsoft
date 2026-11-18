using System.Diagnostics;
using System.Text;
using MechSoft.Tests.Shared;
using NUnit.Framework;

namespace MechSoft.Web.UiTests;

/// <summary>
/// Runs once for the whole assembly: starts the site on a fresh test database (unless MECHSOFT_START_SITE=0),
/// waits until it answers, checks that the data is the TD-00 baseline and takes the snapshot used by DbHelper.Reset().
/// It sits in the root namespace, so it applies to every test namespace below it.
/// </summary>
[SetUpFixture]
public class SiteFixture
{
    private Process? _site;
    private readonly StringBuilder _log = new();

    [OneTimeSetUp]
    public async Task StartAsync()
    {
        var cs = Fixtures.TestConfig.ConnectionString;
        if (Fixtures.TestConfig.StartSite)
        {
            FreePortIfOccupied(5069);
            BaselineDb.DropDatabase(cs);
            StartSite(cs);
        }
        await WaitForSiteAsync(cs);
        BaselineDb.VerifyBaseline(cs);
        BaselineDb.Snapshot(cs);
    }

    [OneTimeTearDown]
    public void Stop()
    {
        try
        {
            if (_site is { HasExited: false }) _site.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException) { }
        _site?.Dispose();
        FreePortIfOccupied(5069);
    }

    private void StartSite(string cs)
    {
        var root = FindRepoRoot();
        var web = Path.Combine(root, "src", "MechSoft.Web");
        var psi = new ProcessStartInfo("dotnet", $"run --project \"{web}\" --no-build --no-launch-profile --urls {Fixtures.TestConfig.BaseUrl}")
        {
            WorkingDirectory = root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        psi.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        psi.Environment["ConnectionStrings__DefaultConnection"] = cs;
        psi.Environment["DOTNET_NOLOGO"] = "1";
        _site = Process.Start(psi) ?? throw new InvalidOperationException("Could not start 'dotnet run'.");
        _site.OutputDataReceived += (_, e) => { if (e.Data is not null) lock (_log) _log.AppendLine(e.Data); };
        _site.ErrorDataReceived += (_, e) => { if (e.Data is not null) lock (_log) _log.AppendLine(e.Data); };
        _site.BeginOutputReadLine();
        _site.BeginErrorReadLine();
    }

    private async Task WaitForSiteAsync(string cs)
    {
        using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(10) };
        var deadline = DateTime.UtcNow.AddMinutes(4);
        while (DateTime.UtcNow < deadline)
        {
            if (_site is { HasExited: true })
                throw new InvalidOperationException("The site stopped while starting.\n" + Tail());
            try
            {
                var res = await http.GetAsync(Fixtures.TestConfig.BaseUrl + "/Inventory");
                if ((int)res.StatusCode == 200)
                {
                    try
                    {
                        if (BaselineDb.Count(cs) >= 10) return;
                    }
                    catch (Exception) { }
                }
                if ((int)res.StatusCode is 301 or 302 or 307 or 308)
                    throw new InvalidOperationException(
                        "The site redirects (probably http to https). Run it on http only: --urls " + Fixtures.TestConfig.BaseUrl);
            }
            catch (HttpRequestException) { }
            catch (TaskCanceledException) { }
            await Task.Delay(1000);
        }
        throw new TimeoutException("The site did not answer within 4 minutes.\n" + Tail());
    }

    private static void FreePortIfOccupied(int port)
    {
        try
        {
            var psi = new ProcessStartInfo("powershell", $"-NoProfile -Command \"Get-NetTCPConnection -LocalPort {port} -ErrorAction SilentlyContinue | Select-Object -ExpandProperty OwningProcess -Unique | ForEach-Object {{ Stop-Process -Id $_ -Force -ErrorAction SilentlyContinue }}\"")
            {
                CreateNoWindow = true,
                UseShellExecute = false,
            };
            using var p = Process.Start(psi);
            p?.WaitForExit(3000);
        }
        catch { }
    }

    private string Tail()
    {
        lock (_log)
        {
            var s = _log.ToString();
            return s.Length > 4000 ? s[^4000..] : s;
        }
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "MechSoft.sln"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("MechSoft.sln was not found above " + AppContext.BaseDirectory);
    }
}

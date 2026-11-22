using System.Text.Json;
using MindAttic.Launcher.Models;
using MindAttic.Launcher.Services;
using NUnit.Framework;

namespace MindAttic.Launcher.Tests;

/// <summary>M.LNCH-T136 (Azure menu, kickstart.ps1) and M.LNCH-T137 (Azure SQL backup): the parts that need no Azure.</summary>
[TestFixture]
public sealed class AzureTests
{
    private const string AppsJson =
        """[{"name":"cursory","state":"Running","rg":"MyApps","url":"https://cursory.azurewebsites.net","database":null},""" +
        """{"name":"mindattic-gadfly","state":"Running","rg":"rg","url":"https://mindattic-gadfly.azurewebsites.net","database":{"server":"sql-a","fqdn":"sql-a.database.windows.net","name":"Gadfly","status":"Paused","sku":"GP_S_Gen5_1"}}]""";

    [Test]
    public void ParseApps_reads_kickstarts_json_list()
    {
        var apps = KickstartService.ParseApps("WARNING: something\n" + AppsJson + "\n");
        Assert.Multiple(() =>
        {
            Assert.That(apps.Select(a => a.Name), Is.EqualTo(new[] { "cursory", "mindattic-gadfly" }));
            Assert.That(apps[0].Database, Is.Null);
            Assert.That(apps[1].Database!.Name, Is.EqualTo("Gadfly"));
            Assert.That(apps[1].Database!.Status, Is.EqualTo("Paused"));
            Assert.That(apps[1].Url, Is.EqualTo("https://mindattic-gadfly.azurewebsites.net"));
        });
    }

    [Test]
    public void ParseDatabases_reads_a_wake_result_and_a_single_unrolled_object()
    {
        const string one = """{"server":"sql-a","fqdn":"sql-a.database.windows.net","name":"Gadfly","status":"Paused","sku":"x","result":"online (40s)","online":true}""";
        var dbs = KickstartService.ParseDatabases(one);
        Assert.That(dbs.Single().Online, Is.True);
        Assert.That(dbs.Single().Fqdn, Is.EqualTo("sql-a.database.windows.net"));
    }

    [Test]
    public void Empty_output_parses_as_an_empty_list() =>
        Assert.That(KickstartService.ParseDatabases(""), Is.Empty);

    [Test]
    public void ExtractUrls_takes_the_lines_after_Open()
    {
        string[] lines = ["mindattic-gadfly: waking https://x", "  app: up", "", "Open:", "https://a.azurewebsites.net", "https://b.azurewebsites.net"];
        Assert.That(KickstartService.ExtractUrls(lines), Is.EqualTo(new[] { "https://a.azurewebsites.net", "https://b.azurewebsites.net" }));
    }

    [Test]
    public void A_missing_script_is_an_error_not_an_exception()
    {
        var k = new KickstartService(@"Z:\nope\kickstart.ps1", (_, _, _) => throw new InvalidOperationException("must not run"));
        var (apps, error) = k.ListApps();
        Assert.Multiple(() => { Assert.That(apps, Is.Null); Assert.That(error, Does.Contain("not found")); });
    }

    [Test]
    public void WakeDatabases_passes_names_timeout_and_json()
    {
        var script = Path.GetTempFileName();
        try
        {
            IReadOnlyList<string>? seen = null;
            var k = new KickstartService(script, (args, _, _) => { seen = args; return (0, "[]", ""); });
            k.WakeDatabases(["A", "B"], 90);
            Assert.That(seen, Is.EqualTo(new[] { "-Database", "A,B", "-TimeoutSeconds", "90", "-Json" }));
        }
        finally { File.Delete(script); }
    }

    [Test]
    public void Export_file_lands_under_Databases_server_db_sql() =>
        Assert.That(AzureSqlExportService.ResolveExportFilePath(@"R:\B\2026-11-21", "sql-a", "Gadfly"),
            Is.EqualTo(@"R:\B\2026-11-21\Databases\sql-a\Gadfly.sql"));

    [TestCase("INSERT [dbo].[T] ([a]) VALUES (1)", false)]
    [TestCase("SET IDENTITY_INSERT [dbo].[T] ON", false)]
    [TestCase("CREATE TABLE [dbo].[T]([a] int)", true)]
    [TestCase("ALTER TABLE [dbo].[T] ADD CONSTRAINT ...", true)]
    public void Row_inserts_share_a_batch_and_everything_else_gets_GO(string statement, bool go) =>
        Assert.That(AzureSqlExportService.NeedsBatchSeparator(statement), Is.EqualTo(go));

    [Test]
    public void ProjectFor_prefers_a_listed_database_then_matches_by_name()
    {
        var settings = new AppSettings
        {
            Projects =
            [
                new Project { Name = "MindAttic.Gadfly", Path = "x" },
                new Project { Name = "MindAttic.Tutor", Path = "y", Databases = ["TutorAuth"] },
                new Project { Name = "MindAttic.Tickets", Path = "z" },
            ]
        };
        Assert.Multiple(() =>
        {
            Assert.That(AzureSqlExportService.ProjectFor("Gadfly", settings), Is.EqualTo("MindAttic.Gadfly"));
            Assert.That(AzureSqlExportService.ProjectFor("tutorauth", settings), Is.EqualTo("MindAttic.Tutor"));
            Assert.That(AzureSqlExportService.ProjectFor("MindAttic.Tickets", settings), Is.EqualTo("MindAttic.Tickets"));
            Assert.That(AzureSqlExportService.ProjectFor("Prose", settings), Is.Null);
        });
    }

    [Test]
    public void Export_reports_a_database_that_is_not_on_Azure_without_exporting()
    {
        var script = Path.GetTempFileName();
        try
        {
            var k = new KickstartService(script, (_, _, _) => (0, """[{"server":null,"fqdn":null,"name":"Ghost","status":"missing","sku":null,"result":"no Azure SQL database by that name","online":false}]""", ""));
            var exported = 0;
            var results = new AzureSqlExportService(k, (_, _, _, _) => { exported++; throw new InvalidOperationException(); })
                .Export(["Ghost"], Path.GetTempPath());
            Assert.Multiple(() =>
            {
                Assert.That(exported, Is.Zero);
                Assert.That(results.Single().Ok, Is.False);
            });
        }
        finally { File.Delete(script); }
    }

    [Test]
    public void The_retired_local_SQL_Server_keys_are_dropped_from_settings()
    {
        var settings = JsonSerializer.Deserialize<AppSettings>(
            """{"backupSqlInstances":["localhost"],"backupSqlLoginTimeoutSeconds":60,"mobile":{},"projects":[{"name":"P","path":"x","sqlServer":null,"mobileEnabled":null}]}""",
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        Assert.Multiple(() =>
        {
            Assert.That(SettingsStore.DropRetiredKeys(settings), Is.True);
            Assert.That(settings.Extra!.Keys, Is.EqualTo(new[] { "mobile" }));
            Assert.That(settings.Projects[0].Extra!.Keys, Is.EqualTo(new[] { "mobileEnabled" }));
            Assert.That(SettingsStore.DropRetiredKeys(settings), Is.False);
        });
    }
}

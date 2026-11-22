using MindAttic.Launcher.Commands;
using MindAttic.Launcher.Models;
using MindAttic.Launcher.Services;
using NUnit.Framework;

namespace MindAttic.Launcher.Tests;

[TestFixture]
public sealed class BackupRestoreCommandTests
{
    private string temp = "";

    [SetUp]
    public void SetUp()
    {
        temp = Path.Combine(Path.GetTempPath(), "MindAtticBackupRestoreCmdTests", TestContext.CurrentContext.Test.ID);
        Directory.CreateDirectory(temp);
    }

    [TearDown]
    public void TearDown()
    {
        try { if (Directory.Exists(temp)) Directory.Delete(temp, recursive: true); }
        catch { /* best-effort cleanup */ }
    }

    // ---- backup ----

    private static BackupCommand.Deps BackupDeps(
        bool files = true, bool appData = true, bool[]? sql = null, bool[]? sqlite = null,
        IReadOnlyList<string>? folders = null, Action<string>? delete = null, AppSettings? settings = null,
        AzureUploadResult? upload = null, List<string>? order = null) =>
        new(
            @"R:\Backup",
            () => @"R:\Backup\2026-01-01",
            t => { order?.Add("files"); return new BackupResult(files, files ? 0 : 8, TimeSpan.Zero, t, 10); },
            t => { order?.Add("appdata"); return new AppDataBackupResult(appData, t, 5, TimeSpan.Zero); },
            () => settings ?? WithDatabases("Db"),
            (names, t, _) =>
            {
                order?.Add("azure:" + string.Join(",", names));
                return (sql ?? []).Select((ok, i) => new AzureSqlExportResult("srv", $"db{i}", ok, TimeSpan.Zero, "f")).ToList();
            },
            (_, t) => { order?.Add("sqlite"); return (sqlite ?? []).Select((ok, i) => new SqliteBackupResult($"p{i}", $"f{i}.db", ok, ok ? 0 : 1, TimeSpan.Zero, "f")).ToList(); },
            _ => folders ?? [],
            delete ?? (_ => { }),
            (folder, prefix, _) => { order?.Add($"upload:{prefix}:{folder}"); return upload ?? new AzureUploadResult(true, false, "ok"); });

    private static AppSettings WithDatabases(params string[] databases)
    {
        var settings = new AppSettings();
        settings.Projects.Add(new Project { Name = "P", Path = @"D:\P", Databases = [.. databases] });
        return settings;
    }

    [Test]
    public void Backup_exports_azure_sql_first_the_file_copy_late_and_the_upload_last()
    {
        var order = new List<string>();
        Assert.That(BackupCommand.Run(null, BackupDeps(order: order)), Is.EqualTo(0));
        Assert.That(order, Is.EqualTo(new[]
        {
            "azure:Db", "sqlite", "appdata", "files", @"upload:2026-01-01:R:\Backup\2026-01-01\Databases"
        }));
    }

    // ---- M.LNCH-T137: the databases are on Azure SQL; only what the projects list is exported ----

    [Test]
    public void Backup_exports_every_listed_database_once_across_projects()
    {
        var order = new List<string>();
        var settings = WithDatabases("Gadfly", "Prose");
        settings.Projects.Add(new Project { Name = "Q", Path = @"D:\Q", Databases = ["prose", " ", "ThinkTank"] });
        BackupCommand.Run(null, BackupDeps(order: order, settings: settings));
        Assert.That(order[0], Is.EqualTo("azure:Gadfly,Prose,ThinkTank"));
    }

    [Test]
    public void Backup_with_no_listed_database_skips_the_azure_step_and_succeeds()
    {
        var order = new List<string>();
        Assert.That(BackupCommand.Run(null, BackupDeps(order: order, settings: new AppSettings())), Is.EqualTo(0));
        Assert.That(order.Where(o => o.StartsWith("azure:")), Is.Empty);
        Assert.That(order, Does.Contain("files"));
    }

    [Test]
    public void Backup_returns_1_when_the_azure_step_throws_but_still_runs_the_rest()
    {
        var order = new List<string>();
        var deps = BackupDeps(order: order) with { ExportAzureSql = (_, _, _) => throw new InvalidOperationException("az not signed in") };
        Assert.That(BackupCommand.Run(null, deps), Is.EqualTo(1));
        Assert.That(order, Does.Contain("files"));
    }

    [Test]
    public void Backup_returns_1_when_the_upload_fails_and_still_prunes_locally()
    {
        var deleted = new List<string>();
        var deps = BackupDeps(upload: new AzureUploadResult(false, false, "no az"),
            folders: [@"R:\Backup\2026-01-02", @"R:\Backup\2026-01-01"], delete: deleted.Add);
        Assert.That(BackupCommand.Run(1, deps), Is.EqualTo(1));
        Assert.That(deleted, Is.EqualTo(new[] { @"R:\Backup\2026-01-01" }));
    }

    [Test]
    public void Backup_survives_a_step_that_throws()
    {
        var order = new List<string>();
        var deps = BackupDeps(order: order) with { ZipAppData = _ => throw new IOException("locked") };
        Assert.That(BackupCommand.Run(null, deps), Is.EqualTo(1));
        Assert.That(order, Does.Contain("files"));
        Assert.That(order.Last(), Does.StartWith("upload:"));
    }

    [Test]
    public void Backup_returns_1_when_the_target_folder_cannot_be_resolved()
    {
        var deps = BackupDeps() with { ResolveTargetFolder = () => throw new InvalidOperationException("no free folder") };
        Assert.That(BackupCommand.Run(null, deps), Is.EqualTo(1));
    }

    [Test]
    public void Backup_returns_0_when_everything_succeeds()
    {
        Assert.That(BackupCommand.Run(null, BackupDeps(sql: [true, true], sqlite: [true])), Is.EqualTo(0));
    }

    [Test]
    public void Backup_returns_1_when_files_fail() =>
        Assert.That(BackupCommand.Run(null, BackupDeps(files: false)), Is.EqualTo(1));

    [Test]
    public void Backup_returns_1_when_appdata_fails() =>
        Assert.That(BackupCommand.Run(null, BackupDeps(appData: false)), Is.EqualTo(1));

    [Test]
    public void Backup_returns_1_when_any_sql_database_fails() =>
        Assert.That(BackupCommand.Run(null, BackupDeps(sql: [true, false])), Is.EqualTo(1));

    [Test]
    public void Backup_returns_1_when_any_sqlite_database_fails() =>
        Assert.That(BackupCommand.Run(null, BackupDeps(sqlite: [true, false])), Is.EqualTo(1));

    [Test]
    public void Keep_prunes_only_the_stale_dated_folders()
    {
        string[] folders = [@"R:\Backup\2026-01-03", @"R:\Backup\2026-01-02", @"R:\Backup\2026-01-01", @"R:\Backup\notes"];
        var deleted = new List<string>();
        var code = BackupCommand.Run(2, BackupDeps(folders: folders, delete: deleted.Add));
        Assert.That(code, Is.EqualTo(0));
        Assert.That(deleted, Is.EqualTo(new[] { @"R:\Backup\2026-01-01" }));
    }

    [Test]
    public void Keep_continues_when_a_delete_fails()
    {
        string[] folders = [@"R:\Backup\2026-01-03", @"R:\Backup\2026-01-02", @"R:\Backup\2026-01-01"];
        var attempted = new List<string>();
        var code = BackupCommand.Run(1, BackupDeps(folders: folders, delete: f =>
        {
            attempted.Add(f);
            if (attempted.Count == 1) throw new IOException("locked");
        }));
        Assert.That(code, Is.EqualTo(0));
        Assert.That(attempted, Is.EquivalentTo(new[] { @"R:\Backup\2026-01-02", @"R:\Backup\2026-01-01" }));
    }

    [Test]
    public void Keep_does_not_prune_after_a_failed_backup()
    {
        var deleted = new List<string>();
        var code = BackupCommand.Run(0, BackupDeps(files: false, folders: [@"R:\Backup\2026-01-01"], delete: deleted.Add));
        Assert.That(code, Is.EqualTo(1));
        Assert.That(deleted, Is.Empty);
    }

    [Test]
    public void No_keep_option_prunes_nothing()
    {
        var deleted = new List<string>();
        BackupCommand.Run(null, BackupDeps(folders: [@"R:\Backup\2026-01-01"], delete: deleted.Add));
        Assert.That(deleted, Is.Empty);
    }

    [TestCase(0L, "0 B")]
    [TestCase(1023L, "1023 B")]
    [TestCase(1024L, "1.00 KB")]
    [TestCase(1024L * 1024 - 1, "1024.00 KB")]
    [TestCase(1024L * 1024, "1.00 MB")]
    [TestCase(1024L * 1024 * 1024 - 1, "1024.00 MB")]
    [TestCase(1024L * 1024 * 1024, "1.00 GB")]
    public void FormatBytes_switches_unit_at_each_boundary(long bytes, string expected) =>
        Assert.That(BackupCommand.FormatBytes(bytes).Replace(',', '.'), Is.EqualTo(expected));

    // ---- restore ----

    private sealed class RestoreRecorder
    {
        public readonly List<string> Zips = [];
        public readonly List<(string Project, string Db, string Dump)> Dumps = [];
    }

    private static RestoreCommand.Deps RestoreDeps(RestoreRecorder r, AppSettings? settings = null, bool ok = true) =>
        new(
            @"C:\AppData",
            zip => { r.Zips.Add(zip); return new AppDataBackupResult(ok, zip, 0, TimeSpan.Zero); },
            () => settings ?? new AppSettings(),
            (project, db, dump) => { r.Dumps.Add((project, db, dump)); return new SqliteRestoreResult(project, db, ok, ok ? 0 : 1, TimeSpan.Zero, dump); });

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase(@"Z:\definitely\not\here")]
    public void Restore_returns_2_for_a_missing_or_blank_from(string? from)
    {
        var r = new RestoreRecorder();
        Assert.That(RestoreCommand.Run(from, RestoreDeps(r)), Is.EqualTo(2));
        Assert.That(r.Zips, Is.Empty);
    }

    [Test]
    public void Restore_skips_appdata_when_the_zip_is_absent()
    {
        var r = new RestoreRecorder();
        Assert.That(RestoreCommand.Run(temp, RestoreDeps(r)), Is.EqualTo(0));
        Assert.That(r.Zips, Is.Empty);
    }

    [Test]
    public void Restore_restores_appdata_when_the_zip_is_present()
    {
        File.WriteAllText(Path.Combine(temp, AppDataBackupService.ZipFileName), "x");
        var r = new RestoreRecorder();
        Assert.That(RestoreCommand.Run(temp, RestoreDeps(r)), Is.EqualTo(0));
        Assert.That(r.Zips, Has.Count.EqualTo(1));
    }

    [Test]
    public void Restore_lists_azure_sql_exports_and_old_baks_but_not_the_sqlite_dumps_and_applies_none()
    {
        var dbs = Path.Combine(temp, AzureSqlExportService.DatabasesSubfolder);
        Directory.CreateDirectory(Path.Combine(dbs, "sql-srv"));
        Directory.CreateDirectory(Path.Combine(dbs, SqliteBackupService.SqliteSubfolder, "P"));
        File.WriteAllText(Path.Combine(dbs, "sql-srv", "Gadfly.sql"), "x");
        File.WriteAllText(Path.Combine(dbs, "Old.bak"), "x");
        File.WriteAllText(Path.Combine(dbs, SqliteBackupService.SqliteSubfolder, "P", "app.sql"), "x");
        Assert.That(RestoreCommand.FindAzureSqlExports(temp).Select(Path.GetFileName), Is.EqualTo(new[] { "Old.bak", "Gadfly.sql" }));
        var r = new RestoreRecorder();
        Assert.That(RestoreCommand.Run(temp, RestoreDeps(r)), Is.EqualTo(0));
    }

    [Test]
    public void Restore_matches_sqlite_dumps_to_roster_projects_case_insensitively_and_skips_unmatched()
    {
        var root = Path.Combine(temp, SqliteBackupService.DatabasesSubfolder, SqliteBackupService.SqliteSubfolder);
        Directory.CreateDirectory(Path.Combine(root, "MYPROJ"));
        Directory.CreateDirectory(Path.Combine(root, "Ghost"));
        File.WriteAllText(Path.Combine(root, "MYPROJ", "app.sql"), "x");
        File.WriteAllText(Path.Combine(root, "Ghost", "g.sql"), "x");
        var settings = new AppSettings
        {
            Projects = [new Project { Name = "MyProj", Path = @"D:\p\MyProj", SqliteDatabases = [@"D:\live\app.db"] }]
        };
        var r = new RestoreRecorder();
        Assert.That(RestoreCommand.Run(temp, RestoreDeps(r, settings)), Is.EqualTo(0));
        var dump = r.Dumps.Single();
        Assert.That(dump.Project, Is.EqualTo("MYPROJ"));
        Assert.That(dump.Db, Is.EqualTo(@"D:\live\app.db"));
        Assert.That(Path.GetFileName(dump.Dump), Is.EqualTo("app.sql"));
    }
}

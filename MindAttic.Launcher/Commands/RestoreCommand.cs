using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using MindAttic.Launcher.Models;
using MindAttic.Launcher.Services;
using Spectre.Console;
using Spectre.Console.Cli;

namespace MindAttic.Launcher.Commands;

/// <summary>
/// Out-of-menu restore subcommand. Reads a dated folder produced by <c>backup</c> (or the
/// interactive Backup menu) and restores AppData and every SQLite dump it finds. The databases
/// are on Azure SQL now (M.LNCH-T137; local SQL Server is retired, so there is no .bak and no
/// local instance to restore into): their <c>.sql</c> exports are listed with how to apply one by
/// hand, and never applied automatically, least of all to the live Azure database. Recovery onto an
/// already-cloned, already-running workspace, not a from-scratch bootstrap (see <c>bootstrap</c>).
/// </summary>
[SuppressMessage("Performance", "CA1812", Justification = "Instantiated by Spectre.Console.Cli")]
public sealed class RestoreCommand : Command<RestoreCommand.Settings>
{
    public sealed class Settings : CommandSettings
    {
        [CommandOption("--from <FOLDER>")]
        [Description("Dated backup folder to restore from (as produced by 'backup' or the Backup menu).")]
        public string? From { get; init; }
    }

    public override int Execute(CommandContext context, Settings settings)
    {
        return Run(settings.From, Deps.Live());
    }

    /// <summary>The restore services as delegates so tests never reach sqlite3 or the real AppData.</summary>
    public sealed record Deps(
        string AppDataTarget,
        Func<string, AppDataBackupResult> RestoreAppDataZip,
        Func<AppSettings> LoadSettings,
        Func<string, string, string, SqliteRestoreResult> RestoreDump)
    {
        public static Deps Live()
        {
            var appData = new AppDataBackupService();
            var sqlite = new SqliteRestoreService();
            return new Deps(
                appData.Source,
                zip => appData.Restore(zip, appData.Source),
                () => new SettingsStore().Load(),
                (project, dbFile, dump) => sqlite.RestoreOne(project, dbFile, dump));
        }
    }

    /// <summary>The exit code for a restore: 2 for a missing/blank --from, else 0 only if every part succeeded.</summary>
    public static int Run(string? from, Deps d)
    {
        if (string.IsNullOrWhiteSpace(from) || !Directory.Exists(from))
        {
            AnsiConsole.MarkupLine($"[red]--from folder not found: {Markup.Escape(from ?? "")}[/]");
            return 2;
        }
        var ok = RestoreAppData(from, d);
        ListAzureSqlExports(from);
        ok &= RestoreSqliteDatabases(from, d);
        return ok ? 0 : 1;
    }

    internal static bool RestoreAppData(string from) => RestoreAppData(from, Deps.Live());

    public static bool RestoreAppData(string from, Deps d)
    {
        var zipPath = Path.Combine(from, AppDataBackupService.ZipFileName);
        if (!File.Exists(zipPath))
        {
            AnsiConsole.MarkupLine("[white]AppData:[/] [grey50]no AppData.zip found — skipped[/]");
            return true;
        }

        var r = d.RestoreAppDataZip(zipPath);
        AnsiConsole.MarkupLine(r.Ok
            ? $"[white]AppData:[/] [green]restored[/] -> {Markup.Escape(d.AppDataTarget)}"
            : $"[white]AppData:[/] [red]FAILED[/] {Markup.Escape(r.Output)}");
        return r.Ok;
    }

    /// <summary>
    /// The Azure SQL exports in the folder (<c>Databases\&lt;server&gt;\&lt;db&gt;.sql</c>, everything under
    /// <c>Databases</c> but the SQLite dumps), never applied: an export goes into an empty database the
    /// person chooses, by hand. Also names any <c>.bak</c> left from before M.LNCH-T137, which needs a SQL Server
    /// this workspace no longer has.
    /// </summary>
    public static IReadOnlyList<string> FindAzureSqlExports(string from)
    {
        var root = Path.Combine(from, AzureSqlExportService.DatabasesSubfolder);
        if (!Directory.Exists(root)) return [];
        var sqlite = Path.Combine(root, SqliteBackupService.SqliteSubfolder) + Path.DirectorySeparatorChar;
        return Directory.GetFiles(root, "*.*", SearchOption.AllDirectories)
            .Where(f => f.EndsWith(".sql", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".bak", StringComparison.OrdinalIgnoreCase))
            .Where(f => !f.StartsWith(sqlite, StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static void ListAzureSqlExports(string from)
    {
        var files = FindAzureSqlExports(from);
        if (files.Count == 0) return;
        AnsiConsole.MarkupLine($"[white]Azure SQL:[/] [grey50]{files.Count} database export(s), not restored automatically:[/]");
        foreach (var f in files)
            AnsiConsole.MarkupLine(f.EndsWith(".bak", StringComparison.OrdinalIgnoreCase)
                ? $"  [grey50]{Markup.Escape(f)} (a pre-Azure .bak; needs a SQL Server to RESTORE into)[/]"
                : $"  [grey50]{Markup.Escape(f)}[/]");
        AnsiConsole.MarkupLine("  [grey50]Apply one to an empty database of your choice: sqlcmd -S <server> -d <empty db> -G -i <file>. Never into the live Azure database.[/]");
    }

    /// <summary>
    /// Matches each <c>{from}\Databases\SQLite\{project}\{db}.sql</c> dump against the current
    /// roster's configured SQLite file paths by project name, so the restore lands back at the
    /// live path the project actually reads from rather than the sanitized backup-folder path.
    /// A dump with no matching project in the current roster is reported and skipped — there's
    /// nowhere known to put it back.
    /// </summary>
    internal static bool RestoreSqliteDatabases(string from) => RestoreSqliteDatabases(from, Deps.Live());

    public static bool RestoreSqliteDatabases(string from, Deps d)
    {
        var sqliteRoot = Path.Combine(from, SqliteBackupService.DatabasesSubfolder, SqliteBackupService.SqliteSubfolder);
        if (!Directory.Exists(sqliteRoot)) return true;

        var settings = d.LoadSettings();
        var targets = SqliteBackupService.CollectTargets(settings);
        // A project can list several SQLite files; each dump is named after its file's stem, so match on
        // (project, stem) — keying on the project alone restored every dump over the project's first file.
        var byProject = targets
            .GroupBy(t => t.Project, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        var ok = true;
        foreach (var projectDir in Directory.GetDirectories(sqliteRoot))
        {
            var projectName = Path.GetFileName(projectDir);
            foreach (var dump in Directory.GetFiles(projectDir, "*.sql"))
            {
                string? dbFile = null;
                if (byProject.TryGetValue(projectName, out var projectDbs))
                {
                    var stem = Path.GetFileNameWithoutExtension(dump);
                    dbFile = projectDbs.FirstOrDefault(t => string.Equals(Path.GetFileNameWithoutExtension(t.DatabaseFile), stem, StringComparison.OrdinalIgnoreCase)).DatabaseFile
                        ?? (projectDbs.Count == 1 ? projectDbs[0].DatabaseFile : null);
                }
                if (dbFile is null)
                {
                    AnsiConsole.MarkupLine($"[white]{Markup.Escape(projectName)} ({Markup.Escape(Path.GetFileName(dump))}):[/] [yellow]no matching project in the current roster — skipped[/]");
                    continue;
                }

                var r = d.RestoreDump(projectName, dbFile, dump);
                ok &= r.Ok;
                AnsiConsole.MarkupLine(r.Ok
                    ? $"[white]{Markup.Escape(r.Project)}:[/] [green]restored[/] -> {Markup.Escape(r.DatabaseFile)} ({Format(r.Elapsed)})"
                    : $"[white]{Markup.Escape(r.Project)}:[/] [red]FAILED (exit {r.ExitCode})[/] {Markup.Escape(r.Output)}");
            }
        }
        return ok;
    }

    private static string Format(TimeSpan t) =>
        t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");
}

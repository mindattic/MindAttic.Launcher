using System.Diagnostics;
using Azure.Core;
using Azure.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.SqlServer.Management.Common;
using Microsoft.SqlServer.Management.Sdk.Sfc;
using Microsoft.SqlServer.Management.Smo;
using MindAttic.Launcher.Models;

namespace MindAttic.Launcher.Services;

/// <summary>One Azure SQL database's export outcome.</summary>
public sealed record AzureSqlExportResult(
    string Server, string Database, bool Ok, TimeSpan Elapsed, string ExportFile,
    long Bytes = 0, int Tables = 0, long InsertStatements = 0, string Output = "");

/// <summary>
/// The Launcher's database backup since local SQL Server was retired (M.LNCH-T137): each project's Azure SQL
/// database is exported to a <c>.sql</c> script, schema and data, at <c>{datedFolder}\Databases\{server}\{db}.sql</c>
/// (the same per-server layout the old <c>BACKUP DATABASE</c> step wrote <c>.bak</c> files into, so the blob upload
/// and the restore look in the same place). SMO writes the script, the way SSMS's "Generate Scripts" does (tables
/// with their keys, constraints, indexes and triggers, views, procedures, functions, sequences, then the rows as
/// INSERTs). It signs in with the signed-in az account's Entra token (no password anywhere) and renews it during a
/// long export. Each database is woken through kickstart.ps1 first, since a serverless one may be paused.
/// Read-only against Azure: it only SELECTs.
/// </summary>
public sealed class AzureSqlExportService
{
    public const string DatabasesSubfolder = SqliteBackupService.DatabasesSubfolder;

    /// <summary>Default for <see cref="AppSettings.BackupAzureSqlWakeTimeoutSeconds"/>.</summary>
    public const int DefaultWakeTimeoutSeconds = 180;

    public const string SqlResource = "https://database.windows.net/";

    /// <summary>Exports one database; replaceable so tests never reach Azure.</summary>
    public delegate AzureSqlExportResult Exporter(KickstartDatabase database, string targetFolder, Action<string>? progress, CancellationToken ct);

    private readonly KickstartService kickstart;
    private readonly Exporter export;

    public int WakeTimeoutSeconds { get; init; } = DefaultWakeTimeoutSeconds;

    public AzureSqlExportService() : this(new KickstartService(), null) { }

    public AzureSqlExportService(KickstartService kickstart, Exporter? exporter)
    {
        this.kickstart = kickstart;
        export = exporter ?? ExportOne;
    }

    /// <summary>
    /// The Azure SQL databases the projects list (<see cref="Project.Databases"/>), distinct, case-insensitively: what
    /// the nightly <c>backup</c> exports and what the Backup menu ticks by default.
    /// </summary>
    public static IReadOnlyList<string> CollectDatabaseNames(AppSettings settings, IReadOnlySet<string>? taggedFullNames = null) =>
        ProjectRoster.Sorted(settings, taggedFullNames)
            .SelectMany(p => p.Databases ?? [])
            .Where(d => !string.IsNullOrWhiteSpace(d))
            .Select(d => d.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    /// <summary>
    /// The project an Azure database belongs to: the one that lists it, else the one whose name (or the name after its
    /// first dot) is the database's name, the way kickstart.ps1 matches an app to its database. Null when none does.
    /// </summary>
    public static string? ProjectFor(string database, AppSettings settings)
    {
        var projects = settings.Projects ?? [];
        var listed = projects.FirstOrDefault(p => (p.Databases ?? []).Any(d => string.Equals(d?.Trim(), database, StringComparison.OrdinalIgnoreCase)));
        if (listed is not null) return listed.Name;
        return projects.FirstOrDefault(p =>
            string.Equals(p.Name, database, StringComparison.OrdinalIgnoreCase)
            || string.Equals(ShortName(p.Name), database, StringComparison.OrdinalIgnoreCase)
            || string.Equals(p.Name.Replace(".", "", StringComparison.Ordinal), database, StringComparison.OrdinalIgnoreCase))?.Name;
    }

    private static string ShortName(string name)
    {
        var dot = name.IndexOf('.');
        return dot >= 0 && dot < name.Length - 1 ? name[(dot + 1)..] : name;
    }

    /// <summary><c>{targetFolder}\Databases\{server}\{database}.sql</c>, both segments scrubbed of path-illegal characters.</summary>
    public static string ResolveExportFilePath(string targetFolder, string server, string database) =>
        Path.Combine(targetFolder, DatabasesSubfolder, SanitizeFileName(server), SanitizeFileName(database) + ".sql");

    private static string SanitizeFileName(string name)
    {
        var s = (name ?? "").Trim();
        foreach (var c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
        return string.IsNullOrEmpty(s) ? "database" : s;
    }

    /// <summary>
    /// Wakes the named databases through kickstart.ps1, then exports each one that answered, in order. A database that
    /// isn't on Azure, or didn't wake, is a failed result rather than an exception, so one never stops the rest.
    /// </summary>
    public IReadOnlyList<AzureSqlExportResult> Export(
        IReadOnlyList<string> databases, string targetFolder,
        Action<string>? progress = null, Action<AzureSqlExportResult>? onDone = null, CancellationToken ct = default)
    {
        var results = new List<AzureSqlExportResult>();
        if (databases.Count == 0) return results;

        progress?.Invoke($"Waking {string.Join(", ", databases)} (kickstart.ps1)…");
        var (woken, error) = kickstart.WakeDatabases(databases, WakeTimeoutSeconds, ct);
        if (woken is null)
        {
            foreach (var name in databases)
            {
                var r = new AzureSqlExportResult("?", name, false, TimeSpan.Zero, "", Output: $"could not wake or find it: {error}");
                results.Add(r);
                onDone?.Invoke(r);
            }
            return results;
        }

        foreach (var name in databases)
        {
            if (ct.IsCancellationRequested) break;
            var found = woken.Where(w => string.Equals(w.Name, name, StringComparison.OrdinalIgnoreCase)).ToList();
            if (found.Count == 0 || found.All(f => string.IsNullOrEmpty(f.Fqdn)))
            {
                var r = new AzureSqlExportResult("?", name, false, TimeSpan.Zero, "", Output: "no Azure SQL database by that name");
                results.Add(r);
                onDone?.Invoke(r);
                continue;
            }
            foreach (var db in found)
            {
                AzureSqlExportResult r;
                if (!db.Online)
                    r = new AzureSqlExportResult(db.Server ?? "?", db.Name, false, TimeSpan.Zero, "", Output: $"did not wake: {db.Result}");
                else
                {
                    progress?.Invoke($"Exporting {db.Server}/{db.Name}…");
                    try { r = export(db, targetFolder, progress, ct); }
                    catch (Exception ex) { r = new AzureSqlExportResult(db.Server ?? "?", db.Name, false, TimeSpan.Zero, "", Output: ex.Message); }
                }
                results.Add(r);
                onDone?.Invoke(r);
            }
        }
        return results;
    }

    /// <summary>The script's opening lines: what it is, where from, when, and how to apply it.</summary>
    public static string BuildHeader(string server, string database, DateTimeOffset when) =>
        $"""
        -- {database} on {server}.database.windows.net: schema and data, exported {when:yyyy-MM-dd HH:mm:ss zzz}
        -- by MindAttic.Launcher's backup (M.LNCH-T137). Apply it to an empty database, e.g.
        --   sqlcmd -S <server> -d <empty database> -G -i "{database}.sql"
        -- Never run it against the live Azure database.
        SET ANSI_NULLS ON
        GO
        SET QUOTED_IDENTIFIER ON
        GO

        """;

    /// <summary>
    /// A statement SMO hands back, and whether a <c>GO</c> follows it. Row INSERTs (and the IDENTITY_INSERT switches
    /// around them) run in one batch per table instead, so a big table isn't one batch per row.
    /// </summary>
    public static bool NeedsBatchSeparator(string statement)
    {
        var s = statement.TrimStart();
        return !(s.StartsWith("INSERT ", StringComparison.OrdinalIgnoreCase)
                 || s.StartsWith("SET IDENTITY_INSERT", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The SMO export of one woken database into its .sql file (written as .partial, renamed when complete).</summary>
    public static AzureSqlExportResult ExportOne(KickstartDatabase database, string targetFolder, Action<string>? progress, CancellationToken ct)
    {
        var server = database.Server ?? database.Fqdn!.Split('.')[0];
        var file = ResolveExportFilePath(targetFolder, server, database.Name);
        var partial = file + ".partial";
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var sw = Stopwatch.StartNew();
        var tables = 0;
        long inserts = 0;
        try
        {
            var token = new AzureCliToken();
            var cs = new SqlConnectionStringBuilder
            {
                DataSource = $"tcp:{database.Fqdn},1433",
                InitialCatalog = database.Name,
                Encrypt = SqlConnectionEncryptOption.Mandatory,
                ConnectTimeout = 60,
                ApplicationName = "MindAttic.Launcher backup"
            }.ConnectionString;
            using var sql = new SqlConnection(cs) { AccessToken = token.GetAccessToken() };
            var connection = new ServerConnection(sql, token) { StatementTimeout = 0 };
            var smo = new Server(connection);
            var db = smo.Databases[database.Name] ?? throw new InvalidOperationException($"SMO can't see database {database.Name}");

            // Fetch IsSystemObject with the collections, not one round trip per object.
            foreach (var t in new[] { typeof(Table), typeof(View), typeof(StoredProcedure), typeof(UserDefinedFunction) })
                smo.SetDefaultInitFields(t, "IsSystemObject");

            // Schemas first, on their own: SMO's dependency walker doesn't take them.
            var schemas = new List<Urn>();
            foreach (Schema s in db.Schemas) if (!s.IsSystemObject && s.Name != "dbo") schemas.Add(s.Urn);
            var urns = new List<Urn>();
            foreach (UserDefinedDataType t in db.UserDefinedDataTypes) urns.Add(t.Urn);
            foreach (UserDefinedTableType t in db.UserDefinedTableTypes) urns.Add(t.Urn);
            foreach (Sequence s in db.Sequences) urns.Add(s.Urn);
            foreach (Table t in db.Tables) if (!t.IsSystemObject) { urns.Add(t.Urn); tables++; }
            foreach (View v in db.Views) if (!v.IsSystemObject) urns.Add(v.Urn);
            foreach (UserDefinedFunction f in db.UserDefinedFunctions) if (!f.IsSystemObject) urns.Add(f.Urn);
            foreach (StoredProcedure p in db.StoredProcedures) if (!p.IsSystemObject) urns.Add(p.Urn);
            progress?.Invoke($"{database.Name}: scripting {schemas.Count + urns.Count} objects ({tables} tables) and their rows…");

            var scripter = new Scripter(smo)
            {
                Options = new ScriptingOptions
                {
                    ScriptSchema = true,
                    ScriptData = true,
                    WithDependencies = true,      // dependency order: a table before the view or FK that needs it
                    DriAll = true,                // keys, defaults, checks, foreign keys
                    Indexes = true,
                    Triggers = true,
                    ExtendedProperties = true,
                    IncludeHeaders = false,
                    ScriptBatchTerminator = false,
                    Encoding = System.Text.Encoding.UTF8
                }
            };

            using (var writer = new StreamWriter(partial, false, new System.Text.UTF8Encoding(false)))
            {
                writer.Write(BuildHeader(server, database.Name, DateTimeOffset.Now));
                if (schemas.Count > 0)
                {
                    var schemaScripter = new Scripter(smo) { Options = new ScriptingOptions { IncludeHeaders = false, ScriptBatchTerminator = false } };
                    foreach (var statement in schemaScripter.EnumScript(schemas.ToArray()))
                    {
                        writer.WriteLine(statement.TrimEnd());
                        writer.WriteLine("GO");
                    }
                }
                var inData = false;
                foreach (var statement in scripter.EnumScript(urns.ToArray()))
                {
                    ct.ThrowIfCancellationRequested();
                    var separate = NeedsBatchSeparator(statement);
                    if (separate && inData) { writer.WriteLine("GO"); inData = false; }
                    writer.WriteLine(statement.TrimEnd());
                    if (separate) writer.WriteLine("GO");
                    else
                    {
                        inData = true;
                        if (statement.TrimStart().StartsWith("INSERT ", StringComparison.OrdinalIgnoreCase)
                            && ++inserts % 50_000 == 0)
                            progress?.Invoke($"{database.Name}: {inserts:n0} rows scripted…");
                    }
                }
                if (inData) writer.WriteLine("GO");
            }

            File.Move(partial, file, overwrite: true);
            sw.Stop();
            return new AzureSqlExportResult(server, database.Name, true, sw.Elapsed, file, new FileInfo(file).Length, tables, inserts);
        }
        catch (Exception ex)
        {
            sw.Stop();
            try { if (File.Exists(partial)) File.Delete(partial); } catch { /* best-effort */ }
            var message = ex is OperationCanceledException ? "cancelled" : Flatten(ex);
            return new AzureSqlExportResult(server, database.Name, false, sw.Elapsed, file, 0, tables, inserts, message);
        }
    }

    private static string Flatten(Exception ex)
    {
        var parts = new List<string>();
        for (var e = ex; e is not null; e = e.InnerException) parts.Add(e.Message);
        var text = string.Join(" -> ", parts.Distinct());
        return text.Length <= 2000 ? text : text[^2000..];
    }

    /// <summary>
    /// The signed-in az account's token for Azure SQL, renewed by SMO when it nears expiry (an export can outlast the
    /// hour a token lives). No password or secret is stored anywhere.
    /// </summary>
    private sealed class AzureCliToken : IRenewableToken
    {
        private static readonly TokenRequestContext Request = new([SqlResource + ".default"]);
        private readonly AzureCliCredential credential = new(new AzureCliCredentialOptions { ProcessTimeout = TimeSpan.FromSeconds(60) });
        private AccessToken current;

        public DateTimeOffset TokenExpiry => current.ExpiresOn;
        public string Resource => SqlResource;
        public string Tenant => "";
        public string UserId => "";

        public string GetAccessToken()
        {
            if (current.Token is null || current.ExpiresOn < DateTimeOffset.UtcNow.AddMinutes(5))
                current = credential.GetToken(Request, CancellationToken.None);
            return current.Token!;
        }
    }
}

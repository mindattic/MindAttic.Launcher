using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using MindAttic.Launcher.Menus;
using MindAttic.Launcher.Services;
using Spectre.Console;
using Spectre.Console.Cli;

namespace MindAttic.Launcher.Commands;

/// <summary>
/// <c>azure kickstart [NAME|all]</c>: the Azure menu's Kickstart without the menu (M.LNCH-T136). No name lists every
/// web app with its state and its database's status (read-only); a name wakes that app (exact or unique partial
/// match), <c>all</c> wakes every one, each woken app's URL printed at the end.
/// </summary>
[SuppressMessage("Performance", "CA1812", Justification = "Instantiated by Spectre.Console.Cli")]
public sealed class AzureKickstartCommand : Command<AzureKickstartCommand.Settings>
{
    public sealed class Settings : CommandSettings
    {
        [CommandArgument(0, "[NAME]")]
        [Description("App to wake (exact or unique partial name), or 'all'. Omit to list the apps.")]
        public string? Name { get; init; }
    }

    public override int Execute(CommandContext context, Settings settings)
    {
        var kickstart = new KickstartService();
        if (string.IsNullOrWhiteSpace(settings.Name))
        {
            var (apps, error) = kickstart.ListApps();
            if (apps is null)
            {
                AnsiConsole.MarkupLine($"[red]{Markup.Escape(error ?? "kickstart failed")}[/]");
                return 1;
            }
            AnsiConsole.Write(AzureMenu.AppTable(apps));
            return 0;
        }

        var (code, _, wakeError) = kickstart.Wake(settings.Name.Trim(), AnsiConsole.WriteLine);
        if (code != 0) AnsiConsole.MarkupLine($"[red]{Markup.Escape(wakeError)}[/]");
        return code == 0 ? 0 : 1;
    }
}

/// <summary>
/// <c>azure export DB [DB...] --to FOLDER</c>: wakes the named Azure SQL databases and exports each to
/// <c>FOLDER\Databases\&lt;server&gt;\&lt;db&gt;.sql</c> (schema and data), exactly as the backup does (M.LNCH-T137).
/// Read-only against Azure.
/// </summary>
[SuppressMessage("Performance", "CA1812", Justification = "Instantiated by Spectre.Console.Cli")]
public sealed class AzureExportCommand : Command<AzureExportCommand.Settings>
{
    public sealed class Settings : CommandSettings
    {
        [CommandArgument(0, "<DATABASE>")]
        [Description("Azure SQL database name(s) to export.")]
        public string[] Databases { get; init; } = [];

        [CommandOption("--to <FOLDER>")]
        [Description("Folder to write Databases\\<server>\\<db>.sql under.")]
        public string? To { get; init; }
    }

    public override int Execute(CommandContext context, Settings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.To))
        {
            AnsiConsole.MarkupLine("[red]--to <FOLDER> is required.[/]");
            return 2;
        }
        var wake = new SettingsStore().Load().BackupAzureSqlWakeTimeoutSeconds;
        var results = new AzureSqlExportService { WakeTimeoutSeconds = wake }.Export(
            settings.Databases, settings.To,
            progress: m => AnsiConsole.MarkupLine($"[grey50]{Markup.Escape(m)}[/]"),
            onDone: r => AnsiConsole.MarkupLine(r.Ok
                ? $"[green]OK[/] {Markup.Escape(r.Database)}@{Markup.Escape(r.Server)}: {r.Tables} tables, {r.InsertStatements:n0} rows, {BackupCommand.FormatBytes(r.Bytes)} in {r.Elapsed.TotalSeconds:F0}s -> {Markup.Escape(r.ExportFile)}"
                : $"[red]FAILED[/] {Markup.Escape(r.Database)}@{Markup.Escape(r.Server)}: {Markup.Escape(r.Output)}"));
        return results.Count > 0 && results.All(r => r.Ok) ? 0 : 1;
    }
}

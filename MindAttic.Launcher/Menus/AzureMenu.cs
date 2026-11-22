using MindAttic.Launcher.Services;
using MindAttic.Launcher.Ui;
using Spectre.Console;

namespace MindAttic.Launcher.Menus;

/// <summary>
/// The Azure menu (M.LNCH-T136): one place for what the Launcher does with MindAttic's Azure resources. Each
/// action is one row in <see cref="Items"/> plus one case in <see cref="Run"/>, so a new Azure item is a two-line
/// addition. Its first item is Kickstart: every web app with its state and its database's status, then wake
/// one app or all of them, printing each woken app's URL (as /kickstart does, MAT-T167). Everything goes through
/// <c>mindattic-agent-standard\kickstart.ps1</c>, the one implementation of it.
/// </summary>
public sealed class AzureMenu(KickstartService kickstart)
{
    public AzureMenu() : this(new KickstartService()) { }

    internal static IReadOnlyList<MenuItem> Items { get; } =
    [
        new() { Name = "Kickstart", Description = "list every Azure web app and its database, then wake one or all of them (no more cold first visits)", Tag = "kickstart" },
    ];

    public void Run()
    {
        var resumeIndex = 0;
        while (true)
        {
            Screen.Header("Azure");
            var result = Menu.PromptWithKeys("Choose an Azure action:", Items, initialIndex: resumeIndex);
            resumeIndex = result.Index;
            if (result.Selected is null) return;

            switch (result.Selected.Tag)
            {
                case "kickstart": Kickstart(); break;
            }
        }
    }

    private void Kickstart()
    {
        Screen.Header("Azure", "Kickstart");
        if (!kickstart.ScriptExists)
        {
            Screen.Notice($"[red]kickstart.ps1 not found at {Markup.Escape(kickstart.ScriptPath)}[/]");
            Screen.PressAnyKey();
            return;
        }

        Screen.Working("Reading the Azure web apps and databases (az)…  Please wait.");
        var (apps, error) = kickstart.ListApps();
        Screen.Header("Azure", "Kickstart");
        if (apps is null)
        {
            Screen.Notice($"[red]Could not list the Azure web apps: {Markup.Escape(error ?? "")}[/]");
            Screen.Notice("[grey50]kickstart needs the Azure CLI signed in: az login[/]");
            Screen.PressAnyKey();
            return;
        }

        var table = AppTable(apps);
        Screen.Add(() => { AnsiConsole.Write(table); AnsiConsole.WriteLine(); });

        var items = new List<MenuItem>
        {
            new() { Name = "All apps", Description = $"wake all {apps.Count} apps and their databases", Tag = "all" }
        };
        items.AddRange(apps.Select(a => new MenuItem
        {
            Name = a.Name,
            Description = a.Database is { } db ? $"{a.State} · db {db.Name} {db.Status}" : $"{a.State} · no database",
            Tag = a.Name
        }));

        var choice = Menu.PromptWithKeys("Wake which app?", items);
        if (choice.Selected?.Tag is not string name) return;

        Screen.Header("Azure", "Kickstart", name);
        AnsiConsole.MarkupLine($"  [grey50]kickstart.ps1 {Markup.Escape(name)}: waits until each app and database answers (up to a few minutes each).[/]");
        AnsiConsole.WriteLine();
        var (code, urls, wakeError) = kickstart.Wake(name, line => AnsiConsole.WriteLine("  " + line));
        AnsiConsole.WriteLine();
        if (code != 0)
            AnsiConsole.MarkupLine($"  [red]kickstart failed (exit {code}): {Markup.Escape(wakeError)}[/]");
        else if (urls.Count > 0)
            AnsiConsole.MarkupLine($"  [green]{urls.Count} app(s) awake.[/]");
        Screen.PressAnyKey();
    }

    internal static Table AppTable(IReadOnlyList<KickstartApp> apps)
    {
        var table = new Table().Border(TableBorder.Rounded).AddColumns("App", "State", "URL", "Database", "Database status");
        foreach (var a in apps)
            table.AddRow(
                Markup.Escape(a.Name),
                a.State == "Running" ? "[green]Running[/]" : $"[yellow]{Markup.Escape(a.State ?? "?")}[/]",
                Markup.Escape(a.Url),
                a.Database is { } db ? Markup.Escape($"{db.Server}/{db.Name}") : "[grey50]none found[/]",
                a.Database is { } d ? StatusCell(d.Status) : "[grey50]-[/]");
        return table;
    }

    private static string StatusCell(string? status) => status switch
    {
        "Online" => "[green]Online[/]",
        "Paused" => "[yellow]Paused[/]",
        null => "[grey50]?[/]",
        _ => $"[yellow]{Markup.Escape(status)}[/]"
    };
}

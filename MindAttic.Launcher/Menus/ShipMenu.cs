using MindAttic.Launcher.Services;
using MindAttic.Launcher.Ui;
using Spectre.Console;

namespace MindAttic.Launcher.Menus;

/// <summary>
/// Main menu → Release &amp; Publish (M.LNCH-T251): the whole-workspace versions of a project's Release and Publish rows.
/// Release all runs <c>release-app.ps1 -All</c> (every deployable repo); Publish all runs MindAttic.Deploy over every
/// site and app. Each runs in its own tab; the Launcher only starts them.
/// </summary>
public sealed class ShipMenu(WindowsTerminalLauncher wt)
{
    public void Run()
    {
        var resumeIndex = 0;
        while (true)
        {
            var ship = ShipTargets.Load();
            var sites = ship.AllDeployEntries.Count(e => e.Mode == "site");
            var apps = ship.AllDeployEntries.Count(e => e.Mode == "app");
            var items = new List<MenuItem>
            {
                new() { Name = "Release all apps",           Description = $"build every deployable repo's Release into {SetupConfig.Current.ReleaseFolder}", Tag = "release" },
                new() { Name = "Release all (dry run)",      Description = "print what would be built and where; build nothing", Tag = "release-dry" },
                new() { Name = "Publish all sites and apps", Description = $"MindAttic.Deploy: {sites} site{(sites == 1 ? "" : "s")}, {apps} app{(apps == 1 ? "" : "s")}", Tag = "publish", SpacerBefore = true },
                new() { Name = "Publish one…",               Description = "pick a site or app from MindAttic.Deploy's list", Tag = "publish-one" },
            };

            Screen.Header("Release & Publish");
            var result = Menu.PromptWithKeys("Release locally or publish online:", items, initialIndex: resumeIndex);
            resumeIndex = result.Index;
            if (result.Selected is not { } sel) return;

            switch (sel.Tag)
            {
                case "release":
                case "release-dry":
                {
                    var dry = (string)sel.Tag == "release-dry";
                    if (ship.ReleaseCommand(null, dry) is not { } cmd)
                    {
                        Screen.Notice("[red]release-app.ps1 not found[/] [grey50](MindAttic.Agency/shared or mindattic-agent-standard/shared).[/]");
                        Screen.PressAnyKey();
                        break;
                    }
                    wt.Open(wt.BuildShipTab(dry ? "Release all [dry run]" : "Release all", ExePath.WorkspaceRoot, cmd));
                    Screen.Notice($"[green]{(dry ? "Release dry run" : "Release")} started[/] [grey50]for every deployable repo.[/]");
                    Thread.Sleep(800);
                    break;
                }

                case "publish":
                {
                    var dry = ProjectActionMenu.ConfirmOnline("Publish every site and app through MindAttic.Deploy?");
                    if (dry is null) break;
                    wt.Open(wt.BuildShipTab(dry.Value ? "Publish all [dry run]" : "Publish all", ship.DeployRepo, ship.PublishCommand(null, dry.Value)));
                    Screen.Notice($"[green]Publish all started[/]{(dry.Value ? " [grey50](dry run)[/]" : "")}");
                    Thread.Sleep(800);
                    break;
                }

                case "publish-one":
                    PublishOne(ship);
                    break;
            }
        }
    }

    private void PublishOne(ShipTargets ship)
    {
        var items = ship.AllDeployEntries
            .OrderBy(e => e.Mode).ThenBy(e => e.Slug, StringComparer.OrdinalIgnoreCase)
            .Select(e => new MenuItem { Name = e.Slug, Description = $"{e.Mode} · {e.SourceDir}", Tag = e })
            .ToList();
        if (items.Count == 0)
        {
            Screen.Notice($"[yellow]No sites or apps found[/] [grey50]in {Markup.Escape(Path.Combine(ship.DeployRepo, "projects.json"))}.[/]");
            Screen.PressAnyKey();
            return;
        }

        Screen.Header("Release & Publish", "Publish one");
        if (Menu.Prompt("Which site or app?", items)?.Tag is not ShipTargets.DeployEntry entry) return;
        var dry = ProjectActionMenu.ConfirmOnline($"Publish {entry.Slug} ({entry.Mode}) through MindAttic.Deploy?");
        if (dry is null) return;
        wt.Open(wt.BuildShipTab($"Publish {entry.Slug}{(dry.Value ? " [dry run]" : "")}", ship.DeployRepo, ship.PublishCommand(entry, dry.Value)));
        Screen.Notice($"[green]Publish started:[/] [cyan1]{Markup.Escape(entry.Slug)}[/]{(dry.Value ? " [grey50](dry run)[/]" : "")}");
        Thread.Sleep(800);
    }
}

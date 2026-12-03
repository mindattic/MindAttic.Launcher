using MindAttic.Launcher.Models;
using MindAttic.Launcher.Services;
using MindAttic.Launcher.Ui;
using Spectre.Console;

namespace MindAttic.Launcher.Menus;

public sealed class ProjectActionMenu(
    SettingsStore store,
    WindowsTerminalLauncher wt,
    Project project,
    AgentProvider provider)
{
    public void Run()
    {
        var resumeIndex = 0;
        while (true)
        {
            var settings = store.Load();
            var current = ProjectRoster.FindByName(settings, project.Name) ?? project;

            var hasCmd = !string.IsNullOrWhiteSpace(current.RunCommand);
            var items = new List<MenuItem>
            {
                new() { Name = "Start Editing", Description = $"open agent tab ({provider.Name})", Tag = "run" },
                new() { Name = "Run Command",   Description = hasCmd ? current.RunCommand! : "(none — configure in Settings)", Tag = "runcmd" },
                new() { Name = "Settings",      Description = "in MindAttic Vault: alias, description, color", Tag = "setup" },
            };

            Screen.Header(current.Name);
            var result = Menu.PromptWithKeys($"Choose an action for {Markup.Escape(current.Name)}:", items, initialIndex: resumeIndex);
            resumeIndex = result.Index;
            var sel = result.Selected;
            if (sel is null) return;

            switch (sel.Tag)
            {
                case "run":
                    if (!EnsureOnDisk(ref current)) break;
                    // Who this opens as was already decided for the whole session at Launcher startup
                    // (M.LNCH-T71): the tab just goes straight to that login, no question asked here.
                    Screen.Working();
                    ExePath.EnsureFresh();
                    wt.Open(wt.BuildAgentTab(current, provider, ExePath.Release));
                    Thread.Sleep(800);
                    return;

                case "runcmd":
                    if (string.IsNullOrWhiteSpace(current.RunCommand))
                    {
                        Screen.Notice("[yellow]No run command configured — use Settings to add one.[/]");
                        Screen.PressAnyKey();
                        break;
                    }
                    if (!EnsureOnDisk(ref current)) break;
                    wt.Open(wt.BuildRunCommandTab(current));
                    Screen.Notice($"[green]Started:[/] [cyan1]{Markup.Escape(current.Name)}[/] → {Markup.Escape(current.RunCommand!)}");
                    Thread.Sleep(800);
                    return;

                case "setup":
                    new ProjectSetupMenu(store, current.Name).Run();
                    break;
            }
        }
    }

    /// <summary>
    /// True when <paramref name="current"/> is on disk to start in. A roster repo that isn't on this machine yet is cloned
    /// first through clone-repo.ps1 (M.LNCH-T235), its output shown as it goes, and joins the roster; a failed clone, or a
    /// missing folder with no GitHub remote to clone from, is reported and nothing starts.
    /// </summary>
    private bool EnsureOnDisk(ref Project current)
    {
        if (Directory.Exists(current.Path) && !MissingRepoClone.NeedsClone(current.Path)) return true;
        if (!MissingRepoClone.CanClone(current))
        {
            Screen.Notice($"[red]Path not found:[/] [grey50]{Markup.Escape(current.Path)}[/]");
            Screen.PressAnyKey();
            return false;
        }

        Screen.Header(current.Name, "Cloning");
        AnsiConsole.MarkupLine($"  [cyan1]{Markup.Escape(current.Name)}[/] [grey50]is {MissingRepoClone.NotClonedNote}; cloning it to {Markup.Escape(current.Path)}…[/]");
        AnsiConsole.WriteLine();
        var error = MissingRepoClone.FromSettings(store.Load())
            .Clone(current, line => AnsiConsole.MarkupLine($"  [grey50]{Markup.Escape(line)}[/]"));
        if (error is not null)
        {
            Screen.Notice($"[red]Couldn't clone {Markup.Escape(current.Name)}:[/] [grey50]{Markup.Escape(error)}[/]");
            Screen.PressAnyKey();
            return false;
        }

        current = MissingRepoClone.Register(store, current);
        Screen.Notice($"[green]Cloned[/] [cyan1]{Markup.Escape(current.Name)}[/][grey50]; starting the CLI there.[/]");
        return true;
    }
}

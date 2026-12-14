using MindAttic.Launcher.Models;
using MindAttic.Launcher.Services;
using MindAttic.Launcher.Ui;
using Spectre.Console;

namespace MindAttic.Launcher.Menus;

public sealed class ProjectActionMenu(
    SettingsStore store,
    WindowsTerminalLauncher wt,
    Project project,
    AgentProvider provider,
    ShipTargets? ship = null)
{
    private readonly ShipTargets ship = ship ?? ShipTargets.Load();

    /// <summary>Tags a Publish row for one MindAttic.Deploy entry.</summary>
    private sealed record PublishTag(ShipTargets.DeployEntry Entry);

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
            };
            items.AddRange(ShipItems(current));
            items.Add(new() { Name = "Settings", Description = "in MindAttic Vault: alias, description, color", Tag = "setup", SpacerBefore = true });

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
                    if (!OpenAgent(current, prompt: null)) break;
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

                case "release":
                case "release-dry":
                {
                    if (!EnsureOnDisk(ref current)) break;
                    var dry = (string)sel.Tag! == "release-dry";
                    if (ship.ReleaseCommand(current.Name, dry) is not { } cmd)
                    {
                        Screen.Notice("[red]release-app.ps1 not found[/] [grey50](MindAttic.Agency/shared or mindattic-agent-standard/shared).[/]");
                        Screen.PressAnyKey();
                        break;
                    }
                    wt.Open(wt.BuildShipTab($"{current.TabTitle} [{(dry ? "release dry run" : "release")}]", current.Path, cmd, current.Name, current.TabColor, current.ColorScheme));
                    Screen.Notice($"[green]{(dry ? "Release dry run" : "Release")} started[/] for [cyan1]{Markup.Escape(current.Name)}[/] [grey50]→ {Markup.Escape(SetupConfig.Current.ReleaseAppFolder(current.Name))}[/]");
                    Thread.Sleep(800);
                    break;
                }

                case PublishTag pub:
                {
                    var mode = ConfirmOnline($"Publish {pub.Entry.Slug} ({pub.Entry.Mode}) through MindAttic.Deploy?");
                    if (mode is null) break;
                    wt.Open(wt.BuildShipTab($"{current.TabTitle} [publish {pub.Entry.Slug}{(mode.Value ? " dry run" : "")}]", ship.DeployRepo, ship.PublishCommand(pub.Entry, mode.Value), current.Name, current.TabColor, current.ColorScheme));
                    Screen.Notice($"[green]Publish started:[/] [cyan1]{Markup.Escape(pub.Entry.Slug)}[/]{(mode.Value ? " [grey50](dry run)[/]" : "")}");
                    Thread.Sleep(800);
                    break;
                }

                case "publish-mod":
                    if (!EnsureOnDisk(ref current)) break;
                    // The mod flow writes a changelog and reviews the README, so it runs in an agent: /publish (M.LNCH-T250).
                    if (!OpenAgent(current, prompt: "/publish")) break;
                    return;
            }
        }
    }

    /// <summary>
    /// Opens <paramref name="current"/>'s agent CLI. A Claude CLI on a per-CLI login goes through the engine when it's installed
    /// and running (M.LNCH-T260): <c>orchestrator start &lt;repo&gt; --account &lt;email&gt; --window</c> runs it under the engine's own
    /// TermHost, so it shows in Helm, and opens it as a tab in that login's own Windows Terminal window. Without the engine, for
    /// another provider, or on the global login (which the engine never starts on), it is the Launcher's own <c>host</c> tab as
    /// before. When the engine refuses, its reason is shown and the Launcher's own tab is offered instead. False when nothing opened.
    /// </summary>
    private bool OpenAgent(Project current, string? prompt)
    {
        Screen.Working();
        ExePath.EnsureFresh();
        var tab = wt.BuildAgentTab(current, provider, ExePath.Release, prompt: prompt);
        if (WindowsTerminalLauncher.IsClaude(provider) && PerCliEmail(tab.Command) is { } email && EngineClis.Available())
        {
            // UI or raw CLI (M.LNCH-T263): the engine path is the UI's (Helm, once it's split from Orchestrator); a raw CLI is
            // the Launcher's own tab, with no engine, TermHost or ChatHost in between, for steering by hand while the UI settles.
            var how = Menu.Prompt($"Open {Markup.Escape(current.Name)} in the UI or as a raw CLI?", new List<MenuItem>
            {
                new() { Name = "Raw CLI", Description = $"{provider.Name} in its own Windows Terminal tab on {email}, outside the engine", Tag = "raw" },
                new() { Name = "UI", Description = "through the engine (orchestrator start), shown in the dashboard", Tag = "ui" },
            });
            if (how?.Tag is not string mode) return false;
            if (mode == "raw")
            {
                wt.Open(tab);
                Thread.Sleep(800);
                return true;
            }
            Screen.Header(current.Name, "Starting");
            AnsiConsole.MarkupLine($"  [grey50]Starting {Markup.Escape(provider.Name)} in[/] [cyan1]{Markup.Escape(current.Name)}[/] [grey50]on {Markup.Escape(email)} through the engine…[/]");
            var started = EngineClis.Start(current.Name, provider.Key, email, prompt,
                line => AnsiConsole.MarkupLine($"  [grey50]{Markup.Escape(line)}[/]"));
            if (started.Started)
            {
                Thread.Sleep(800);
                return true;
            }
            if (started.Ran)
            {
                var choice = Menu.Prompt($"The engine didn't start it (exit {started.ExitCode}). Open it in a Launcher tab instead?", new List<MenuItem>
                {
                    new() { Name = "Open a Launcher tab", Description = "mindattic host, outside the engine", Tag = true },
                    new() { Name = "Cancel", Description = "open nothing", Tag = false },
                });
                if (choice?.Tag is not true) return false;
            }
        }
        wt.Open(tab);
        Thread.Sleep(800);
        return true;
    }

    /// <summary>The per-CLI login's email a Claude tab's <c>--config-dir</c> names (a <c>.claude-accounts\&lt;email&gt;</c> folder);
    /// null for the global login or no login named.</summary>
    internal static string? PerCliEmail(IReadOnlyList<string> command)
    {
        for (var i = 0; i < command.Count - 1; i++)
        {
            if (command[i] != "--config-dir") continue;
            var dir = command[i + 1].TrimEnd('\\', '/');
            var parent = Path.GetDirectoryName(dir);
            if (parent is null || !string.Equals(Path.GetFullPath(parent).TrimEnd('\\', '/'),
                    Path.GetFullPath(ClaudeAccountCatalog.DefaultAccountsRoot).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase))
                return null;
            var email = Path.GetFileName(dir);
            return email.Contains('@') ? email : null;
        }
        return null;
    }

    /// <summary>
    /// The Release and Publish rows this project offers (M.LNCH-T250), routed by what it is: an app releases locally
    /// (release-app.ps1), a site or hosted app publishes through MindAttic.Deploy, a mod publishes through /publish.
    /// </summary>
    private IEnumerable<MenuItem> ShipItems(Project current)
    {
        var first = true;
        MenuItem Row(string name, string description, object tag)
        {
            var row = new MenuItem { Name = name, Description = description, Tag = tag, SpacerBefore = first };
            first = false;
            return row;
        }

        if (ship.CanRelease(current))
        {
            var target = SetupConfig.Current.ReleaseAppFolder(current.Name);
            yield return Row("Release", $"build Release and deploy it to {target}", "release");
            yield return Row("Release (dry run)", "print what would be built and where; build nothing", "release-dry");
        }
        foreach (var entry in ship.DeployEntriesFor(current))
            yield return Row($"Publish {entry.Slug}", entry.Mode == "app" ? "push-to-deploy app through MindAttic.Deploy" : "upload the site through MindAttic.Deploy", new PublishTag(entry));
        if (ShipTargets.IsMod(current.Path))
            yield return Row("Publish mod", $"run /publish in a {provider.Name} tab: version, changelog, release, upload", "publish-mod");
    }

    /// <summary>Asks before anything goes online: true = dry run, false = for real, null = cancelled.</summary>
    internal static bool? ConfirmOnline(string question)
    {
        var sel = Menu.Prompt(question, new List<MenuItem>
        {
            new() { Name = "Dry run", Description = "preview only: nothing uploaded, committed or pushed", Tag = true },
            new() { Name = "Publish", Description = "put it online now", Tag = false },
        });
        return sel?.Tag as bool?;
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

using MindAttic.Launcher.Models;
using MindAttic.Launcher.Services;
using MindAttic.Launcher.Ui;
using Spectre.Console;

namespace MindAttic.Launcher.Menus;

public sealed class OpenProjectMenu(SettingsStore store, AgentProviderRegistry providers, WindowsTerminalLauncher wt, IReadOnlySet<string>? tagged = null)
{
    private const string GeneralPromptTag = "general";
    private const string SearchTag = "search";

    /// <summary>Tags a row that descends into a sub-level rather than opening a project.</summary>
    private sealed record GroupTag(string Segment);

    public void Run()
    {
        // Dot-named projects (MindAttic.*, GTFO.*) collapse into a group row;
        // picking one pushes its segment onto the path and redraws one level
        // deeper. Esc pops the path before it falls back to exiting the menu.
        var path = new List<string>();
        var indexStack = new Stack<int>();
        var resumeIndex = 0;

        while (true)
        {
            var settings = store.Load();
            // Roster repos not on this machine yet are offered too (M.LNCH-T235); opening one clones it first.
            var sortedProjects = ProjectRoster.Sorted(settings, tagged)
                .Concat(MissingRepoClone.FromSettings(settings).NotCloned(settings, tagged))
                .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
            var entries = ProjectTree.Level(sortedProjects, path);
            var ship = ShipTargets.Load();

            var items = new List<MenuItem>();
            if (path.Count == 0)
            {
                items.Add(new MenuItem { Name = "General Prompt", Description = "open a CLI at the MindAttic workspace root (every project in context)", Tag = GeneralPromptTag });
            }
            // Search jumps straight to a repo anywhere in the hierarchy (M.LNCH-T253).
            items.Add(new MenuItem { Name = "Search…", Description = $"type part of a name to find it among all {sortedProjects.Count} repos", Tag = SearchTag });
            items.AddRange(entries.Select((e, i) => ToMenuItem(e, ship, spacerBefore: i == 0)));

            Screen.Header(new[] { "Open Project Tab" }.Concat(path).ToArray());

            var result = Menu.PromptWithKeys(
                "Choose a project to open:",
                items,
                initialIndex: resumeIndex);

            if (result.Back)
            {
                if (path.Count == 0) return;
                path.RemoveAt(path.Count - 1);
                resumeIndex = indexStack.Count > 0 ? indexStack.Pop() : 0;
                continue;
            }

            resumeIndex = result.Index;

            if (result.Selected is { } sel)
            {
                if (sel.Tag is string tag && tag == GeneralPromptTag)
                {
                    OpenGeneralPrompt();
                    continue;
                }

                if (sel.Tag is string searchTag && searchTag == SearchTag)
                {
                    if (Search(sortedProjects, ship) is { } found) OpenProject(found, ship);
                    continue;
                }

                if (sel.Tag is GroupTag group)
                {
                    indexStack.Push(result.Index);
                    path.Add(group.Segment);
                    resumeIndex = 0;
                    continue;
                }

                OpenProject((Project)sel.Tag!, ship);
                continue;
            }
        }
    }

    private void OpenProject(Project project, ShipTargets ship)
    {
        // Provider is an ephemeral, per-launch choice — nothing is
        // persisted. Esc/Back from the picker just returns here.
        var provider = PickProvider(project.Name, project.Name);
        if (provider is null) return;

        new ProjectActionMenu(store, wt, project, provider, ship).Run();
    }

    /// <summary>
    /// Asks for part of a name and lists every repo whose full name contains it, wherever it sits in the hierarchy
    /// (M.LNCH-T253). One match opens straight away; none says so and returns.
    /// </summary>
    private static Project? Search(IReadOnlyList<Project> projects, ShipTargets ship)
    {
        Screen.Header("Open Project Tab", "Search");
        string text;
        try
        {
            text = AnsiConsole.Prompt(new TextPrompt<string>("  Name contains [grey50](blank to cancel)[/]:").AllowEmpty()).Trim();
        }
        catch (InvalidOperationException) { return null; }
        if (text.Length == 0) return null;

        var terms = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var matches = projects
            .Where(p => terms.All(t => p.Name.Contains(t, StringComparison.OrdinalIgnoreCase)
                                    || (p.TabAlias?.Contains(t, StringComparison.OrdinalIgnoreCase) ?? false)))
            .ToList();
        if (matches.Count == 0)
        {
            Screen.Notice($"[yellow]No repo matches[/] [cyan1]{Markup.Escape(text)}[/].");
            Screen.PressAnyKey();
            return null;
        }
        if (matches.Count == 1) return matches[0];

        Screen.Header("Open Project Tab", $"Search: {text}");
        var items = matches.Select(p => new MenuItem { Name = p.Name, Description = Describe(p, ship), Tag = p }).ToList();
        return Menu.Prompt($"{matches.Count} repos match:", items)?.Tag as Project;
    }

    /// <summary>"app · description": the repo's kind from workspace-repos.json in front of its own description.</summary>
    private static string Describe(Project p, ShipTargets ship)
    {
        var kind = ship.KindOf(p.Name);
        var desc = p.Description ?? "";
        return kind is null ? desc : desc.Length == 0 ? kind : $"{kind} · {desc}";
    }

    /// <summary>A trailing disclosure marker (▸) is the only thing that tells a group row apart from a project row.</summary>
    private static MenuItem ToMenuItem(ProjectTree.Entry entry, ShipTargets ship, bool spacerBefore) => entry switch
    {
        ProjectTree.GroupEntry g => new MenuItem
        {
            Name = $"{g.Name} ▸",
            Description = $"{g.Count} project{(g.Count == 1 ? "" : "s")}",
            Tag = new GroupTag(g.Name),
            SpacerBefore = spacerBefore
        },
        ProjectTree.ProjectEntry p => new MenuItem
        {
            Name = p.Name,
            Description = Describe(p.Project, ship),
            Tag = p.Project,
            SpacerBefore = spacerBefore
        },
        _ => throw new InvalidOperationException($"Unknown entry type: {entry.GetType()}")
    };

    /// <summary>
    /// Opens a host tab rooted at the MindAttic workspace root (not any single
    /// project) — every repo under it is in reach of the same CLI session.
    /// Mirrors MainMenuCommand's "Status" tab, minus the pre-filled prompt.
    /// </summary>
    private void OpenGeneralPrompt()
    {
        var root = ExePath.WorkspaceRoot;
        if (!Directory.Exists(root))
        {
            Screen.Notice($"[red]Workspace root not found:[/] [grey50]{Markup.Escape(root)}[/]");
            Screen.PressAnyKey();
            return;
        }

        var provider = PickProvider("General Prompt", "the workspace");
        if (provider is null) return;
        // Who this opens as was already decided for the whole session at Launcher startup (M.LNCH-T71).

        // The daemon starts it (M.LNCH-T265); the tab is built only for the session's login.
        Screen.Working();
        var tab = wt.BuildAgentTabAtPath($"General [{provider.Key}]", root, provider, ExePath.Release);
        ProjectActionMenu.StartThroughDaemon(store, "General Prompt", ProjectActionMenu.PerCliEmail(tab.Command), root, provider, prompt: null);
    }

    /// <summary>
    /// Which CLI to launch with, decided fresh every time — Claude always sorts
    /// first (see <see cref="AgentProviderRegistry.Defaults"/>), then Codex,
    /// then Gemini, then Kimi.
    /// </summary>
    private AgentProvider? PickProvider(string headerSubtitle, string promptLabel)
    {
        var items = providers.All()
            .Select(p => new MenuItem { Name = p.Name, Description = p.RunCommand, Tag = p })
            .ToList();

        Screen.Header("Open Project Tab", headerSubtitle);
        var sel = Menu.Prompt($"Open {Markup.Escape(promptLabel)} with which agent?", items);
        return sel?.Tag as AgentProvider;
    }
}

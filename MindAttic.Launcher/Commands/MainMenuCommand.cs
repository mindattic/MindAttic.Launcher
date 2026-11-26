using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using MindAttic.Launcher.Menus;
using MindAttic.Launcher.Models;
using MindAttic.Launcher.Services;
using MindAttic.Launcher.Ui;
using Spectre.Console;
using Spectre.Console.Cli;

namespace MindAttic.Launcher.Commands;

[SuppressMessage("Performance", "CA1812", Justification = "Instantiated by Spectre.Console.Cli")]
public sealed class MainMenuCommand : AsyncCommand<MainMenuCommand.Settings>
{
    private const string AppName = "MindAttic.Launcher";

    /// <summary>
    /// This process's own window/tab title, in the same "Initials: Title" form every other repo CLI's tab carries
    /// (<see cref="LoginLook.Badge"/>, M.ORCH-T632): the signed-in login's real initials in front when scoped
    /// ("RD: Launcher"), so the tab is identifiable at a glance among other logins' tabs in the same Windows Terminal
    /// window; unscoped, no badge, matching an unscoped CLI's tab elsewhere. The name itself goes through the same
    /// (now-generalized) prefix strip every project's tab title does.
    /// </summary>
    private static string Title(AccountScope? scope)
    {
        var shortName = Project.ShortName(AppName);
        return scope is null ? shortName : LoginLook.ForConfigDir(scope.ConfigDir).Badge(shortName);
    }

    public sealed class Settings : CommandSettings
    {
        [CommandOption("--account <EMAIL>")]
        [Description("Run the whole Launcher as this Claude login: every Claude tab it opens runs under that account's own folder (signed in first when it isn't yet), and its window and tab titles show the login's alias.")]
        public string? Account { get; init; }
    }

    public override Task<int> ExecuteAsync(CommandContext context, Settings settings)
    {
        // A Launcher scoped to one person (M.LNCH-T54): resolved, and signed in when it isn't yet, before
        // anything else opens, so no tab ever starts on a login nobody is in. The Orchestrator always passes
        // --account itself, so skipping it here means an unscoped launch: a desktop double-click or a bare
        // terminal run. Ask once who's using it (M.LNCH-T71) — from the org's current, eligible members
        // (WhoIsUsing.Resolve, backed by the orchestrator's own store) rather than per Claude tab (the screen
        // this replaced, M.LNCH-T65): no roster at all asks nothing, but a single active member still gets
        // asked (M.LNCH-T119) since a desktop launch has no login evidence of its own. Every tab this session
        // opens goes straight to the chosen person, no further question.
        var account = !string.IsNullOrWhiteSpace(settings.Account) ? settings.Account : WhoIsUsing.Resolve();
        AccountScope? scope = null;
        if (!string.IsNullOrWhiteSpace(account))
        {
            var (resolved, error) = AccountScope.Ensure(account);
            if (resolved is null)
            {
                System.Console.Error.WriteLine(error);
                return Task.FromResult(1);
            }
            scope = resolved;
            Screen.Scope = scope.Alias;
        }

        var store = new SettingsStore();
        _ = store.Load(); // surface legacy-seed migration on launch; also loads the roster Title's ShortName checks

        try { System.Console.Title = Title(scope); } catch { /* no console */ }

        // The console starts on the OEM code page, where the menu's rounded box
        // corners, scrollbar thumb (┃) and ellipsis (…) print as '?'. Switch the
        // menu to UTF-8 (not `host`: agent tabs keep whatever the agent expects).
        // Spectre's console already exists by now, writing through the OLD
        // encoder: left as-is it would send code-page bytes to a UTF-8 console and
        // every non-ASCII character would show as a replacement glyph. Recreate it
        // so it writes UTF-8 and detects Unicode support afresh.
        try
        {
            System.Console.OutputEncoding = System.Text.Encoding.UTF8;
            AnsiConsole.Console = AnsiConsole.Create(new AnsiConsoleSettings());
            AnsiConsole.Profile.Capabilities.Unicode = true;
        }
        catch (IOException) { /* redirected output: no console code page to set */ }

        var providers = new AgentProviderRegistry(store);
        var wt = new WindowsTerminalLauncher(scope);
        var git = new GitService();

        // A project registered before the topic filter existed has a null
        // RepoUrl, so GitHubRepoRef.Parse can't verify it against GitHub's
        // tagged set — it would silently vanish from every menu below even
        // when it IS tagged. Backfill from each repo's local origin remote
        // once, so the filter has something to match against.
        RepoUrlBackfill.Run(store, git.RemoteUrl);

        // Rescanned every launch (not cached in settings): tagging/untagging
        // the wip topic on GitHub is the lever for "what's in the
        // roster right now" — a repo surfaces the next time this starts, and
        // falls off just as quietly. Null (no token configured yet, or the
        // fetch failed) means "don't filter" — the roster degrades to showing
        // everything rather than going blank.
        var tagged = TopicRepoSync.FetchOrNull();

        // A repo renamed on GitHub still carries its old RepoUrl, which never matches the tagged set
        // under the new name; resolve the current name (GitHub redirects) and heal settings + origin.
        if (tagged is not null)
            TopicRepoSync.HealRenamed(store, git, tagged);

        var commit   = new CommitMenu(store, git, tagged);
        var open     = new OpenProjectMenu(store, providers, wt, tagged);
        var kickstart = new KickstartService();
        var backup   = new BackupMenu(new BackupService(), store, kickstart, new SqliteBackupService(), new AppDataBackupService(), tagged);
        var azure    = new AzureMenu(kickstart);
        var scheduledBackup = new ScheduledBackupMenu();
        var settingsMenu = new SettingsMenu(providers, store);
        var tickets = new TicketsMenu(Directory.Exists(ExePath.WorkspaceRoot) ? ExePath.WorkspaceRoot : MindAtticRoot());

        // Checked once at launch: running git every menu redraw would be wasteful,
        // and the build can't change underneath a running process anyway.
        var staleness = BuildFreshness.Check();
        // Token-spend line hidden for now: it gave no actionable insight. Restore
        // these two lines (here and the Screen.Add below) to bring it back.
        // var status = new ClaudeStatusService();

        // Offer any git repos found under the workspace that aren't in the roster
        // yet, so a freshly-created repo is added (with its color scheme) instead
        // of staying invisible to every menu until someone edits settings by hand.
        // Topic-filtered too: an untagged new repo shouldn't interrupt startup
        // with an add-to-roster prompt until it's actually tagged.
        new DiscoverProjectsMenu(store, git, new WindowsTerminalSchemes(), tagged).Run();

        // A second workspace root (GunGreenEyes), outside the MindAttic/wip-topic roster entirely: offered
        // unfiltered (no tagged set), so its repos don't need a GitHub topic to surface here.
        foreach (var extraRoot in ExePath.ExtraWorkspaceRoots)
            new DiscoverProjectsMenu(store, git, new WindowsTerminalSchemes()).Run(extraRoot);

        // M.LNCH-T111: started once, here, in the Launcher's singleton menu process (never in a per-tab
        // host/commit/backup/… invocation, which would mean one SetWinEventHook per open tab). Keeps every
        // MindAttic window off whatever virtual desktop (2+) the user is gaming on; disposed on the way out
        // of this method (menu exit or Redeploy) so the hook never outlives this process's own loop.
        using var desktopPinWatcher = new DesktopPinWatcher();
        desktopPinWatcher.Start();

        var items = new List<MenuItem>
        {
            // First row = the highlighted default on launch (resumeIndex starts at 0).
            new() { Name = "Open Project Tab",              Description = "select a project, then pick which agent CLI to open it with", Tag = "open" },
            new() { Name = "Commit and sync",               Description = "commit and push changes per project or across all", Tag = "commit" },
            new() { Name = "Tickets",                       Description = "open tickets, repo status and ticket-log checks across the workspace", Tag = "tickets" },
            new() { Name = "Backup",                        Description = "back up MindAttic to R:\\Backup\\MindAttic", Tag = "backup" },
            new() { Name = "Scheduled Backup",              Description = "status and toggle for the nightly backup task", Tag = "schedule" },
            new() { Name = "Azure",                         Description = "kickstart sleeping Azure web apps and their databases", Tag = "azure" },
            new() { Name = "Orchestrator",                  Description = "the dashboard: every session, the token budget and pace, the ticket queue", Tag = "orchestrator" },
            new() { Name = "Open settings",                      Description = "in MindAttic Vault: agent CLIs and models, keys, roster, terminal", Tag = "settings" },
            new() { Name = "Open Command Prompt (Admin)",   Description = "open cmd as Administrator at the workspace root", Tag = "cmd" },
            new() { Name = "Open PowerShell (Admin)",       Description = "open PowerShell as Administrator at the workspace root", Tag = "ps" },
            new() { Name = "Redeploy",                       Description = "rebuild and reload this console; other tabs are untouched", Tag = "redeploy" },
            new() { Name = "Quit",                          Description = "close this menu (other tabs are untouched)", Tag = "exit", SpacerBefore = true }
        };

        var resumeIndex = 0;
        while (true)
        {
            Screen.Header();
            // Via Screen.Add so a window resize repaints them above the menu.
            Screen.Add(() => RenderStaleness(staleness));
            // Screen.Add(status.Render);

            // Cancel after 60 s so the menu redraw loop wakes up and reprints
            // fresh status even when the user is idle.
            using var refreshCts = new CancellationTokenSource(TimeSpan.FromMinutes(1));
            var result = Ui.Menu.PromptWithKeys(
                "MindAttic Launcher — choose an action:",
                items,
                allowBack: false,
                refreshToken: refreshCts.Token,
                initialIndex: resumeIndex);

            resumeIndex = result.Index;
            if (result.Timeout) continue;
            if (result.Selected is null) return Task.FromResult(0);

            switch (result.Selected.Tag)
            {
                case "commit":   commit.Run(); break;
                case "tickets": tickets.Run(); break;
                case "open":     open.Run(); break;
                case "backup":   backup.Run(); break;
                case "schedule": scheduledBackup.Run(); break;
                case "azure":    azure.Run(); break;
                case "orchestrator": OpenOrchestrator(); break;
                case "settings": settingsMenu.Run(); break;
                case "cmd":
                case "ps":
                {
                    // Open at the MindAttic workspace root (the parent that holds
                    // every repo), matching "the root directory" in the hint —
                    // MindAtticRoot() is the Launcher *repo* (Deploy needs it that
                    // way), which is a subfolder, not the workspace.
                    var adminRoot = ExePath.WorkspaceRoot;
                    if (!Directory.Exists(adminRoot)) adminRoot = MindAtticRoot();
                    var tab = result.Selected.Tag is "ps"
                        ? wt.BuildPowerShellTab(adminRoot)
                        : wt.BuildCmdTab(adminRoot);
                    // M.LNCH-T125: a CLI tab in the Orchestrator's dashboard when it's embedded there (wt.Open routes an
                    // IsElevatedHost tab down its pipe, which starts a UAC-elevated TermHost, M.ORCH-T1656); otherwise the
                    // same standalone elevated wt window as before.
                    Screen.Working("Opening elevated tab…  Please wait.");
                    wt.Open(tab);
                    Thread.Sleep(600);
                    break;
                }
                case "redeploy":
                    Screen.Working("Rebuilding and redeploying…  Please wait.");
                    RedeployInNewTab(wt, scope);
                    Thread.Sleep(1000);
                    return Task.FromResult(0);
                case "exit":     return Task.FromResult(0);
            }
        }
    }

    private static void RenderStaleness(BuildFreshness.Result? r)
    {
        if (r is null) return;

        // The menu process can't rebuild itself; Redeploy republishes and reloads.
        // DaysBehind floors to whole days, so 0 means "behind by less than a day"
        // — not "built today" (the build itself may be days old; it's the *gap*
        // to HEAD that's under a day).
        var age = r.DaysBehind >= 1
            ? $"[yellow]{r.DaysBehind} day{(r.DaysBehind == 1 ? "" : "s")}[/] behind the latest commit"
            : "[yellow]less than a day[/] behind the latest commit";
        AnsiConsole.MarkupLine($"  [grey50]Heads up:[/] this menu build is {age}. [grey50]Choose Redeploy to republish & reload.[/]");
        AnsiConsole.WriteLine();
    }

    /// <summary>
    /// Opens the orchestrator dashboard where it installs itself (C:\Apps, or per-user Programs when
    /// C:\Apps isn't writable). It's a separate app, so it opens beside this menu, not in a tab.
    /// </summary>
    private static void OpenOrchestrator()
    {
        // M.ORCH-T844 renamed the dashboard to MindAttic.Orchestrator.Desktop.exe; the old name is only a legacy fallback.
        var dirs = new[]
        {
            @"C:\Apps\MindAttic.Orchestrator",
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "MindAttic.Orchestrator"),
        };
        var exe = new[] { "MindAttic.Orchestrator.Desktop.exe", "MindAttic.Orchestrator.exe" }
            .SelectMany(name => dirs.Select(d => Path.Combine(d, name)))
            .FirstOrDefault(File.Exists);
        if (exe is null)
        {
            AnsiConsole.MarkupLine("[yellow]The orchestrator isn't installed. Double-click MindAttic.Orchestrator.Desktop.exe once (or run its run.ps1) and it installs itself.[/]");
            Thread.Sleep(2500);
            return;
        }
        Screen.Working("Opening the orchestrator…");
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe) });
        Thread.Sleep(800);
    }

    private static string MindAtticRoot()
    {
        var legacy = SettingsStore.DefaultLegacySettingsPath;
        var root = Path.GetDirectoryName(legacy);
        return Directory.Exists(root) ? root! : Environment.CurrentDirectory;
    }

    private static void RedeployInNewTab(WindowsTerminalLauncher wt, AccountScope? scope)
    {
        // We don't republish in-process: this menu usually runs from the deployed exe
        // in R:\MindAttic\Apps\MindAttic.Launcher\Release, which Windows locks while it runs. Instead
        // run run.ps1 -WaitPid in a fresh tab; it waits for THIS process to exit,
        // force-rebuilds, then runs the fresh exe (and refuses to launch a stale one
        // if the build fails). We return 0 right after, so this tab closes.
        // A scoped Launcher (M.LNCH-T54) redeploys scoped to the same login, in that person's window (M.LNCH-T55).
        //
        // IsMenu = true (M.LNCH-T107): this is the menu replacing itself, not a CLI it opened, so wt.Open routes it
        // down the Orchestrator's pipe when this process is itself one of its embedded Terminals-panel panes
        // (M.LNCH-T77) — the dashboard's own watchdog then replaces the ended pane with a fresh one. Running from a
        // plain terminal (the env var unset, or the dashboard closed), it keeps opening a new wt tab exactly as before.
        var root = ExePath.RepoRoot;
        var redeployScript = root is null ? null : Path.Combine(root, "run.ps1");
        var title = Title(scope);
        string[] launchArgs = scope is null ? [] : ["--account", scope.Email];

        if (redeployScript is null || !File.Exists(redeployScript))
        {
            // No repo/script to publish from (e.g. an installed copy) — just relaunch
            // whatever exe currently exists; there's nothing to rebuild against.
            wt.Open(new WindowsTerminalLauncher.Tab
            {
                Window = wt.ScopeWindow,
                Title = title,
                WorkingDirectory = MindAtticRoot(),
                Command = [ExePath.Release, .. launchArgs],
                IsMenu = true,
                Provider = "Launcher"
            });
            return;
        }

        wt.Open(new WindowsTerminalLauncher.Tab
        {
            Window = wt.ScopeWindow,
            Title = title,
            WorkingDirectory = MindAtticRoot(),
            Command =
            [
                "powershell", "-NoProfile", "-ExecutionPolicy", "Bypass",
                "-File", redeployScript,
                "-WaitPid", Environment.ProcessId.ToString(),
                .. launchArgs
            ],
            IsMenu = true,
            Provider = "Launcher"
        });
    }
}

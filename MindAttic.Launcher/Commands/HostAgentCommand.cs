using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Nodes;
using MindAttic.Launcher.Interop;
using MindAttic.Launcher.Menus;
using MindAttic.Launcher.Models;
using MindAttic.Launcher.Services;
using Spectre.Console.Cli;

namespace MindAttic.Launcher.Commands;

/// <summary>
/// <c>mindattic host</c>: resolves where to root the agent (a registered project by <c>--name</c>, or any directory by
/// <c>--path</c>), its provider, command, title and login, then asks the Orchestrator daemon to start it (M.LNCH-T267): only the
/// daemon starts or stops a CLI, and its TermRelaunch owns every restart. An unreachable daemon is an error naming its exe; the
/// command never starts the CLI itself. A legacy "Launcher host" pane already running inside a daemon TermHost keeps running.
/// </summary>
[SuppressMessage("Performance", "CA1812", Justification = "Instantiated by Spectre.Console.Cli")]
public sealed class HostAgentCommand : Command<HostAgentCommand.Settings>
{
    public sealed class Settings : CommandSettings
    {
        [CommandOption("--name <NAME>")]
        [Description("Project name as listed in settings.json. Optional when --path is given.")]
        public string Name { get; init; } = "";

        [CommandOption("--path <PATH>")]
        [Description("Root the agent at this directory instead of a registered project (e.g. the Status tab uses the MindAttic workspace root). Takes precedence over --name.")]
        public string? Path { get; init; }

        [CommandOption("--title <TITLE>")]
        [Description("Tab title (defaults to --name).")]
        public string? Title { get; init; }

        [CommandOption("--provider <PROVIDER>")]
        [Description("Override the project's configured agent provider.")]
        public string? Provider { get; init; }

        [CommandOption("--model <ID>")]
        [Description("Run the provider's CLI on this model for this session only: replaces the --model/-m in its configured command (or adds one) without changing settings.json. A restart-resume keeps it.")]
        public string? Model { get; init; }

        [CommandOption("--prompt <PROMPT>")]
        [Description("Seed the agent's first turn with this text (e.g. /status). Pre-fills the input; the CLI does not auto-submit.")]
        public string? Prompt { get; init; }

        [CommandOption("--config-dir <DIR>")]
        [Description("Run a Claude tab's CLI under this login folder (CLAUDE_CONFIG_DIR). A Launcher scoped to one account (--account) puts it in every Claude tab's command, since Windows Terminal tabs don't inherit the Launcher's environment, and an unscoped one puts the login it asked for there; the global login's own folder (~/.claude) names the global login. Skips the account question.")]
        public string? ConfigDir { get; init; }

        [CommandOption("--account <EMAIL>")]
        [Description("Run a Claude tab's CLI under this signed-in login (a ~/.claude-accounts/<email> folder). Skips the account question; an email that isn't a signed-in per-CLI login is an error.")]
        public string? Account { get; init; }

        [CommandOption("--agent <ID>")]
        [Description("Stable agent id to carry in the CLI's environment (MINDATTIC_AGENT_ID). Windows Terminal tabs don't inherit the Orchestrator's environment, so the Orchestrator passes it here.")]
        public string? Agent { get; init; }

        [CommandOption("--resume <SESSION>")]
        [Description("Start a Claude tab by resuming this conversation (claude --resume <SESSION>) instead of a fresh one; --prompt is ignored. Without --config-dir/--account it runs under the signed-in login whose folder holds the session.")]
        public string? Resume { get; init; }
    }

    public override int Execute(CommandContext context, Settings settings)
    {
        var store = new SettingsStore();
        var registry = new AgentProviderRegistry(store);

        // Two ways to root the agent. --path wins: it hosts a session at an
        // arbitrary directory with no roster entry (e.g. a General tab, rooted
        // at the whole MindAttic workspace). Otherwise --name looks a registered
        // project up the usual way.
        var root = ResolveRoot(settings.Path, settings.Name, n => ProjectRoster.FindByName(store.Load(), n));
        if (root.Error is not null)
        {
            System.Console.Error.WriteLine(root.Error);
            return root.ExitCode;
        }
        var project = root.Project;
        var workingDir = root.WorkingDir!;

        // A roster repo that isn't on this machine yet is cloned before its CLI starts (M.LNCH-T235): the Orchestrator
        // opens every repo CLI through `host --path`, so this covers its starts as well as the menu's.
        if (CloneIfMissing(store.Load(), project, workingDir) is { } cloneError)
        {
            System.Console.Error.WriteLine(cloneError);
            return 6;
        }

        // An explicit --provider that doesn't resolve is a caller bug (a typo),
        // not "quietly launch the default" - fail loudly instead. With none, a
        // direct `host` call resolves to the first-listed provider.
        var resolved = ResolveProvider(settings.Provider, registry);
        if (resolved.Error is not null)
        {
            System.Console.Error.WriteLine(resolved.Error);
            return resolved.ExitCode;
        }
        var provider = resolved.Provider!;

        var title = ResolveTitle(settings.Title, settings.Name, workingDir);

        var command = ResolveCommand(provider, settings.Model);
        if (command.Error is not null)
        {
            System.Console.Error.WriteLine(command.Error);
            return command.ExitCode;
        }
        var parts = command.Parts!;

        var isClaude = string.Equals(provider.Key, "Claude", StringComparison.OrdinalIgnoreCase);

        // --resume (M.LNCH-T64): the daemon starts the CLI on that conversation rather than a fresh one.
        var resumeSession = settings.Resume?.Trim();
        if (ClaudeResume.Validate(provider.Key, settings.Resume) is { } resumeError)
        {
            System.Console.Error.WriteLine(resumeError);
            return 64;
        }

        // The login this tab's Claude runs under (CLAUDE_CONFIG_DIR, "" = global). A Claude tab asks which signed-in login to start on when more than one is around
        // (M.LNCH-T53): --account names one outright, a single login skips the question, and an
        // interactive tab offers the full catalog with the Orchestrator's Auto pick preselected.
        // An explicit --config-dir (a Launcher scoped to one account up front, M.LNCH-T54/M.LNCH-T71) wins
        // over whatever was inherited and skips the question; the global login's own folder (~/.claude)
        // names the global login.
        var loginGiven = !string.IsNullOrWhiteSpace(settings.ConfigDir);
        var claudeConfigDir = loginGiven
            ? ClaudeLogin.FromOption(settings.ConfigDir!)
            : ClaudeLogin.Initial(Environment.GetEnvironmentVariable(ClaudeLogin.ConfigDirVariable));
        var showAccountInTitle = false;
        if (isClaude)
        {
            // Which logins already have a CLI: the Launcher's own host tabs (their login marker) and, with the engine running,
            // every CLI it runs under its TermHosts, read from the bus's clis kind (M.LNCH-T260, M.ORCH-T4979), so a CLI started
            // through orchestrator start --window counts too. Without the engine only the markers count, as before.
            ClaudeAccountCatalog.BusyOverride ??= HasCli;
            if (!string.IsNullOrWhiteSpace(settings.Account))
            {
                var picked = ClaudeAccountResolver.Resolve(settings.Account, interactive: false);
                if (picked.Error is not null)
                {
                    System.Console.Error.WriteLine(picked.Error);
                    return 5;
                }
                claudeConfigDir = picked.ConfigDir;
                showAccountInTitle = picked.ShowInTitle;
            }
            else if (!loginGiven
                     && string.IsNullOrWhiteSpace(claudeConfigDir)
                     && resumeSession is not null
                     && ClaudeResume.FindConfigDir(resumeSession, ClaudeResume.SignedInLogins()) is { } sessionLogin)
            {
                // A resumed conversation belongs to the login that wrote it; asking would only let the
                // tab pick one where `claude --resume` can't find it.
                claudeConfigDir = sessionLogin;
                showAccountInTitle = ClaudeAccountCatalog.PerCliLogins().Count > 0;
            }
            else if (!loginGiven && string.IsNullOrWhiteSpace(claudeConfigDir))
            {
                var picked = ClaudeAccountResolver.Resolve(
                    requestedEmail: null,
                    interactive: !System.Console.IsInputRedirected,
                    choose: (options, auto) => ClaudeAccountPrompt.Ask(options, auto));
                claudeConfigDir = picked.ConfigDir;
                showAccountInTitle = picked.ShowInTitle;
            }
            if (showAccountInTitle)
                title = $"{title} — {ClaudeLogin.Describe(claudeConfigDir)}";
        }

        PullBeforeLaunch(workingDir, title);

        // Ensure any project companion services (e.g. Prose.Hub) are running
        // across all providers (Claude, Codex, Gemini, Kimi).
        ProjectCompanionService.EnsureStarted(project, workingDir);

        // Only the Orchestrator daemon starts a CLI (M.LNCH-T267, M.ORCH-T5041): this asks it, and the daemon's TermRelaunch owns
        // every later restart (billing switch, login move, relocate). A resumed conversation, or one carrying an agent id, goes as
        // a whole tab request, since engine.cli.start has no resume or agent field.
        var email = string.IsNullOrWhiteSpace(claudeConfigDir) ? null : ProjectActionMenu.PerCliEmail(["--config-dir", claudeConfigDir]);
        var timeout = TimeSpan.FromSeconds(Math.Max(1, store.Load().EngineTimeoutSeconds));
        var agentId = settings.Agent?.Trim();
        var started = resumeSession is not null || (isClaude && !string.IsNullOrWhiteSpace(agentId))
            ? EngineApi.StartPane(email, workingDir, BuildPane(title, workingDir, project?.Name, provider.Key, parts, resumeSession,
                settings.Prompt, isClaude ? claudeConfigDir : null, email, agentId), timeout)
            : EngineApi.StartCli(email, workingDir, provider.Key, settings.Prompt, timeout, settings.Model);
        if (started.Ok)
        {
            System.Console.WriteLine($"The Orchestrator daemon started {title}{(started.Id is null ? "" : $" ({started.Id})")}.");
            return 0;
        }
        System.Console.Error.WriteLine(started.Reached ? $"The Orchestrator daemon didn't start {title}: {started.Message}" : started.Message);
        return 3;
    }

    /// <summary>The tab request (PaneBroker's JSON, SideBar's <c>PaneRequest</c>) the daemon starts exactly as given: the provider's
    /// command with <c>--resume</c> or the seed prompt last, its login folder, and for Claude <c>DirectClaude</c>, so the daemon sets
    /// <c>CLAUDE_CONFIG_DIR</c> and the login's token on the CLI itself.</summary>
    public static JsonObject BuildPane(string title, string workingDir, string? repo, string providerKey, string[] parts,
        string? resumeSession, string? prompt, string? configDir, string? email, string? agentId)
    {
        if (parts.Length == 0) throw new ArgumentException("parts must hold the executable.", nameof(parts));
        var command = new JsonArray(ExecutableResolver.Resolve(parts[0]));
        foreach (var part in parts.Skip(1)) command.Add(part);
        if (resumeSession is not null)
        {
            command.Add("--resume");
            command.Add(resumeSession);
        }
        else if (!string.IsNullOrWhiteSpace(prompt))
            command.Add(prompt);

        var isClaude = string.Equals(providerKey, "Claude", StringComparison.OrdinalIgnoreCase);
        var pane = new JsonObject
        {
            ["Title"] = title,
            ["Directory"] = workingDir,
            ["Command"] = command,
            ["Provider"] = providerKey,
            ["DirectClaude"] = isClaude,
        };
        if (!string.IsNullOrWhiteSpace(repo)) pane["Repo"] = repo;
        if (!string.IsNullOrWhiteSpace(configDir)) pane["ConfigDir"] = configDir;
        if (!string.IsNullOrWhiteSpace(email)) pane["Email"] = email;
        if (!string.IsNullOrWhiteSpace(agentId)) pane["AgentId"] = agentId;
        return pane;
    }

    /// <summary>
    /// Every agent tab starts on the newest code: <c>git pull --ff-only</c> in the
    /// tab's directory before the agent launches (this replaced the menu's Pull
    /// item). A failed pull — local changes in the way, diverged history, offline —
    /// is shown in the tab and the agent still starts on the local code; it never
    /// blocks the launch. Non-repos and repos with no remote are skipped quietly.
    /// </summary>
    private static void PullBeforeLaunch(string workingDir, string title) =>
        PullBeforeLaunch(workingDir, title, new GitService().Pull, System.Console.WriteLine, WriteWarning);

    private static void WriteWarning(string line)
    {
        var prior = System.Console.ForegroundColor;
        System.Console.ForegroundColor = ConsoleColor.Yellow;
        System.Console.WriteLine(line);
        System.Console.ForegroundColor = prior;
    }

    public static void PullBeforeLaunch(
        string workingDir, string title,
        Func<string, (bool ok, string? message)> pull,
        Action<string> write, Action<string> warn)
    {
        var dotGit = System.IO.Path.Combine(workingDir, ".git");
        if (!Directory.Exists(dotGit) && !File.Exists(dotGit)) return;

        write($"Pulling the latest {title}...");
        var (ok, message) = pull(workingDir);
        if (ok)
        {
            write($"  {message}.");
            return;
        }
        if (GitService.IsNoUpstream(message)) return;

        warn("  Pull failed; starting on the local code:");
        foreach (var line in (message ?? "").Split('\n'))
        {
            if (!string.IsNullOrWhiteSpace(line))
                warn($"    {line.TrimEnd()}");
        }
    }

    /// <summary>True when the login whose folder is <paramref name="configDir"/> already runs a CLI: a Launcher host tab's login
    /// marker, or a CLI the engine lists on its bus (<see cref="EngineClis.LoginHasCli"/>, false without the engine).</summary>
    public static bool HasCli(string configDir) =>
        ClaudeLoginMarker.IsBusy(configDir) || EngineClis.LoginHasCli(configDir);

    /// <summary>Clones the roster repo <paramref name="workingDir"/> belongs to when nothing is there yet, its progress on the
    /// tab. Null when there was nothing to clone or the clone worked, else why it failed. A missing path that isn't a roster
    /// repo is left to start as before.</summary>
    private static string? CloneIfMissing(AppSettings settings, Project? project, string workingDir)
    {
        if (!MissingRepoClone.NeedsClone(workingDir)) return null;
        var clone = MissingRepoClone.FromSettings(settings);
        var target = project is not null && MissingRepoClone.CanClone(project)
            ? project
            : clone.FindForPath(workingDir, settings, () => TopicRepoSync.FetchOrNull());
        if (target is null) return null;

        System.Console.WriteLine($"{target.Name} is {MissingRepoClone.NotClonedNote}; cloning it to {target.Path}...");
        var error = clone.Clone(target, System.Console.WriteLine);
        if (error is not null) return $"Couldn't clone {target.Name}: {error}";
        MissingRepoClone.Register(new SettingsStore(), target);
        System.Console.WriteLine($"Cloned {target.Name}; starting the CLI.");
        return null;
    }

    public readonly record struct RootResult(string? WorkingDir, Project? Project, string? Error, int ExitCode);

    /// <summary>--path wins over --name; an unknown name is 1, neither is 64.</summary>
    public static RootResult ResolveRoot(string? path, string? name, Func<string, Project?> findByName)
    {
        if (!string.IsNullOrWhiteSpace(path)) return new(path, null, null, 0);
        if (string.IsNullOrWhiteSpace(name)) return new(null, null, "--name or --path is required.", 64);
        var project = findByName(name);
        return project is null
            ? new(null, null, $"Unknown project: {name}", 1)
            : new(project.Path, project, null, 0);
    }

    public readonly record struct CommandResult(string[]? Parts, string? Error, int ExitCode);

    /// <summary>Splits the provider's RunCommand into argv; an empty one is exit 2. A non-blank
    /// <paramref name="model"/> (--model) replaces the RunCommand's own model flag, or is added, for this
    /// session only (<see cref="ProviderModel.Set"/>); settings.json is left as it is.</summary>
    public static CommandResult ResolveCommand(AgentProvider provider, string? model = null)
    {
        var runCommand = string.IsNullOrWhiteSpace(model) ? provider.RunCommand : ProviderModel.Set(provider.RunCommand, model);
        var parts = CommandLineParser.Split(runCommand);
        return parts.Length == 0
            ? new(null, $"Provider {provider.Key} has an empty RunCommand.", 2)
            : new(parts, null, 0);
    }

    public readonly record struct ProviderResult(AgentProvider? Provider, string? Error, int ExitCode);

    /// <summary>An unknown explicit --provider is 4, never a fallback; none given is the first-listed provider.</summary>
    public static ProviderResult ResolveProvider(string? requestedKey, AgentProviderRegistry registry)
    {
        if (string.IsNullOrWhiteSpace(requestedKey)) return new(registry.Current(), null, 0);
        var requested = registry.ByKey(requestedKey);
        return requested is null
            ? new(null, $"Unknown provider: {requestedKey}", 4)
            : new(requested, null, 0);
    }

    /// <summary>--title, else --name, else "General" when the path is the MindAttic workspace root itself (a
    /// path-rooted, non-project tab — e.g. the General Prompt — whose folder is literally named "MindAttic" and
    /// would otherwise leak that name into the tab title, M.LNCH-T92), else the folder name of the path
    /// (trailing separator trimmed).</summary>
    public static string ResolveTitle(string? title, string? name, string workingDir) =>
        !string.IsNullOrWhiteSpace(title) ? title
        : !string.IsNullOrWhiteSpace(name) ? name
        : IsWorkspaceRoot(workingDir) ? "General"
        : System.IO.Path.GetFileName(workingDir.TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar));

    /// <summary>True when <paramref name="workingDir"/> is <see cref="ExePath.WorkspaceRoot"/> itself, trailing
    /// separators and case ignored. An unresolvable path (bad characters, too long) just isn't the root.</summary>
    private static bool IsWorkspaceRoot(string workingDir)
    {
        try
        {
            return string.Equals(NormalizedFullPath(workingDir), NormalizedFullPath(ExePath.WorkspaceRoot), StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }

    private static string NormalizedFullPath(string path) =>
        System.IO.Path.GetFullPath(path).TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar);
}

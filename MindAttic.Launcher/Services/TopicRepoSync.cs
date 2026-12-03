using MindAttic.Vault.Credentials;
using Spectre.Console;

namespace MindAttic.Launcher.Services;

/// <summary>
/// Resolves "which repos currently carry the <see cref="Topic"/> topic on
/// GitHub" once per launch, so <see cref="ProjectRoster"/> and
/// <see cref="Menus.DiscoverProjectsMenu"/> can both filter against the same
/// snapshot. Tagging/untagging that topic on GitHub is the user's lever: a
/// repo surfaces in the roster once tagged, and quietly stops appearing
/// (without losing its settings.json entry) once the topic is removed.
/// </summary>
public static class TopicRepoSync
{
    /// <summary>The GitHub topic that marks a repo as part of the active roster, unless the machine's
    /// <see cref="SetupConfig"/> names another.</summary>
    public const string Topic = SetupConfig.DefaultTopic;

    /// <summary>
    /// Heals the RepoUrl (and local origin) of projects whose GitHub repo was renamed, so the tagged
    /// set can match them again. Best-effort: no token or an unreadable repo leaves a project as is.
    /// </summary>
    public static void HealRenamed(SettingsStore store, GitService git, IReadOnlySet<string> tagged, TokenStore? tokenStore = null, GitHubTopicRepos? client = null)
    {
        var token = (tokenStore ?? GitHubCredentials.DefaultStore).Get(GitHubCredentials.TokenName);
        if (string.IsNullOrWhiteSpace(token)) return;

        var repos = client ?? new GitHubTopicRepos();
        var healed = RepoUrlBackfill.HealRenamed(store, tagged,
            full => repos.ResolveFullNameAsync(token, full).GetAwaiter().GetResult());
        foreach (var (path, url) in healed)
            git.SetRemoteUrl(path, url);
    }

    /// <summary>
    /// Null means "don't filter": no GitHub token is configured yet, or the
    /// fetch failed. Either way the roster degrades to unfiltered rather than
    /// silently emptying out — a network hiccup prints a notice instead of
    /// hiding every project.
    /// </summary>
    public static IReadOnlySet<string>? FetchOrNull(TokenStore? tokenStore = null, GitHubTopicRepos? client = null, string? topic = null)
    {
        // The machine's setup names the topic when it recorded one (M.LNCH-T235); else the default.
        topic ??= SetupConfig.Load().Topic;
        var token = (tokenStore ?? GitHubCredentials.DefaultStore).Get(GitHubCredentials.TokenName);
        if (string.IsNullOrWhiteSpace(token)) return null;

        try
        {
            var repos = client ?? new GitHubTopicRepos();
            var result = repos.FetchAsync(token, topic).GetAwaiter().GetResult();

            foreach (var name in repos.Healed)
                AnsiConsole.MarkupLine(
                    $"  [grey50]Note: removed the stale '{topic}' topic from archived repo {Markup.Escape(name)}.[/]");

            if (repos.HealDenied)
                AnsiConsole.MarkupLine(
                    $"  [grey50]Note: an archived repo still carries the '{topic}' topic, but the GitHub token can't edit topics " +
                    "(needs the classic 'repo' scope, or 'Administration: write' on a fine-grained token). It's still hidden from the roster.[/]");

            return result;
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException or TaskCanceledException)
        {
            AnsiConsole.MarkupLine(
                $"  [yellow]Note:[/] [grey50]couldn't refresh {topic}-tagged repos from GitHub ({Markup.Escape(ex.Message)}); showing the full roster.[/]");
            return null;
        }
    }
}

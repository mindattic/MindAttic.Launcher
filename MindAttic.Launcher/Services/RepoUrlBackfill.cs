namespace MindAttic.Launcher.Services;

/// <summary>
/// Fills in <see cref="Models.Project.RepoUrl"/> for projects registered before
/// the GitHub-topic filter existed. Without a RepoUrl, <see cref="GitHubRepoRef.Parse"/>
/// has nothing to match against <see cref="TopicRepoSync"/>'s set, so
/// <see cref="ProjectRoster.Sorted(Models.AppSettings, IReadOnlySet{string}?)"/> excludes the
/// project from every menu once the topic filter is active — even when it genuinely
/// carries the topic on GitHub. Resolves each blank RepoUrl from the project's local
/// <c>origin</c> remote (same lookup <see cref="Menus.DiscoverProjectsMenu"/> uses for new
/// repos) and persists it once, so the next launch's filter can see it.
/// </summary>
public static class RepoUrlBackfill
{
    public static void Run(SettingsStore store, Func<string, string?> resolveRemoteUrl)
    {
        var settings = store.Load();

        var resolved = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in settings.Projects ?? [])
        {
            if (!string.IsNullOrWhiteSpace(p.RepoUrl)) continue;
            if (resolveRemoteUrl(p.Path) is { } url && !string.IsNullOrWhiteSpace(url))
                resolved[p.Name] = url;
        }
        if (resolved.Count == 0) return;

        store.Update(s =>
        {
            foreach (var p in s.Projects ?? [])
                if (resolved.TryGetValue(p.Name, out var url))
                    p.RepoUrl = url;
        });
    }

    /// <summary>
    /// A repo renamed on GitHub keeps its old RepoUrl (and local origin), so
    /// <see cref="GitHubRepoRef.Parse"/> never matches the tagged set under the new name. For each
    /// project whose RepoUrl is parseable but not in <paramref name="tagged"/>, asks
    /// <paramref name="resolveCurrentFullName"/> (GitHub redirects a renamed repo) for the current
    /// <c>owner/repo</c>; when that one is tagged, rewrites RepoUrl to it. Returns the healed
    /// projects as (path, new url) so the caller can also repoint the local origin remote.
    /// </summary>
    public static IReadOnlyList<(string Path, string Url)> HealRenamed(
        SettingsStore store, IReadOnlySet<string> tagged, Func<string, string?> resolveCurrentFullName)
    {
        var healed = new Dictionary<string, (string Path, string Url)>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in store.Load().Projects ?? [])
        {
            if (GitHubRepoRef.Parse(p.RepoUrl) is not { } full || tagged.Contains(full)) continue;
            if (resolveCurrentFullName(full)?.ToLowerInvariant() is { } current && current != full && tagged.Contains(current))
                healed[p.Name] = (p.Path, $"https://github.com/{current}.git");
        }
        if (healed.Count == 0) return [];

        store.Update(s =>
        {
            foreach (var p in s.Projects ?? [])
                if (healed.TryGetValue(p.Name, out var h))
                    p.RepoUrl = h.Url;
        });
        return [.. healed.Values];
    }
}

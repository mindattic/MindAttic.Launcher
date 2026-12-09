using System.Text.Json;
using MindAttic.Launcher.Models;

namespace MindAttic.Launcher.Services;

/// <summary>
/// What a project can ship, and the command that ships it (M.LNCH-T249). The Launcher owns no deploy pipeline
/// (M.LNCH-LAW-5): every action here hands off to the engine that owns it.
/// <list type="bullet">
/// <item><b>Release</b> (a local app build into the Release folder): <c>shared\release-app.ps1 -Repo &lt;name&gt;</c>,
/// the same script <c>/release</c> runs.</item>
/// <item><b>Publish site/app</b> (online): <c>MindAttic.Deploy site|app --slug &lt;slug&gt;</c> for every entry in
/// MindAttic.Deploy's <c>projects.json</c> whose <c>sourceDir</c> lives in this repo.</item>
/// <item><b>Publish mod</b>: a repo with <c>nexus.json</c> or <c>thunderstore.toml</c>. Its flow writes a changelog and
/// reviews the README, which needs an agent, so the Launcher opens an agent tab with <c>/publish</c> as its prompt.</item>
/// </list>
/// </summary>
public sealed class ShipTargets
{
    /// <summary>workspace-repos.json kinds that have no app to release (release-app.ps1 -All skips the same ones).</summary>
    private static readonly HashSet<string> NoReleaseKinds = new(StringComparer.OrdinalIgnoreCase) { "library", "site", "hardware", "mod" };

    public sealed record DeployEntry(string Mode, string Slug, string SourceDir);

    private readonly string workspace;
    private readonly Dictionary<string, string> kinds;
    private readonly List<DeployEntry> deployEntries;

    public ShipTargets(string workspace, IReadOnlyDictionary<string, string> kinds, IEnumerable<DeployEntry> deployEntries)
    {
        this.workspace = workspace;
        this.kinds = new Dictionary<string, string>(kinds, StringComparer.OrdinalIgnoreCase);
        this.deployEntries = deployEntries.ToList();
    }

    /// <summary>Reads both catalogs from the workspace; a missing or broken file just means "nothing known".</summary>
    public static ShipTargets Load(string? workspace = null)
    {
        workspace ??= ExePath.WorkspaceRoot;
        return new ShipTargets(
            workspace,
            ReadKinds(Path.Combine(workspace, "docs", "workspace-repos.json")),
            ReadDeployEntries(Path.Combine(workspace, "MindAttic.Deploy", "projects.json")));
    }

    public string DeployRepo => Path.Combine(workspace, "MindAttic.Deploy");

    /// <summary>The repo's kind from workspace-repos.json (app, unity, unreal, mod, site, library, hardware), or null.</summary>
    public string? KindOf(string repoName) => kinds.TryGetValue(repoName, out var k) ? k : null;

    /// <summary>
    /// True when <c>/release</c> has something to build: a known app-like kind, or (for a repo the catalog doesn't
    /// list) a <c>run.ps1</c> at its root. Mods never release locally; they go online with Publish.
    /// </summary>
    public bool CanRelease(Project project)
    {
        if (IsMod(project.Path)) return false;
        var kind = KindOf(project.Name);
        if (kind is not null) return !NoReleaseKinds.Contains(kind);
        return File.Exists(Path.Combine(project.Path, "run.ps1"));
    }

    public static bool IsMod(string repoPath) =>
        File.Exists(Path.Combine(repoPath, "nexus.json")) || File.Exists(Path.Combine(repoPath, "thunderstore.toml"));

    /// <summary>MindAttic.Deploy entries whose sourceDir is this repo or a folder inside it.</summary>
    public IReadOnlyList<DeployEntry> DeployEntriesFor(Project project)
    {
        var repo = Normalize(project.Path);
        return deployEntries
            .Where(e =>
            {
                var src = Normalize(Path.GetFullPath(Path.Combine(DeployRepo, e.SourceDir)));
                return string.Equals(src, repo, StringComparison.OrdinalIgnoreCase)
                    || src.StartsWith(repo + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
            })
            .ToList();
    }

    public IReadOnlyList<DeployEntry> AllDeployEntries => deployEntries;

    /// <summary>The release-app.ps1 to run: MindAttic.Agency's copy first, then the workspace mirror (as /release does).</summary>
    public string? ReleaseScript =>
        new[]
        {
            Path.Combine(workspace, "MindAttic.Agency", "shared", "release-app.ps1"),
            Path.Combine(workspace, "mindattic-agent-standard", "shared", "release-app.ps1"),
        }.FirstOrDefault(File.Exists);

    /// <summary><c>powershell -File release-app.ps1 -Repo X [-DryRun]</c>, or <c>-All</c> when <paramref name="repoName"/> is null.</summary>
    public IReadOnlyList<string>? ReleaseCommand(string? repoName, bool dryRun)
    {
        if (ReleaseScript is not { } script) return null;
        var cmd = new List<string> { "powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-NoExit", "-File", script };
        if (repoName is null) cmd.Add("-All");
        else { cmd.Add("-Repo"); cmd.Add(repoName); }
        if (dryRun) cmd.Add("-DryRun");
        return cmd;
    }

    /// <summary>
    /// The MindAttic.Deploy invocation for one entry (or every site and app when <paramref name="entry"/> is null):
    /// the installed exe in the Release folder when there is one, otherwise the repo's own <c>npm run deploy</c>.
    /// Wrapped in <c>cmd /k</c> so the tab stays open on the result.
    /// </summary>
    public IReadOnlyList<string> PublishCommand(DeployEntry? entry, bool dryRun)
    {
        var exe = Path.Combine(SetupConfig.Current.ReleaseAppFolder("MindAttic.Deploy"), "MindAttic.Deploy.exe");
        var dry = dryRun ? " --dry-run" : "";
        string line;
        if (File.Exists(exe))
            line = entry is null ? $"\"{exe}\" all{dry}" : $"\"{exe}\" {entry.Mode} --slug {entry.Slug}{dry}";
        else if (entry is null)
            line = $"npm run deploy -- --sites{dry} && npm run deploy -- --apps --include-disabled{dry}";
        else
            line = $"npm run deploy -- --{entry.Mode} {entry.Slug}{dry}";
        return ["cmd", "/k", line];
    }

    private static string Normalize(string path) => path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

    internal static Dictionary<string, string> ReadKinds(string file)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (!File.Exists(file)) return map;
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            if (!doc.RootElement.TryGetProperty("Repos", out var repos) || repos.ValueKind != JsonValueKind.Array) return map;
            foreach (var r in repos.EnumerateArray())
            {
                if (r.TryGetProperty("Name", out var n) && n.GetString() is { Length: > 0 } name
                    && r.TryGetProperty("Kind", out var k) && k.GetString() is { Length: > 0 } kind)
                    map[name] = kind;
            }
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { }
        return map;
    }

    internal static List<DeployEntry> ReadDeployEntries(string file)
    {
        var list = new List<DeployEntry>();
        try
        {
            if (!File.Exists(file)) return list;
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            foreach (var (prop, mode) in new[] { ("sites", "site"), ("apps", "app") })
            {
                if (!doc.RootElement.TryGetProperty(prop, out var arr) || arr.ValueKind != JsonValueKind.Array) continue;
                foreach (var e in arr.EnumerateArray())
                {
                    if (e.TryGetProperty("disabled", out var d) && d.ValueKind == JsonValueKind.True) continue;
                    if (e.TryGetProperty("slug", out var s) && s.GetString() is { Length: > 0 } slug
                        && e.TryGetProperty("sourceDir", out var sd) && sd.GetString() is { Length: > 0 } src)
                        list.Add(new DeployEntry(mode, slug, src));
                }
            }
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { }
        return list;
    }
}

using System.Diagnostics;
using MindAttic.Launcher.Models;

namespace MindAttic.Launcher.Services;

/// <summary>
/// "Download one app; it fetches what it needs when it needs it" (M.LNCH-T235): a roster repo (tagged with the setup's
/// topic on GitHub) that isn't on this machine yet is still offered, marked <see cref="NotClonedNote"/>, and opening a CLI
/// on it clones it first through <c>mindattic-agent-standard\clone-repo.ps1</c> (the only sanctioned way to add a repo to
/// the workspace; never a bare <c>git clone</c>), then starts the CLI there.
/// </summary>
public sealed class MissingRepoClone
{
    public const string NotClonedNote = "not on this machine yet";

    /// <summary>Runs <paramref name="script"/> with <paramref name="args"/>, every output line to <paramref name="onLine"/>;
    /// null exit code means it ran past <paramref name="timeout"/> and was stopped.</summary>
    public delegate int? ScriptRunner(string script, IReadOnlyList<string> args, Action<string> onLine, TimeSpan timeout);

    private readonly SetupConfig setup;
    private readonly TimeSpan timeout;
    private readonly ScriptRunner run;

    public MissingRepoClone(SetupConfig setup, int timeoutMinutes, ScriptRunner? runner = null)
    {
        this.setup = setup;
        timeout = TimeSpan.FromMinutes(Math.Max(1, timeoutMinutes));
        run = runner ?? RunPowerShell;
    }

    public static MissingRepoClone FromSettings(AppSettings settings) =>
        new(SetupConfig.Load(), settings.CloneRepoTimeoutMinutes);

    /// <summary><c>{workspace}\mindattic-agent-standard\clone-repo.ps1</c>.</summary>
    public string ScriptPath => Path.Combine(setup.Workspace, "mindattic-agent-standard", "clone-repo.ps1");

    /// <summary>No folder, or an empty one: nothing on this machine to start a CLI in yet.</summary>
    public static bool NeedsClone(string path)
    {
        try
        {
            return !Directory.Exists(path) || !Directory.EnumerateFileSystemEntries(path).Any();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>A project that can be cloned: it has a GitHub remote and nothing on disk where it belongs.</summary>
    public static bool CanClone(Project project) =>
        GitHubRepoRef.Parse(project.RepoUrl) is not null
        && !string.IsNullOrWhiteSpace(Path.GetDirectoryName(project.Path))
        && NeedsClone(project.Path);

    /// <summary>
    /// The setup owner's tagged repos that neither the roster (settings.json) holds nor this machine has a folder for, as
    /// unsaved placeholder projects under the workspace, described <see cref="NotClonedNote"/>. Null
    /// <paramref name="tagged"/> (no token, GitHub unreachable) knows of none.
    /// </summary>
    public IReadOnlyList<Project> NotCloned(AppSettings settings, IReadOnlySet<string>? tagged)
    {
        if (tagged is null) return [];
        var registered = (settings.Projects ?? [])
            .Select(p => GitHubRepoRef.Parse(p.RepoUrl))
            .OfType<string>()
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return tagged
            .Where(full => string.Equals(OwnerOf(full), setup.GitHubOwner, StringComparison.OrdinalIgnoreCase))
            .Where(full => !registered.Contains(full))
            .Select(Placeholder)
            .Where(p => NeedsClone(p.Path))
            .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// The project a CLI asked to start at <paramref name="path"/> belongs to, when that path is a roster repo still to
    /// clone: a registered project at that path, else a tagged repo not on this machine (<paramref name="fetchTagged"/> is
    /// only called then). Null when the path isn't one to clone.
    /// </summary>
    public Project? FindForPath(string path, AppSettings settings, Func<IReadOnlySet<string>?> fetchTagged)
    {
        if (!NeedsClone(path)) return null;
        var full = Normalize(path);
        var registered = (settings.Projects ?? []).FirstOrDefault(p => string.Equals(Normalize(p.Path), full, StringComparison.OrdinalIgnoreCase));
        if (registered is not null) return CanClone(registered) ? registered : null;
        return NotCloned(settings, fetchTagged()).FirstOrDefault(p => string.Equals(Normalize(p.Path), full, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>clone-repo.ps1's arguments for <paramref name="project"/>: its GitHub owner with the folder name it lives
    /// under (GitHub's names aren't case-sensitive, so the folder keeps the project's casing), into the folder's parent,
    /// tagged with the setup's topic, without restarting the Launcher menu this may be running in.</summary>
    public IReadOnlyList<string> CloneArguments(Project project)
    {
        var full = GitHubRepoRef.Parse(project.RepoUrl)
                   ?? throw new InvalidOperationException($"{project.Name} has no GitHub remote to clone from.");
        var folder = Path.GetFullPath(project.Path).TrimEnd('\\', '/');
        return
        [
            "-Repo", $"{OwnerOf(full)}/{Path.GetFileName(folder)}",
            "-WorkspaceRoot", Path.GetDirectoryName(folder)!,
            "-Topic", setup.Topic,
            "-NoRestartLauncher",
        ];
    }

    /// <summary>Clones <paramref name="project"/> through clone-repo.ps1, its output to <paramref name="onLine"/>.
    /// Null on success, else why it failed.</summary>
    public string? Clone(Project project, Action<string> onLine)
    {
        if (!File.Exists(ScriptPath)) return $"clone-repo.ps1 not found at {ScriptPath}";
        IReadOnlyList<string> args;
        try { args = CloneArguments(project); }
        catch (InvalidOperationException ex) { return ex.Message; }

        int? exit;
        try { exit = run(ScriptPath, args, onLine, timeout); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { return $"couldn't run clone-repo.ps1: {ex.Message}"; }

        if (exit is null) return $"clone-repo.ps1 was still running after {timeout.TotalMinutes:0} minute(s) and was stopped";
        if (exit != 0) return $"clone-repo.ps1 failed (exit {exit})";
        return NeedsClone(project.Path) ? $"clone-repo.ps1 finished but {project.Path} is still empty" : null;
    }

    /// <summary>Adds a cloned placeholder to the roster so it's an ordinary project from now on; a registered one is left as is.</summary>
    public static Project Register(SettingsStore store, Project project)
    {
        if (ProjectRoster.FindByName(store.Load(), project.Name) is { } existing) return existing;
        var added = new Project { Name = project.Name, Repo = project.Repo, RepoUrl = project.RepoUrl, Path = project.Path };
        store.Update(s => (s.Projects ??= []).Add(added));
        return added;
    }

    private Project Placeholder(string fullName)
    {
        var name = WorkspaceCloneService.DeriveRepoName(fullName);
        return new Project
        {
            Name = name,
            Repo = name,
            RepoUrl = $"https://github.com/{fullName}",
            Path = Path.Combine(setup.Workspace, name),
            Description = NotClonedNote,
        };
    }

    private static string OwnerOf(string fullName) => fullName[..Math.Max(0, fullName.IndexOf('/'))];

    private static string Normalize(string path)
    {
        try { return Path.GetFullPath(path).TrimEnd('\\', '/'); }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { return path.TrimEnd('\\', '/'); }
    }

    private static int? RunPowerShell(string script, IReadOnlyList<string> args, Action<string> onLine, TimeSpan timeout)
    {
        var psi = new ProcessStartInfo("powershell.exe")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        foreach (var a in new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", script }) psi.ArgumentList.Add(a);
        foreach (var a in args) psi.ArgumentList.Add(a);

        using var p = Process.Start(psi) ?? throw new InvalidOperationException("powershell.exe did not start");
        var gate = new object();
        void Line(object _, DataReceivedEventArgs e) { if (e.Data is { } d) lock (gate) onLine(d); }
        p.OutputDataReceived += Line;
        p.ErrorDataReceived += Line;
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();
        if (!p.WaitForExit(timeout))
        {
            try { p.Kill(entireProcessTree: true); } catch { /* already gone */ }
            return null;
        }
        p.WaitForExit();
        return p.ExitCode;
    }
}

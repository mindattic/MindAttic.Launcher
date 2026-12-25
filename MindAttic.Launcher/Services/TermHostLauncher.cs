using System.Text;

namespace MindAttic.Launcher.Services;

/// <summary>
/// Where the Orchestrator's TermHost is installed and how a command line is quoted for it (M.LNCH-T82, M.LNCH-T85). The Launcher
/// never starts one itself: only the Orchestrator daemon starts a CLI (M.LNCH-T266, <see cref="EngineApi"/>), and what a CLI bills
/// is its ClaudeLaunchEnv's to set, never the Launcher's (M.LNCH-T261). The install folder and the version-folder naming mirror
/// its <c>TermHostInstalls.ResolveExe</c>.
/// </summary>
public static class TermHostLauncher
{
    public const string HostPathVariable = "MINDATTIC_TERMHOST";
    public const string FolderName = "TermHost";
    public const string ExeName = "MindAttic.Orchestrator.TermHost.exe";
    public const string StartedMessage = "Started in the background; it will appear in the Orchestrator dashboard.";

    /// <summary>The install folders to look in, in the Orchestrator's order: its folder in the Release folder
    /// (<c>&lt;Release folder&gt;\MindAttic.Orchestrator</c>, MAT-T550), then <c>%LOCALAPPDATA%\Programs\MindAttic.Orchestrator</c>.</summary>
    public static IReadOnlyList<string> InstallDirs()
    {
        var dirs = new List<string> { SetupConfig.Current.ReleaseAppFolder("MindAttic.Orchestrator") };
        if (Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) is { Length: > 0 } local)
            dirs.Add(Path.Combine(local, "Programs", "MindAttic.Orchestrator"));
        return dirs;
    }

    /// <summary>The TermHost exe to start (M.LNCH-T85), as the Orchestrator's <c>TermLauncher.FindHost</c> finds it: the file
    /// <c>MINDATTIC_TERMHOST</c> names when it exists, else the newest install under each of <see cref="InstallDirs"/>; null when none.</summary>
    public static string? ResolveExe()
    {
        if (Environment.GetEnvironmentVariable(HostPathVariable) is { Length: > 0 } named && File.Exists(named.Trim()))
            return Path.GetFullPath(named.Trim());
        foreach (var dir in InstallDirs())
            if (ResolveExe(dir) is { } exe) return exe;
        return null;
    }

    /// <summary>The newest installed TermHost exe under <paramref name="installDir"/>\TermHost\&lt;version&gt;\, or null.
    /// Folders are named <c>major.minor.patch[-yyyyMMddHHmmss]</c>; the newest is by version, then stamp, then name.</summary>
    public static string? ResolveExe(string installDir)
    {
        var root = Path.Combine(installDir, FolderName);
        if (!Directory.Exists(root)) return null;
        try
        {
            return Directory.EnumerateDirectories(root)
                .Select(dir => (dir, name: Path.GetFileName(dir), parsed: ParseFolder(Path.GetFileName(dir))))
                .Where(x => x.parsed is not null && File.Exists(Path.Combine(x.dir, ExeName)))
                .OrderBy(x => x.parsed!.Value.Version).ThenBy(x => x.parsed!.Value.Stamp, StringComparer.Ordinal).ThenBy(x => x.name, StringComparer.Ordinal)
                .Select(x => Path.Combine(x.dir, ExeName))
                .LastOrDefault();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    private static (Version Version, string Stamp)? ParseFolder(string name)
    {
        var dash = name.IndexOf('-');
        var versionText = dash < 0 ? name : name[..dash];
        var stamp = dash < 0 ? "" : name[(dash + 1)..];
        if (!Version.TryParse(versionText, out var version) || version.Major < 0 || version.Minor < 0) return null;
        if (stamp.Length > 0 && (stamp.Length != 14 || !stamp.All(char.IsAsciiDigit))) return null;
        return (version, stamp);
    }

    /// <summary>Windows command line for <paramref name="command"/>, each argument quoted by the CreateProcess rules.</summary>
    public static string CommandLine(IReadOnlyList<string> command) => string.Join(' ', command.Select(Quote));

    private static string Quote(string arg)
    {
        if (arg.Length > 0 && !arg.Any(c => char.IsWhiteSpace(c) || c == '"')) return arg;
        var sb = new StringBuilder("\"");
        var backslashes = 0;
        foreach (var c in arg)
        {
            if (c == '\\') { backslashes++; continue; }
            if (c == '"') sb.Append('\\', backslashes * 2 + 1).Append('"');
            else sb.Append('\\', backslashes).Append(c);
            backslashes = 0;
        }
        return sb.Append('\\', backslashes * 2).Append('"').ToString();
    }
}

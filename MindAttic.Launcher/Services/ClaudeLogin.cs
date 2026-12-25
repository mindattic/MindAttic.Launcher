namespace MindAttic.Launcher.Services;

/// <summary>
/// Which Claude login a CLI runs under (M.LNCH-T52). Claude Code reads its login from
/// <c>CLAUDE_CONFIG_DIR</c> at process start: unset is the global login (<c>~/.claude</c>), a path is a
/// per-account login such as <c>%USERPROFILE%\.claude-accounts\&lt;email&gt;</c>. The Orchestrator daemon sets it
/// on the CLI it starts (M.LNCH-T267); this only names the login to ask for.
/// </summary>
public static class ClaudeLogin
{
    public const string ConfigDirVariable = "CLAUDE_CONFIG_DIR";

    /// <summary>The login the host starts with: whatever CLAUDE_CONFIG_DIR it inherited ("" when none).</summary>
    public static string Initial(string? inherited) => inherited?.Trim() ?? "";

    /// <summary>The login a host's explicit <c>--config-dir</c> names: "" when it's the global login's own folder
    /// (<c>~/.claude</c>, how a scoped Launcher passes the global login), else the folder as given.</summary>
    public static string FromOption(string configDir, string? globalConfigDir = null)
    {
        var dir = configDir.Trim();
        var global = globalConfigDir ?? ClaudeResume.GlobalConfigDir;
        return string.Equals(Full(dir), Full(global), StringComparison.OrdinalIgnoreCase) ? "" : dir;

        static string Full(string path)
        {
            try { return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)); }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { return path; }
        }
    }

    /// <summary>A short name for <paramref name="configDir"/> to show in the tab: the folder name, or "the global login".</summary>
    public static string Describe(string configDir) =>
        string.IsNullOrWhiteSpace(configDir)
            ? "the global login"
            : Path.GetFileName(configDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)) is { Length: > 0 } name
                ? name
                : configDir;
}

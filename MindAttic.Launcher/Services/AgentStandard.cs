namespace MindAttic.Launcher.Services;

/// <summary>
/// Where the shared MindAttic agent standard's scripts live in a workspace: the <c>MindAttic.Agency</c> repo, or the
/// <c>mindattic-agent-standard</c> copy at the workspace root when Agency (or the file asked for) isn't there.
/// </summary>
public static class AgentStandard
{
    public const string AgencyDirName = "MindAttic.Agency";
    public const string CopyDirName = "mindattic-agent-standard";

    /// <summary>The folder holding <paramref name="file"/>, Agency first; Agency's when neither has it.</summary>
    public static string FolderWith(string workspace, string file)
    {
        var agency = Path.Combine(workspace, AgencyDirName);
        var copy = Path.Combine(workspace, CopyDirName);
        return !File.Exists(Path.Combine(agency, file)) && File.Exists(Path.Combine(copy, file)) ? copy : agency;
    }

    /// <summary>The full path of <paramref name="file"/> in <see cref="FolderWith"/>'s folder.</summary>
    public static string PathTo(string workspace, string file) => Path.Combine(FolderWith(workspace, file), file);
}

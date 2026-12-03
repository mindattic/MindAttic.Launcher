using System.Text.Json;

namespace MindAttic.Launcher.Services;

/// <summary>
/// What the machine's setup recorded about where the roster comes from (M.ORCH-T2612):
/// <c>%LOCALAPPDATA%\MindAttic\Setup\setup.json</c> holding <c>{GitHubOwner, Topic, Workspace}</c>. Any field the file
/// lacks (or the whole file, on a machine set up before it existed) falls back to mindattic / wip / the workspace root.
/// </summary>
public sealed record SetupConfig(string GitHubOwner, string Topic, string Workspace)
{
    public const string DefaultOwner = "mindattic";

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MindAttic", "Setup", "setup.json");

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private sealed record Raw(string? GitHubOwner, string? Topic, string? Workspace);

    /// <summary>Reads <paramref name="path"/> (default <see cref="DefaultPath"/>); an unreadable or malformed file is the defaults.</summary>
    public static SetupConfig Load(string? path = null, string? defaultWorkspace = null)
    {
        Raw? raw = null;
        try
        {
            var file = path ?? DefaultPath;
            if (File.Exists(file)) raw = JsonSerializer.Deserialize<Raw>(File.ReadAllText(file), JsonOptions);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // A setup still writing the file, or a hand-edit gone wrong: the defaults keep the Launcher usable.
        }

        return new SetupConfig(
            OrDefault(raw?.GitHubOwner, DefaultOwner),
            OrDefault(raw?.Topic, TopicRepoSync.Topic),
            OrDefault(raw?.Workspace, defaultWorkspace ?? ExePath.WorkspaceRoot).TrimEnd('\\', '/'));
    }

    private static string OrDefault(string? value, string fallback) =>
        string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
}

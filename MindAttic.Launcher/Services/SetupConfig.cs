using System.Text.Json;

namespace MindAttic.Launcher.Services;

/// <summary>
/// What the machine's setup recorded (M.ORCH-T2612, M.ORCH-T2620): <c>%LOCALAPPDATA%\MindAttic\Setup\setup.json</c>
/// holding <c>{GitHubOwner, Topic, Workspace, TempFolder, ReleaseFolder}</c>, with the user environment variables
/// <c>MINDATTIC_WORKSPACE</c> / <c>MINDATTIC_TEMP</c> / <c>MINDATTIC_RELEASE</c> ahead of the file. Any value missing (or the whole file, on a
/// machine set up before it existed) falls back to mindattic / wip / the folder above the Launcher repo or
/// <c>D:\Projects\MindAttic</c> / <c>R:\</c> - the same order as mindattic-agent-standard's <c>shared\paths.ps1</c>.
/// </summary>
public sealed record SetupConfig(string GitHubOwner, string Topic, string Workspace, string TempFolder = SetupConfig.DefaultTempFolder)
{
    public const string DefaultOwner = "mindattic";
    public const string DefaultTopic = "wip";
    public const string DefaultWorkspace = @"D:\Projects\MindAttic";
    public const string DefaultTempFolder = @"R:\";
    public const string WorkspaceVariable = "MINDATTIC_WORKSPACE";
    public const string TempVariable = "MINDATTIC_TEMP";
    public const string ReleaseVariable = "MINDATTIC_RELEASE";

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MindAttic", "Setup", "setup.json");

    private static readonly Lazy<SetupConfig> current = new(() => Load());

    /// <summary>This machine's setup, read once per process.</summary>
    public static SetupConfig Current => current.Value;

    /// <summary>
    /// Where deployed apps lived before MAT-T550: <c>&lt;TempFolder&gt;\MindAttic\Apps\&lt;repo&gt;\{Debug,Release}</c>.
    /// Superseded by <see cref="ReleaseFolder"/>; kept until the apps are migrated.
    /// </summary>
    public string AppsRoot => Path.Combine(TempFolder, "MindAttic", "Apps");

    private string? releaseFolder;

    /// <summary>
    /// The Release folder: every app's one deployed Release build, flat, as <c>&lt;ReleaseFolder&gt;\&lt;repo&gt;</c>
    /// (MAT-T550). <c>MINDATTIC_RELEASE</c>, then setup.json <c>ReleaseFolder</c>, then <c>&lt;TempFolder&gt;\Apps</c>.
    /// </summary>
    public string ReleaseFolder
    {
        get => releaseFolder ?? DefaultReleaseFolder(TempFolder);
        init => releaseFolder = value;
    }

    /// <summary>One app's deployed folder, <c>&lt;ReleaseFolder&gt;\&lt;repo&gt;</c>.</summary>
    public string ReleaseAppFolder(string repo)
    {
        if (string.IsNullOrWhiteSpace(repo))
            throw new ArgumentException("Repo name is required.", nameof(repo));
        return Path.Combine(ReleaseFolder, repo);
    }

    /// <summary>The Release folder when neither the environment nor setup.json names one: <c>&lt;TempFolder&gt;\Apps</c>.</summary>
    public static string DefaultReleaseFolder(string tempFolder) => Path.Combine(tempFolder, "Apps");

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private sealed record Raw(string? GitHubOwner, string? Topic, string? Workspace, string? TempFolder, string? ReleaseFolder);

    /// <summary>
    /// Reads <paramref name="path"/> (default <see cref="DefaultPath"/>); an unreadable or malformed file is the defaults.
    /// <paramref name="environment"/> looks up the environment variables (default: the process environment).
    /// </summary>
    public static SetupConfig Load(string? path = null, string? defaultWorkspace = null, Func<string, string?>? environment = null)
    {
        environment ??= Environment.GetEnvironmentVariable;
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
            OrDefault(raw?.Topic, DefaultTopic),
            NormalizeFolder(FirstSet(environment(WorkspaceVariable), raw?.Workspace)
                            ?? defaultWorkspace ?? ExePath.RepoParent ?? DefaultWorkspace),
            NormalizeFolder(FirstSet(environment(TempVariable), raw?.TempFolder) ?? DefaultTempFolder))
        {
            releaseFolder = FirstSet(environment(ReleaseVariable), raw?.ReleaseFolder) is { } release ? NormalizeFolder(release) : null
        };
    }

    /// <summary>Trims and drops the trailing separator, except on a drive root (<c>R:\</c>).</summary>
    public static string NormalizeFolder(string folder)
    {
        var trimmed = folder.Trim().TrimEnd('\\', '/');
        return trimmed.Length == 2 && trimmed[1] == ':' ? trimmed + @"\" : trimmed;
    }

    private static string? FirstSet(params string?[] values) =>
        values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));

    private static string OrDefault(string? value, string fallback) =>
        string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
}

using MindAttic.Vault.Settings.Manifest;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MindAttic.Launcher.Models;

/// <summary>The Launcher's settings (%APPDATA%\MindAttic\MindAttic.Launcher\settings.json), edited in MindAttic.Vault.Desktop.
/// API keys are the shared named keys (Keys tab); the GitHub token is in Vault's Tokens credentials.</summary>
[SettingsApp(Services.SettingsStore.AppBucket, "MindAttic.Launcher", Icon = "rocket",
    Description = "Project roster, agent CLIs and terminal integration for the MindAttic workspace.")]
[UsesCredential("claude", Purpose = "Claude Code CLI (unless logged into claude.ai)")]
[UsesCredential("gemini", Purpose = "Gemini CLI")]
[UsesCredential("grok", Purpose = "Grok CLI")]
[UsesCredential("kimi", Purpose = "Kimi CLI (synced into its own config)")]
public sealed class AppSettings
{
    [Setting("Windows Terminal settings file", Group = "Terminal", Order = 1,
        Help = "Windows Terminal's settings.json, used to add each project's tab color scheme. Empty: tab colors aren't written.")]
    [PathPicker(PathKind.File, Filter = "settings.json|settings.json|JSON|*.json")]
    public string? WindowsTerminalSettingsPath { get; set; }
    [Setting("Agent CLIs", Group = "Agent CLIs", Order = 1,
        Help = "Each CLI the menus can start. The model is the --model in its run command; remove --model to use the CLI default.")]
    [SettingCollection(ItemName = "agent CLI", ItemLabel = nameof(AgentProvider.Name))]
    public List<AgentProvider> AgentProviders { get; set; } = new();

    /// <summary>How long the Launcher waits for the Orchestrator daemon to answer a CLI start (M.LNCH-T265).</summary>
    [Setting("Daemon answer time limit (seconds)", Group = "Agent CLIs", Order = 2,
        Help = "Every CLI is started by the Orchestrator daemon; the Launcher asks it and waits this long for an answer before saying it isn't running.")]
    public int EngineTimeoutSeconds { get; set; } = 10;
    [Setting("Projects", Group = "Projects", Order = 1,
        Help = "The roster. Repos tagged 'wip' on GitHub are added and removed automatically on every launch.")]
    [SettingCollection(ItemName = "project", ItemLabel = nameof(Project.Name))]
    public List<Project> Projects { get; set; } = new();

    /// <summary>
    /// Full paths of git repos under the MindAttic root that the user chose to
    /// never auto-add to the roster ("never ask again" during startup discovery).
    /// <see cref="Services.ProjectDiscovery"/> excludes these from its candidate
    /// list so a deliberately-unmanaged repo isn't re-offered every launch.
    /// </summary>
    [Setting("Never offer these repos", Group = "Projects", Order = 2, Help = "Repo folders startup discovery won't offer to add.")]
    public List<string>? DiscoveryIgnore { get; set; }

    /// <summary>How long opening a CLI on a roster repo that isn't on this machine yet may spend cloning it (M.LNCH-T235).</summary>
    [Setting("Clone time limit (minutes)", Group = "Projects", Order = 3,
        Help = "Opening a CLI on a roster repo that isn't on this machine yet clones it first through clone-repo.ps1; a clone still running after this long is stopped and reported as failed.")]
    public int CloneRepoTimeoutMinutes { get; set; } = 30;

    // ---- Backup (M.LNCH-T128; Azure SQL since M.LNCH-T137) ----

    /// <summary>
    /// The local SQL Server settings this replaced (M.LNCH-T137): the instance list, "skip unreachable
    /// instances" and the sqlcmd login timeout. Local SQL Server is retired; <see cref="Services.SettingsStore"/>
    /// drops these keys from settings.json on load, along with the backupUpload* keys of the removed Azure blob
    /// upload (M.LNCH-T163).
    /// </summary>
    internal static readonly string[] RetiredKeys =
        ["backupSqlInstances", "backupSqlSkipUnreachableInstances", "backupSqlLoginTimeoutSeconds",
         "backupUploadEnabled", "backupUploadStorageAccount", "backupUploadContainer", "backupUploadKeepNights",
         "backupUploadTimeoutHours", "backupUploadProgressMinutes"];

    /// <summary>
    /// How long the backup waits for a paused serverless Azure SQL database to wake (through kickstart.ps1)
    /// before giving up on it.
    /// </summary>
    [Setting("Azure SQL wake timeout (seconds)", Group = "Backup", Order = 1,
        Help = "Each project's Azure SQL database (its Databases list) is exported to Databases\\<server>\\<db>.sql, schema and data. A paused serverless database is woken first; this is how long the wake may take.")]
    public int BackupAzureSqlWakeTimeoutSeconds { get; set; } = Services.AzureSqlExportService.DefaultWakeTimeoutSeconds;

    /// <summary>
    /// Captures top-level settings keys this app doesn't model (e.g. the "mobile"
    /// block a sibling tool writes) so a Save — triggered by any in-app change —
    /// round-trips them instead of silently wiping them. See
    /// <see cref="Project.Extra"/> for the per-project equivalent.
    /// </summary>
    [JsonExtensionData]
    [SettingIgnore]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

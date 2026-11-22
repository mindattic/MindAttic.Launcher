using System.Text.Json;
using MindAttic.Launcher.Models;
using MindAttic.Vault.Settings;

namespace MindAttic.Launcher.Services;

/// <summary>
/// Loads and saves AppSettings via MindAttic.Vault. Settings live at
/// %APPDATA%\MindAttic\MindAttic.Launcher\settings.json.
/// </summary>
public sealed class SettingsStore
{
    public const string AppBucket = "MindAttic.Launcher";

    // Legacy file that the original PowerShell scripts read from. Used as a
    // one-time seed source if the Vault settings.json is missing on first run.
    // Resolved at runtime from the repo root so the seed still works when the
    // checkout isn't on D:\ — falls back to the historical D:\ path when no
    // repo root is detectable (e.g. running the published exe in isolation).
    public static string DefaultLegacySettingsPath { get; } = ResolveLegacySettingsPath();

    private static string ResolveLegacySettingsPath()
    {
        var root = ExePath.RepoRoot;
        return root is null
            ? @"D:\Projects\MindAttic\settings.json"
            : Path.Combine(root, "settings.json");
    }

    private static readonly JsonSerializerOptions LegacyReadOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly JsonSettingsStore<AppSettings> store;
    private readonly string? legacySettingsPath;

    public SettingsStore()
        : this(JsonSettingsStore<AppSettings>.ForApp(AppBucket), DefaultLegacySettingsPath)
    {
    }

    public SettingsStore(JsonSettingsStore<AppSettings> store)
        : this(store, legacySettingsPath: null)
    {
    }

    public SettingsStore(JsonSettingsStore<AppSettings> store, string? legacySettingsPath)
    {
        this.store = store;
        this.legacySettingsPath = legacySettingsPath;
    }

    public string SettingsFilePath => store.FilePath;

    public AppSettings Load()
    {
        if (!store.Exists())
            SeedFromLegacyIfPresent();

        var settings = store.LoadOrSeed();
        if (DropRetiredKeys(settings))
        {
            try { store.Save(settings); } catch { /* read-only or locked: dropped again next load */ }
        }
        return Known(settings);
    }

    /// <summary>
    /// Removes the local-SQL-Server keys M.LNCH-T137 retired (the backup's instance list and sqlcmd settings at the
    /// top, each project's <c>sqlServer</c>). They'd otherwise ride along forever in the unknown-key bags that keep
    /// other tools' keys. Returns whether anything was removed.
    /// </summary>
    internal static bool DropRetiredKeys(AppSettings settings)
    {
        var changed = false;
        if (settings.Extra is { } extra)
            foreach (var key in AppSettings.RetiredKeys)
                changed |= extra.Remove(key);
        foreach (var p in settings.Projects ?? [])
            if (p.Extra is { } pe)
                changed |= pe.Remove("sqlServer");
        return changed;
    }

    public void Save(AppSettings settings) => store.Save(settings);

    public AppSettings Update(Action<AppSettings> mutate) => Known(store.Update(mutate));

    // Every load/update refreshes Project.KnownNames with the roster just read, so ShortName sees the real
    // roster rather than a fixed prefix list, without this store threading it through every menu that titles a tab.
    private static AppSettings Known(AppSettings settings)
    {
        Project.KnownNames = [.. (settings.Projects ?? []).Select(p => p.Name)];
        return settings;
    }

    private void SeedFromLegacyIfPresent()
    {
        if (string.IsNullOrWhiteSpace(legacySettingsPath)) return;
        if (!File.Exists(legacySettingsPath)) return;

        try
        {
            var raw = File.ReadAllText(legacySettingsPath);
            if (string.IsNullOrWhiteSpace(raw)) return;

            var seed = JsonSerializer.Deserialize<AppSettings>(raw, LegacyReadOptions);
            if (seed is null) return;

            store.Save(seed);
        }
        catch (Exception ex)
        {
            // Best-effort seeding, but surface the reason on stderr so a
            // malformed legacy file isn't silent data loss — the user otherwise
            // sees an empty roster on first run with no explanation.
            System.Console.Error.WriteLine(
                $"Could not seed from legacy settings at {legacySettingsPath}: {ex.Message}");
        }
    }
}

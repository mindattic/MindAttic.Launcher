using System.Diagnostics;
using MindAttic.Vault.Credentials;

namespace MindAttic.Launcher.Services;

/// <summary>
/// Pushes each agent provider's API key — resolved from the shared MindAttic LLM
/// keyring (<see cref="LlmCredentialStore"/>, HOUSE-LAW-3; edited via
/// <see cref="LlmCredentials"/> and <see cref="Menus.SettingsMenu"/>) — to
/// wherever that provider's CLI expects to find it, right before it's
/// launched. Claude, Codex and Gemini read their key directly from a process
/// env var; Kimi only reads its own <c>config.toml</c>, so that file is
/// synced instead (see <see cref="KimiConfigSync"/>). A missing/blank Vault
/// entry is a no-op — the CLI falls back to however it's already configured
/// (its own login, an existing config.toml key, etc.), never a hard failure.
/// Claude is the one exception: it follows the Orchestrator's billing mode
/// (<see cref="ClaudeBillingMode"/>). <c>team</c> never pushes the key and
/// strips an inherited one; <c>api</c> pushes it even with a claude.ai login
/// signed in (the switch has approved it in Claude Code). With no mode set, a
/// Vault key is never pushed alongside an active claude.ai login
/// (<see cref="ClaudeAuthStatus"/>) — the CLI's own auth resolution gets
/// unpredictable with both set, and claude.ai wins anyway.
/// </summary>
public static class ProviderCredentials
{
    /// <summary>Provider keys whose CLI reads its API key directly from this env var.</summary>
    private static readonly IReadOnlyDictionary<string, string> EnvVarByProviderKey =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Claude"] = "ANTHROPIC_API_KEY",
            ["Codex"] = "OPENAI_API_KEY",
            ["Gemini"] = "GEMINI_API_KEY",
        };

    /// <summary>
    /// Provider keys whose Vault keyring entry lives under a different id. Codex is OpenAI's CLI —
    /// its keyring entry is the shared "openai" one every OpenAI-backed tool uses, not a "codex" one.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, string> KeyringProviderIdByProviderKey =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Codex"] = "openai",
        };

    /// <summary>
    /// Resolves <paramref name="providerKey"/>'s Vault entry and applies it —
    /// as an env var on <paramref name="psi"/>, or via <see cref="KimiConfigSync"/>
    /// for Kimi. <paramref name="store"/> defaults to the real shared keyring;
    /// <paramref name="kimiConfigPath"/> defaults to the real
    /// <c>~/.kimi-code/config.toml</c>; <paramref name="claudeCredentialsPath"/>
    /// defaults to the real <c>~/.claude/.credentials.json</c>;
    /// <paramref name="billingModePath"/> defaults to the real
    /// <c>~/.claude/session-context/billing.json</c>. Tests pass the overrides
    /// so a run never touches real Vault data, the user's actual Kimi config,
    /// their actual claude.ai login state or their billing mode. <paramref name="claudeBilling"/>, when set, is the
    /// billing this one Claude CLI bills instead of the mode (an emergency failover's, M.LNCH-T67).
    /// </summary>
    public static void Apply(
        ProcessStartInfo psi,
        string providerKey,
        ICredentialStore? store = null,
        string? kimiConfigPath = null,
        string? claudeCredentialsPath = null,
        string? billingModePath = null,
        string? claudeBilling = null)
    {
        if (string.Equals(providerKey, "Claude", StringComparison.OrdinalIgnoreCase))
        {
            var mode = claudeBilling ?? ClaudeBillingMode.Read(billingModePath);
            if (mode == ClaudeBillingMode.Team)
            {
                // An inherited key (wt.exe's environment, a parent shell) would still bill it.
                psi.Environment.Remove(EnvVarByProviderKey["Claude"]);
                return;
            }
            if (mode is null && ClaudeAuthStatus.IsLoggedIntoClaudeAi(claudeCredentialsPath))
                return;
        }

        // The Launcher's active key in the shared named list (its Vault assignment, skipping disabled and failed keys).
        // Claude is billed by the Orchestrator (M.LNCH-T95): when keys are assigned to it for Claude, the CLI gets the
        // same key the Orchestrator bills, so the two never disagree.
        var key = store is not null
            ? store.GetKey(providerKey)
            : ResolveKey(providerKey, NamedKeyStore.ForRoamingRoot(), KeyHealthStore.ForLocalRoot());
        if (string.IsNullOrWhiteSpace(key)) return;

        if (EnvVarByProviderKey.TryGetValue(providerKey, out var envVar))
        {
            psi.Environment[envVar] = key;
            return;
        }

        if (string.Equals(providerKey, "Kimi", StringComparison.OrdinalIgnoreCase))
            KimiConfigSync.EnsureApiKey(kimiConfigPath ?? KimiConfigSync.DefaultConfigPath, KimiConfigSync.ProviderTable, key);
    }

    /// <summary>The Orchestrator's Vault app id, whose Claude assignment the Launcher follows.</summary>
    public const string OrchestratorAppId = "Orchestrator";

    /// <summary>
    /// The key to push for <paramref name="providerKey"/>: for Claude, the Orchestrator's assigned active key when it has a
    /// Claude assignment; otherwise the Launcher's own active key (its assignment, else the shared order).
    /// </summary>
    public static string? ResolveKey(string providerKey, NamedKeyStore keys, KeyHealthStore? health = null)
    {
        var selector = new KeySelector(new FileKeySource(keys), health);
        if (string.Equals(providerKey, "Claude", StringComparison.OrdinalIgnoreCase) && HasAssignment(keys, OrchestratorAppId, "claude"))
            return selector.GetActiveKey("claude", OrchestratorAppId)?.Value;
        var keyringProviderId = KeyringProviderIdByProviderKey.GetValueOrDefault(providerKey, providerKey);
        return selector.GetActiveKey(keyringProviderId, SettingsStore.AppBucket)?.Value;
    }

    private static bool HasAssignment(NamedKeyStore keys, string appId, string providerId)
    {
        try { return keys.Assignments.Get(appId, providerId).Count > 0; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException) { return false; }
    }
}

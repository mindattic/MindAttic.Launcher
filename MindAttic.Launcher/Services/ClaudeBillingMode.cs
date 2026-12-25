using System.Text.Json;

namespace MindAttic.Launcher.Services;

/// <summary>
/// The billing a login folder carries itself. What a CLI bills is applied by the Orchestrator daemon that starts it; the
/// Launcher only needs to know which login is the API key's own identity, which never signs in.
/// </summary>
public static class ClaudeBillingMode
{
    public const string Api = "api";

    /// <summary>
    /// The billing a login folder carries itself (M.ORCH-T906): <see cref="Api"/> when its <c>mindattic-account.json</c> says
    /// <c>"billing": "api"</c>, which is how MindAttic.Orchestrator marks the Vault API key's own identity (a login folder with no
    /// claude.ai sign-in, whose every CLI bills the key); null for any other folder, the global login, or one that can't be read.
    /// </summary>
    public static string? OfLogin(string? configDir)
    {
        if (string.IsNullOrWhiteSpace(configDir)) return null;
        try
        {
            var path = Path.Combine(configDir, AccountScope.LookFileName);
            if (!File.Exists(path)) return null;
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            return doc.RootElement.ValueKind == JsonValueKind.Object &&
                   doc.RootElement.TryGetProperty("billing", out var b) && b.ValueKind == JsonValueKind.String &&
                   string.Equals(b.GetString()?.Trim(), Api, StringComparison.OrdinalIgnoreCase)
                ? Api : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
        {
            return null;
        }
    }
}

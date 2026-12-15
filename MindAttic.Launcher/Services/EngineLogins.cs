using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace MindAttic.Launcher.Services;

/// <summary>One login as the engine has it (the app bus's <c>logins</c> kind, M.ORCH-T4978; the fields this side reads of SideBar's
/// <c>LoginEntry</c>).</summary>
public sealed record EngineLogin(
    string Email,
    string DisplayName,
    string? Color,
    bool SignedIn,
    bool Locked,
    bool ApiKey,
    double? FiveHourPercent,
    DateTime? FiveHourResetUtc,
    double? WeeklyPercent,
    DateTime? WeeklyResetUtc);

/// <summary>
/// This machine's logins as the engine (MindAttic.Orchestrator's daemon) publishes them on its app bus (M.LNCH-T259): the
/// <c>logins</c> kind's latest list, which the daemon hands every subscriber as it connects (docs/app-bus.md in MindAttic.SideBar).
/// The Launcher reads its account menu, names, colours, sign-ins and locks here instead of scanning <c>.claude-accounts</c>, so it
/// shows exactly what SideBar does. Null when the engine isn't running (no status pipe), or it sent no list in time: callers then scan
/// on their own as before, so several logins' CLIs keep working without the engine. Read at most once per <see cref="CacheFor"/>.
/// Never throws.
/// </summary>
public static class EngineLogins
{
    /// <summary>Test seam: the list to use instead of the bus (return null for "no engine").</summary>
    public static Func<IReadOnlyList<EngineLogin>?>? Override { get; set; }

    private static readonly TimeSpan CacheFor = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromMilliseconds(1500);
    private static readonly object Gate = new();
    private static IReadOnlyList<EngineLogin>? cached;
    private static DateTime cachedAtUtc = DateTime.MinValue;

    /// <summary>The engine's latest list, in the dashboard's order; null without an engine.</summary>
    public static IReadOnlyList<EngineLogin>? Current()
    {
        if (Override is not null) return Override();
        lock (Gate)
        {
            var now = DateTime.UtcNow;
            if (now - cachedAtUtc < CacheFor) return cached;
            cached = Read();
            cachedAtUtc = DateTime.UtcNow;
            return cached;
        }
    }

    /// <summary>The engine's entry for <paramref name="email"/>; null without an engine or when it doesn't know the login.</summary>
    public static EngineLogin? For(string? email) =>
        string.IsNullOrWhiteSpace(email)
            ? null
            : Current()?.FirstOrDefault(l => string.Equals(l.Email, email.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>The daemon's subscriber pipe: <c>mindattic-orchestrator-status-&lt;user&gt;</c>, every character of the user name
    /// that isn't a letter or digit made a <c>-</c> (docs/app-bus.md).</summary>
    public static string PipeName =>
        "mindattic-orchestrator-status-" + new string(Environment.UserName.Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray());

    private static IReadOnlyList<EngineLogin>? Read()
    {
        try
        {
            using var pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.In, PipeOptions.Asynchronous);
            pipe.Connect((int)ConnectTimeout.TotalMilliseconds);
            using var reader = new StreamReader(pipe, new UTF8Encoding(false));
            using var cts = new CancellationTokenSource(ReadTimeout);
            // The daemon sends its state and every kept message first, the latest logins among them; read until that one.
            while (!cts.IsCancellationRequested)
            {
                string? line;
                try { line = reader.ReadLineAsync(cts.Token).AsTask().GetAwaiter().GetResult(); }
                catch (OperationCanceledException) { return null; }
                if (line is null) return null;
                if (Parse(line) is { } logins) return logins;
            }
            return null;
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>The list in one bus line when it's a <c>logins</c> envelope this side reads (v1); null for any other line.</summary>
    internal static IReadOnlyList<EngineLogin>? Parse(string line)
    {
        if (string.IsNullOrWhiteSpace(line) || !line.Contains("\"logins\"", StringComparison.OrdinalIgnoreCase)) return null;
        try
        {
            using var doc = JsonDocument.Parse(line);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;
            if (!string.Equals(Str(root, "kind"), "logins", StringComparison.OrdinalIgnoreCase)) return null;
            if (Get(root, "v") is { ValueKind: JsonValueKind.Number } v && v.TryGetInt32(out var ver) && ver > 1) return null;
            if (Get(root, "payload") is not { ValueKind: JsonValueKind.Object } payload) return null;
            if (Get(payload, "logins") is not { ValueKind: JsonValueKind.Array } list) return null;

            var logins = new List<EngineLogin>();
            foreach (var e in list.EnumerateArray())
            {
                if (e.ValueKind != JsonValueKind.Object) continue;
                logins.Add(new EngineLogin(
                    Str(e, "email") ?? "",
                    Str(e, "displayName") ?? "",
                    Str(e, "color"),
                    Bool(e, "signedIn"),
                    Bool(e, "locked"),
                    Bool(e, "apiKey"),
                    Num(e, "fiveHourPercent"),
                    Date(e, "fiveHourResetUtc"),
                    Num(e, "weeklyPercent"),
                    Date(e, "weeklyResetUtc")));
            }
            return logins;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // Payload property names are read case-insensitively (docs/app-bus.md).
    private static JsonElement? Get(JsonElement e, string name)
    {
        foreach (var p in e.EnumerateObject())
            if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) return p.Value;
        return null;
    }

    private static string? Str(JsonElement e, string name) =>
        Get(e, name) is { ValueKind: JsonValueKind.String } v && v.GetString() is { } s && s.Trim().Length > 0 ? s.Trim() : null;

    private static bool Bool(JsonElement e, string name) => Get(e, name) is { ValueKind: JsonValueKind.True };

    private static double? Num(JsonElement e, string name) =>
        Get(e, name) is { ValueKind: JsonValueKind.Number } v && v.TryGetDouble(out var d) ? d : null;

    private static DateTime? Date(JsonElement e, string name) =>
        Get(e, name) is { ValueKind: JsonValueKind.String } v && v.TryGetDateTime(out var d) ? d.ToUniversalTime() : null;
}

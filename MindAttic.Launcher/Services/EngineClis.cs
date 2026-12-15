using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace MindAttic.Launcher.Services;

/// <summary>One CLI as the engine has it (the app bus's <c>clis</c> kind, M.ORCH-T4979; the fields this side reads of SideBar's
/// <c>CliList</c>). <see cref="Login"/> is the login's email, null for the global login.</summary>
public sealed record EngineCli(string Session, string? Login, string? Repo, string? Kind, int? Pid, bool Window, string? State);

/// <summary>
/// Which logins already have a CLI, as the engine has it (M.LNCH-T260): read from the bus's <c>clis</c> kind instead of only the
/// Launcher's own host tabs. A CLI itself is started by the daemon through <see cref="EngineApi"/> (M.LNCH-T265). Never throws.
/// </summary>
public static class EngineClis
{
    /// <summary>Test seam: the list to use instead of the bus (return null for "no engine").</summary>
    public static Func<IReadOnlyList<EngineCli>?>? Override { get; set; }

    private static readonly TimeSpan CacheFor = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromMilliseconds(1500);
    private static readonly object Gate = new();
    private static IReadOnlyList<EngineCli>? cached;
    private static DateTime cachedAtUtc = DateTime.MinValue;

    /// <summary>The daemon's subscriber pipe: <c>mindattic-orchestrator-status-&lt;user&gt;</c>, every character of the user name
    /// that isn't a letter or digit made a <c>-</c> (docs/app-bus.md in MindAttic.SideBar).</summary>
    public static string BusPipeName =>
        "mindattic-orchestrator-status-" + new string(Environment.UserName.Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray());

    /// <summary>The engine's latest CLI list (this machine's); null without an engine. Read at most once per <see cref="CacheFor"/>.</summary>
    public static IReadOnlyList<EngineCli>? Current()
    {
        if (Override is not null) return Override();
        lock (Gate)
        {
            if (DateTime.UtcNow - cachedAtUtc < CacheFor) return cached;
            cached = Read();
            cachedAtUtc = DateTime.UtcNow;
            return cached;
        }
    }

    /// <summary>True when the engine runs a CLI (not a Launcher menu) on the login whose folder is <paramref name="configDir"/>:
    /// a per-CLI login's <c>.claude-accounts\&lt;email&gt;</c> folder, or "" for the global login. False without an engine.</summary>
    public static bool LoginHasCli(string configDir)
    {
        if (Current() is not { Count: > 0 } clis) return false;
        var email = string.IsNullOrWhiteSpace(configDir) ? null : Path.GetFileName(configDir.TrimEnd('\\', '/'));
        return clis.Any(c => !string.Equals(c.Kind, "launcher", StringComparison.OrdinalIgnoreCase)
                             && (email is null
                                 ? string.IsNullOrWhiteSpace(c.Login)
                                 : string.Equals(c.Login, email, StringComparison.OrdinalIgnoreCase)));
    }

    private static IReadOnlyList<EngineCli>? Read()
    {
        try
        {
            using var pipe = new NamedPipeClientStream(".", BusPipeName, PipeDirection.In, PipeOptions.Asynchronous);
            pipe.Connect((int)ConnectTimeout.TotalMilliseconds);
            using var reader = new StreamReader(pipe, new UTF8Encoding(false));
            using var cts = new CancellationTokenSource(ReadTimeout);
            // The daemon sends its state and every kept message first, the latest clis list among them; read until that one.
            while (!cts.IsCancellationRequested)
            {
                string? line;
                try { line = reader.ReadLineAsync(cts.Token).AsTask().GetAwaiter().GetResult(); }
                catch (OperationCanceledException) { return null; }
                if (line is null) return null;
                if (Parse(line) is { } clis) return clis;
            }
            return null;
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>The list in one bus line when it's a <c>clis</c> envelope this side reads (v1); null for any other line.</summary>
    internal static IReadOnlyList<EngineCli>? Parse(string line)
    {
        if (string.IsNullOrWhiteSpace(line) || !line.Contains("\"clis\"", StringComparison.OrdinalIgnoreCase)) return null;
        try
        {
            using var doc = JsonDocument.Parse(line);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;
            if (!string.Equals(Str(root, "kind"), "clis", StringComparison.OrdinalIgnoreCase)) return null;
            if (Get(root, "v") is { ValueKind: JsonValueKind.Number } v && v.TryGetInt32(out var ver) && ver > 1) return null;
            if (Get(root, "payload") is not { ValueKind: JsonValueKind.Object } payload) return null;
            if (Get(payload, "clis") is not { ValueKind: JsonValueKind.Array } list) return null;

            var clis = new List<EngineCli>();
            foreach (var e in list.EnumerateArray())
            {
                if (e.ValueKind != JsonValueKind.Object || Str(e, "session") is not { } session) continue;
                clis.Add(new EngineCli(
                    session,
                    Str(e, "login"),
                    Str(e, "repo"),
                    Str(e, "kind"),
                    Get(e, "pid") is { ValueKind: JsonValueKind.Number } pid && pid.TryGetInt32(out var p) ? p : null,
                    Get(e, "window") is { ValueKind: JsonValueKind.True },
                    Str(e, "state")));
            }
            return clis;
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
}

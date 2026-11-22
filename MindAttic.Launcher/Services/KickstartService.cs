using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MindAttic.Launcher.Services;

/// <summary>An Azure SQL database as kickstart.ps1 reports it. <see cref="Result"/>/<see cref="Online"/> are set by a wake.</summary>
public sealed record KickstartDatabase(
    string? Server, string? Fqdn, string Name, string? Status, string? Sku, string? Result = null, bool Online = false);

/// <summary>An Azure web app as kickstart.ps1 lists it, with the database it found for the app (or none).</summary>
public sealed record KickstartApp(string Name, string? State, string? Rg, string Url, KickstartDatabase? Database);

/// <summary>
/// The Launcher's way into <c>mindattic-agent-standard\kickstart.ps1</c> (MAT-T166, /kickstart): it lists the
/// Azure web apps and databases and wakes a sleeping app or serverless database. The script is the one
/// implementation; this only runs it (its <c>-Json</c> output where the Launcher needs data, its plain text
/// where a person reads along) and parses what comes back. Used by the Azure menu (M.LNCH-T136) and by the
/// Azure SQL backup, which wakes each database through it before exporting it (M.LNCH-T137).
/// </summary>
public sealed class KickstartService
{
    /// <summary>Runs the script with the given arguments; <paramref name="onLine"/> gets each stdout line as it arrives.</summary>
    public delegate (int ExitCode, string Stdout, string Stderr) ScriptRunner(
        IReadOnlyList<string> args, Action<string>? onLine, CancellationToken ct);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    private readonly ScriptRunner run;

    public string ScriptPath { get; }

    public KickstartService() : this(DefaultScriptPath(), null) { }

    public KickstartService(string scriptPath, ScriptRunner? runner)
    {
        ScriptPath = scriptPath;
        run = runner ?? DefaultRun;
    }

    /// <summary><c>{workspace root}\mindattic-agent-standard\kickstart.ps1</c>.</summary>
    public static string DefaultScriptPath() =>
        Path.Combine(ExePath.WorkspaceRoot, "mindattic-agent-standard", "kickstart.ps1");

    public bool ScriptExists => File.Exists(ScriptPath);

    /// <summary>Every web app with its state, URL and database (read-only). Null apps plus an error when the script failed.</summary>
    public (IReadOnlyList<KickstartApp>? Apps, string? Error) ListApps(CancellationToken ct = default)
    {
        var (ok, stdout, error) = RunJson(["-Json"], ct);
        if (!ok) return (null, error);
        try { return (ParseApps(stdout), null); }
        catch (JsonException ex) { return (null, $"kickstart.ps1 printed something that isn't its JSON list: {ex.Message}"); }
    }

    /// <summary>Every Azure SQL database az can see, with its server and status (read-only).</summary>
    public (IReadOnlyList<KickstartDatabase>? Databases, string? Error) ListDatabases(CancellationToken ct = default)
    {
        var (ok, stdout, error) = RunJson(["-ListDatabases", "-Json"], ct);
        if (!ok) return (null, error);
        try { return (ParseDatabases(stdout), null); }
        catch (JsonException ex) { return (null, $"kickstart.ps1 printed something that isn't its JSON list: {ex.Message}"); }
    }

    /// <summary>
    /// Wakes the named databases (paused serverless ones resume) and waits up to <paramref name="timeoutSeconds"/> for
    /// each. Returns one row per database found, each with its server, FQDN and whether it answered.
    /// </summary>
    public (IReadOnlyList<KickstartDatabase>? Databases, string? Error) WakeDatabases(
        IReadOnlyCollection<string> names, int timeoutSeconds, CancellationToken ct = default)
    {
        if (names.Count == 0) return ([], null);
        var (ok, stdout, error) = RunJson(
            ["-Database", string.Join(",", names), "-TimeoutSeconds", Math.Max(1, timeoutSeconds).ToString(System.Globalization.CultureInfo.InvariantCulture), "-Json"], ct);
        if (!ok) return (null, error);
        try { return (ParseDatabases(stdout), null); }
        catch (JsonException ex) { return (null, $"kickstart.ps1 printed something that isn't its JSON list: {ex.Message}"); }
    }

    /// <summary>
    /// Wakes one app (exact or unique partial name) or <c>all</c>, streaming the script's own text to
    /// <paramref name="onLine"/> as it goes (it ends with an "Open:" line and each app's URL). Returns the exit code
    /// and the URLs printed after "Open:".
    /// </summary>
    public (int ExitCode, IReadOnlyList<string> Urls, string Error) Wake(string name, Action<string> onLine, CancellationToken ct = default)
    {
        if (!ScriptExists) return (-1, [], $"kickstart.ps1 not found at {ScriptPath}");
        var lines = new List<string>();
        var (code, stdout, stderr) = run([name], line => { lines.Add(line); onLine(line); }, ct);
        return (code, ExtractUrls(lines.Count > 0 ? lines : stdout.Split('\n')), code == 0 ? "" : FirstError(stderr, stdout));
    }

    /// <summary>The URLs listed after the "Open:" line of a wake's text output.</summary>
    public static IReadOnlyList<string> ExtractUrls(IEnumerable<string> lines)
    {
        var urls = new List<string>();
        var open = false;
        foreach (var raw in lines)
        {
            var line = raw.Trim('\r', ' ');
            if (line == "Open:") { open = true; continue; }
            if (open && line.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) urls.Add(line);
        }
        return urls;
    }

    public static IReadOnlyList<KickstartApp> ParseApps(string json) =>
        JsonSerializer.Deserialize<List<KickstartApp>>(ExtractJson(json), JsonOptions) ?? [];

    public static IReadOnlyList<KickstartDatabase> ParseDatabases(string json) =>
        JsonSerializer.Deserialize<List<KickstartDatabase>>(ExtractJson(json), JsonOptions) ?? [];

    /// <summary>
    /// The JSON document in the script's stdout: its last line that starts with '[' or '{' (anything a module prints
    /// ahead of it, a warning say, is ignored). An empty list prints as nothing in Windows PowerShell; that is "[]".
    /// </summary>
    public static string ExtractJson(string stdout)
    {
        var line = (stdout ?? "").Split('\n').Select(l => l.Trim('\r', ' ')).LastOrDefault(l => l.StartsWith('[') || l.StartsWith('{'));
        if (line is null) return "[]";
        // A single object where a list was expected: ConvertTo-Json unrolls a one-item array in some hosts.
        return line.StartsWith('{') && !line.Contains("\"apps\"", StringComparison.Ordinal) ? "[" + line + "]" : line;
    }

    private (bool Ok, string Stdout, string Error) RunJson(IReadOnlyList<string> args, CancellationToken ct)
    {
        if (!ScriptExists) return (false, "", $"kickstart.ps1 not found at {ScriptPath}");
        try
        {
            var (code, stdout, stderr) = run(args, null, ct);
            return code == 0 ? (true, stdout, "") : (false, stdout, FirstError(stderr, stdout));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return (false, "", ex.Message);
        }
    }

    /// <summary>The first meaningful line of the script's error output (a PowerShell throw prints several).</summary>
    private static string FirstError(string stderr, string stdout)
    {
        var text = string.IsNullOrWhiteSpace(stderr) ? stdout : stderr;
        return (text ?? "").Split('\n').Select(l => l.Trim('\r', ' ')).FirstOrDefault(l => l.Length > 0) ?? "kickstart.ps1 failed";
    }

    private (int, string, string) DefaultRun(IReadOnlyList<string> args, Action<string>? onLine, CancellationToken ct)
    {
        var psi = new ProcessStartInfo("powershell.exe")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8
        };
        foreach (var a in new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", ScriptPath }) psi.ArgumentList.Add(a);
        foreach (var a in args) psi.ArgumentList.Add(a);

        using var p = Process.Start(psi) ?? throw new InvalidOperationException("powershell.exe did not start");
        var stdout = new System.Text.StringBuilder();
        var stderrTask = Task.Run(() => p.StandardError.ReadToEnd(), CancellationToken.None);
        using var reg = ct.Register(() => { try { p.Kill(entireProcessTree: true); } catch { /* already gone */ } });
        string? line;
        while ((line = p.StandardOutput.ReadLine()) is not null)
        {
            stdout.AppendLine(line);
            onLine?.Invoke(line);
        }
        p.WaitForExit();
        ct.ThrowIfCancellationRequested();
        return (p.ExitCode, stdout.ToString(), stderrTask.Result);
    }
}

using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MindAttic.Launcher.Services;

/// <summary>What <see cref="EngineApi.StartCli"/> came to: <see cref="Reached"/> false when the daemon couldn't be asked at all
/// (no discovery file, no answer in time), else its <c>engine.cli.start</c> reply. <see cref="Id"/> is the CLI's TermHost session id.</summary>
public readonly record struct EngineCallResult(bool Reached, bool Ok, string? Id, string Message);

/// <summary>
/// The Orchestrator daemon's Engine API (M.LNCH-T265, M.ORCH-T5041): the daemon is the only process that starts or stops a CLI,
/// so the Launcher asks it here instead of starting claude or a TermHost itself. One call is one connection: the socket named by
/// <c>uihost.json</c> in <c>%LOCALAPPDATA%\MindAttic\Orchestrator.Engine</c>, <c>session.hello</c> with the token in
/// <c>uihost.token</c> beside it, the call, then closed (SideBar's <c>EngineDirect</c>). Never throws.
/// </summary>
public static class EngineApi
{
    public const string ClientName = "MindAttic.Launcher";
    public const string SocketPath = "/engine";
    public const string DaemonExeName = "MindAttic.Orchestrator.Daemon.exe";

    /// <summary>Where the daemon writes its discovery files.</summary>
    public static string Folder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MindAttic", "Orchestrator.Engine");

    /// <summary>The daemon's exe in its install folder, for the message shown when it can't be reached.</summary>
    public static string DaemonExe => Path.Combine(SetupConfig.Current.ReleaseAppFolder("MindAttic.Orchestrator"), DaemonExeName);

    /// <summary>The one line the Launcher shows when the daemon can't be reached, naming it and how to start it.</summary>
    public static string UnreachableMessage(string why) =>
        $"The Orchestrator daemon isn't answering ({why}), and only it starts CLIs. Start it by running {DaemonExe}, then try again.";

    /// <summary>Asks the daemon to start a CLI in a terminal (<c>engine.cli.start</c>): <paramref name="login"/> is an email, or
    /// empty for the global login; <paramref name="project"/> a roster name or a folder's full path; <paramref name="model"/>, when
    /// given, the model it runs on.</summary>
    public static EngineCallResult StartCli(string? login, string project, string provider, string? prompt, TimeSpan timeout, string? model = null)
    {
        var p = new JsonObject
        {
            ["login"] = login?.Trim() ?? "",
            ["project"] = project,
            ["mode"] = "terminal",
            ["provider"] = provider,
            ["elevated"] = false,
        };
        if (!string.IsNullOrWhiteSpace(prompt)) p["prompt"] = prompt;
        if (!string.IsNullOrWhiteSpace(model)) p["model"] = model.Trim();
        return Call("engine.cli.start", p, timeout);
    }

    /// <summary>Asks the daemon to start the whole tab request <paramref name="pane"/> (PaneBroker's JSON) exactly as given
    /// (<c>engine.cli.start</c>'s <c>pane</c>, as SideBar's <c>NewCli.StartPaneThroughEngine</c> sends it): a resumed conversation's
    /// <c>claude --resume</c> (M.LNCH-T267). <paramref name="login"/> and <paramref name="project"/> are then only for its log.</summary>
    public static EngineCallResult StartPane(string? login, string project, JsonObject pane, TimeSpan timeout) =>
        Call("engine.cli.start", new JsonObject
        {
            ["login"] = login?.Trim() ?? "",
            ["project"] = project,
            ["mode"] = "terminal",
            ["pane"] = pane.ToJsonString(),
        }, timeout);

    /// <summary>Asks the daemon to run <paramref name="commandLine"/> as it is in <paramref name="project"/> (a roster name or a
    /// folder's full path) under a TermHost of its own, titled <paramref name="title"/> (<c>engine.cli.start</c>'s
    /// <c>commandLine</c>, on no login): a project's Run Command tab (M.LNCH-T266).</summary>
    public static EngineCallResult StartCommandLine(string project, string commandLine, string? title, TimeSpan timeout)
    {
        var p = new JsonObject
        {
            ["login"] = "",
            ["project"] = project,
            ["mode"] = "terminal",
            ["commandLine"] = commandLine,
        };
        if (!string.IsNullOrWhiteSpace(title)) p["title"] = title;
        return Call("engine.cli.start", p, timeout);
    }

    /// <summary>Asks the daemon to end CLI <paramref name="id"/> and its TermHost (<c>engine.cli.stop</c>).</summary>
    public static EngineCallResult StopCli(string id, TimeSpan timeout) =>
        Call("engine.cli.stop", new JsonObject { ["id"] = id }, timeout);

    private static EngineCallResult Call(string method, JsonObject parameters, TimeSpan timeout)
    {
        try
        {
            var result = Task.Run(() => CallAsync(method, parameters, timeout)).GetAwaiter().GetResult();
            var ok = result?["ok"] is JsonValue okv && okv.TryGetValue<bool>(out var b) && b;
            var id = result?["id"] is JsonValue idv && idv.TryGetValue<string>(out var s) ? s : null;
            var message = result?["message"] is JsonValue mv && mv.TryGetValue<string>(out var m) ? m : "";
            return new(true, ok, id, message);
        }
        catch (EngineRefusedException ex)
        {
            return new(true, false, null, ex.Message);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException
            or OperationCanceledException or WebSocketException or JsonException or FormatException)
        {
            return new(false, false, null, UnreachableMessage(ex is OperationCanceledException
                ? $"no answer within {timeout.TotalSeconds:0} s"
                : ex is FileNotFoundException or DirectoryNotFoundException ? "no discovery file in " + Folder : ex.Message));
        }
    }

    private sealed class EngineRefusedException(string message) : Exception(message);

    private static async Task<JsonNode?> CallAsync(string method, JsonObject parameters, TimeSpan timeout)
    {
        using var within = new CancellationTokenSource(timeout);
        var cancel = within.Token;
        var discovery = JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(Folder, "uihost.json"), cancel));
        var token = (await File.ReadAllTextAsync(Path.Combine(Folder, "uihost.token"), cancel)).Trim();
        if (discovery?["port"] is not JsonValue pv || !pv.TryGetValue<int>(out var port) || port <= 0)
            throw new InvalidDataException("uihost.json names no port");
        var path = discovery["path"] is JsonValue p && p.TryGetValue<string>(out var named) && named.Length > 0 ? named : SocketPath;

        using var socket = new ClientWebSocket();
        await socket.ConnectAsync(new Uri($"ws://127.0.0.1:{port}{path}"), cancel);
        var next = 0;
        async Task<JsonNode?> Rpc(string name, JsonObject args)
        {
            var id = ++next;
            var request = new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["method"] = name, ["params"] = args }.ToJsonString();
            await socket.SendAsync(Encoding.UTF8.GetBytes(request), WebSocketMessageType.Text, true, cancel);
            while (true)
            {
                var text = await ReceiveAsync(socket, cancel)
                    ?? throw new InvalidOperationException($"the daemon closed the connection during {name}");
                if (JsonNode.Parse(text) is not JsonObject reply || reply["id"] is not JsonValue v || !v.TryGetValue<int>(out var got) || got != id)
                    continue;
                if (reply["error"] is JsonObject error)
                    throw new EngineRefusedException($"The daemon refused {name}: {error["message"]?.GetValue<string>() ?? "no reason given"}");
                return reply["result"];
            }
        }

        await Rpc("session.hello", new JsonObject
        {
            ["token"] = token,
            ["protocolVersion"] = 1,
            ["client"] = ClientName,
            ["role"] = "launcher",
            // The kit refuses a hello without a capabilities list; none is needed for one call.
            ["capabilities"] = new JsonArray(),
        });
        var result = await Rpc(method, parameters);
        try
        {
            using var closing = new CancellationTokenSource(TimeSpan.FromSeconds(1));
            await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", closing.Token);
        }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException) { }
        return result;
    }

    private static async Task<string?> ReceiveAsync(ClientWebSocket socket, CancellationToken cancel)
    {
        var buffer = new byte[16 * 1024];
        using var message = new MemoryStream();
        while (true)
        {
            var result = await socket.ReceiveAsync(buffer, cancel);
            if (result.MessageType == WebSocketMessageType.Close) return null;
            message.Write(buffer, 0, result.Count);
            if (result.EndOfMessage) return Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length);
        }
    }
}

using System.IO.Pipes;
using System.Text;
using MindAttic.Launcher.Services;
using NUnit.Framework;

namespace MindAttic.Launcher.Tests;

[TestFixture]
public sealed class RemoteControlBroadcasterTests
{
    [Test]
    public async Task Filters_pipes_by_provider_prefix_and_writes_payload()
    {
        // Two listening "tabs": one Claude, one Codex. Broadcaster should only
        // deliver to the Claude tab so a Codex session isn't disrupted when the
        // user hits Remote Control.
        var claudePipe = $"mindattic-host-claude-{Guid.NewGuid():N}";
        var codexPipe  = $"mindattic-host-codex-{Guid.NewGuid():N}";

        using var claude = new RecordingPipeServer(claudePipe);
        using var codex  = new RecordingPipeServer(codexPipe);

        IEnumerable<string> Enumerator() =>
        [
            $@"\\.\pipe\{claudePipe}",
            $@"\\.\pipe\{codexPipe}",
            @"\\.\pipe\unrelated-noise"
        ];

        var broadcaster = new RemoteControlBroadcaster(Enumerator);
        var result = await broadcaster.BroadcastAsync("Claude", "/remote-control\n");

        Assert.That(result.Delivered, Is.EqualTo(1));
        Assert.That(result.Failed, Is.Empty);
        Assert.That(await claude.Received(), Is.EqualTo("/remote-control\n"));
        Assert.That(codex.WasContacted, Is.False);
    }

    [Test]
    public async Task Reports_zero_delivered_when_no_pipes_match()
    {
        IEnumerable<string> Enumerator() =>
        [
            @"\\.\pipe\mindattic-host-codex-1",
            @"\\.\pipe\something-else"
        ];

        var broadcaster = new RemoteControlBroadcaster(Enumerator);
        var result = await broadcaster.BroadcastAsync("Claude", "/remote-control\n");

        Assert.That(result.Delivered, Is.EqualTo(0));
        Assert.That(result.Failed, Is.Empty);
    }

    /// <summary>Listens like a host pane: one connection, its text read to the end.</summary>
    private sealed class RecordingPipeServer : IDisposable
    {
        private readonly NamedPipeServerStream server;
        private readonly Task<string> received;

        public bool WasContacted => server.IsConnected || received.IsCompletedSuccessfully;

        public RecordingPipeServer(string pipeName)
        {
            server = new NamedPipeServerStream(pipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
            received = Read();
        }

        private async Task<string> Read()
        {
            await server.WaitForConnectionAsync();
            using var reader = new StreamReader(server, Encoding.UTF8, leaveOpen: true);
            return await reader.ReadToEndAsync();
        }

        public async Task<string> Received()
        {
            var winner = await Task.WhenAny(received, Task.Delay(3000));
            return winner == received ? await received : "<timeout>";
        }

        public void Dispose() => server.Dispose();
    }
}

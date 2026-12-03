using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Valdren.Launcher.Core;
using Valdren.Shared.Messages;

namespace Valdren.Tests.Launcher;

public class ServerStatusProbeTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    /// <summary>Servidor de teste: lê um quadro, confere que é StatusRequest e responde.</summary>
    private static async Task<IMessage?> ServeOnceAsync(TcpListener listener, IServerMessage? reply)
    {
        using var client = await listener.AcceptTcpClientAsync();
        var stream = client.GetStream();
        var reader = new FrameReader();
        var buffer = new byte[256];
        IMessage? received;
        while (!reader.TryRead(out received))
        {
            var read = await stream.ReadAsync(buffer);
            if (read == 0)
            {
                return null;
            }

            reader.Append(buffer.AsSpan(0, read));
        }

        if (reply is not null)
        {
            await stream.WriteAsync(MessageCodec.Encode(reply));
        }

        return received;
    }

    private static TcpListener StartListener()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return listener;
    }

    private static int PortOf(TcpListener listener) => ((IPEndPoint)listener.LocalEndpoint).Port;

    [Fact]
    public async Task ServerReplying_IsOnlineWithVersion()
    {
        var listener = StartListener();
        try
        {
            var server = ServeOnceAsync(listener, new ServerStatusReply(21));

            var status = await ServerStatusProbe.ProbeAsync("127.0.0.1", PortOf(listener), Timeout);

            Assert.True(status.Online);
            Assert.Equal(21, status.ProtocolVersion);
            Assert.Null(status.Reason);
            Assert.IsType<StatusRequest>(await server);
        }
        finally
        {
            listener.Stop();
        }
    }

    [Fact]
    public async Task UnexpectedReply_IsOffline()
    {
        var listener = StartListener();
        try
        {
            var server = ServeOnceAsync(listener, new ServerReject(RejectReason.Unknown));

            var status = await ServerStatusProbe.ProbeAsync("127.0.0.1", PortOf(listener), Timeout);

            Assert.False(status.Online);
            Assert.Null(status.ProtocolVersion);
            Assert.NotNull(status.Reason);
            await server;
        }
        finally
        {
            listener.Stop();
        }
    }

    [Fact]
    public async Task ServerClosingWithoutReply_IsOffline()
    {
        var listener = StartListener();
        try
        {
            var server = ServeOnceAsync(listener, reply: null);

            var status = await ServerStatusProbe.ProbeAsync("127.0.0.1", PortOf(listener), Timeout);

            Assert.False(status.Online);
            await server;
        }
        finally
        {
            listener.Stop();
        }
    }

    [Fact]
    public async Task SilentServer_IsOfflineWithinTimeout()
    {
        var listener = StartListener();
        try
        {
            var timeout = TimeSpan.FromMilliseconds(300);
            var watch = Stopwatch.StartNew();

            var status = await ServerStatusProbe.ProbeAsync("127.0.0.1", PortOf(listener), timeout);

            watch.Stop();
            Assert.False(status.Online);
            Assert.NotNull(status.Reason);
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(3), $"demorou {watch.Elapsed}");
        }
        finally
        {
            listener.Stop();
        }
    }

    [Fact]
    public async Task PortWithoutServer_IsOfflineWithinTimeout()
    {
        // Abre e fecha um listener para pegar uma porta livre, sem ninguém ouvindo.
        var listener = StartListener();
        var port = PortOf(listener);
        listener.Stop();
        var watch = Stopwatch.StartNew();

        var status = await ServerStatusProbe.ProbeAsync("127.0.0.1", port, Timeout);

        watch.Stop();
        Assert.False(status.Online);
        Assert.Null(status.ProtocolVersion);
        Assert.NotNull(status.Reason);
        Assert.True(watch.Elapsed < Timeout + TimeSpan.FromSeconds(2), $"demorou {watch.Elapsed}");
    }
}

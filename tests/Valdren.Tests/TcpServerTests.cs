using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using Valdren.Server.Network;
using Valdren.Shared;
using Valdren.Shared.Messages;

namespace Valdren.Tests;

/// <summary>
/// Testes com socket real em loopback. Toda espera tem prazo, para nada
/// pendurar o CI.
/// </summary>
public class TcpServerTests
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(5);

    private readonly CommandQueue _commands = new();
    private readonly ConcurrentQueue<string> _log = new();

    private TcpServer CreateServer(int maxConnections = 10, int sendQueueCapacity = ClientSession.DefaultSendQueueCapacity)
    {
        var server = new TcpServer(
            new ServerOptions { Port = 0, MaxConnections = maxConnections },
            _commands,
            IPAddress.Loopback,
            _log.Enqueue,
            sendQueueCapacity);
        server.Start();
        return server;
    }

    private static async Task<TcpClient> ConnectAsync(TcpServer server)
    {
        var client = new TcpClient { NoDelay = true };
        using var timeout = new CancellationTokenSource(Deadline);
        await client.ConnectAsync(IPAddress.Loopback, server.LocalEndPoint!.Port, timeout.Token);
        return client;
    }

    private static async Task SendAsync(TcpClient client, IMessage message)
    {
        await SendRawAsync(client, MessageCodec.Encode(message));
    }

    private static async Task SendRawAsync(TcpClient client, byte[] bytes)
    {
        using var timeout = new CancellationTokenSource(Deadline);
        await client.GetStream().WriteAsync(bytes, timeout.Token);
    }

    private async Task<IncomingCommand> ReadCommandAsync(Func<IncomingCommand, bool> match)
    {
        using var timeout = new CancellationTokenSource(Deadline);
        while (true)
        {
            var command = await _commands.ReadAsync(timeout.Token);
            if (match(command))
            {
                return command;
            }
        }
    }

    private Task<IncomingCommand> ReadMessageAsync(long? sessionId = null) =>
        ReadCommandAsync(c => c.Kind == IncomingCommandKind.Message && (sessionId is null || c.SessionId == sessionId));

    private static async Task WaitUntilAsync(Func<bool> condition, string description)
    {
        using var timeout = new CancellationTokenSource(Deadline);
        while (!condition())
        {
            try
            {
                await Task.Delay(10, timeout.Token);
            }
            catch (OperationCanceledException)
            {
                Assert.Fail($"Prazo esgotado esperando: {description}.");
            }
        }
    }

    /// <summary>
    /// Lê até o servidor fechar a conexão: fim de stream ou erro de socket
    /// contam como fechada; o prazo esgotado reprova.
    /// </summary>
    private static async Task AssertClosedByServerAsync(TcpClient client)
    {
        using var timeout = new CancellationTokenSource(Deadline);
        var buffer = new byte[1024];
        try
        {
            while (true)
            {
                var read = await client.GetStream().ReadAsync(buffer, timeout.Token);
                if (read == 0)
                {
                    return;
                }
            }
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested)
        {
            Assert.Fail("O servidor não fechou a conexão dentro do prazo.");
        }
        catch (IOException)
        {
            // Conexão derrubada pelo servidor (reset): também conta como fechada.
        }
        catch (SocketException)
        {
        }
    }

    [Fact]
    public async Task Start_ExposesEffectivePortAndLogsIt()
    {
        await using var server = CreateServer();

        Assert.NotNull(server.LocalEndPoint);
        Assert.NotEqual(0, server.LocalEndPoint.Port);
        Assert.Contains(_log, line => line.Contains($"escutando na porta {server.LocalEndPoint.Port}"));
    }

    [Fact]
    public async Task Message_ArrivesInCommandQueueWithTypeAndFields()
    {
        await using var server = CreateServer();
        using var client = await ConnectAsync(server);

        var connected = await ReadCommandAsync(c => c.Kind == IncomingCommandKind.Connected);

        await SendAsync(client, new ClientHello(Protocol.Version));
        await SendAsync(client, new LoginRequest("Aldric", "senha-boa-1"));
        await SendAsync(client, new MoveIntent(Direction.NorthEast));

        var first = await ReadMessageAsync();
        var hello = Assert.IsType<ClientHello>(first.Message);
        Assert.Equal(connected.SessionId, first.SessionId);
        Assert.Equal(Protocol.Version, hello.ProtocolVersion);

        var second = await ReadMessageAsync();
        var login = Assert.IsType<LoginRequest>(second.Message);
        Assert.Equal(("Aldric", "senha-boa-1"), (login.Username, login.Password));

        var third = await ReadMessageAsync();
        Assert.Equal(new MoveIntent(Direction.NorthEast), third.Message);
        Assert.Equal(connected.SessionId, third.SessionId);
    }

    [Fact]
    public async Task Message_SplitAcrossWrites_IsReassembled()
    {
        await using var server = CreateServer();
        using var client = await ConnectAsync(server);
        var frame = MessageCodec.Encode(new CreateAccountRequest("Brann", "senha-boa-1"));

        await SendRawAsync(client, frame[..2]);
        await WaitUntilAsync(() => server.SessionCount == 1, "sessão aceita");
        await SendRawAsync(client, frame[2..]);

        var command = await ReadMessageAsync();
        Assert.Equal(new CreateAccountRequest("Brann", "senha-boa-1"), command.Message);
    }

    [Fact]
    public async Task TrySend_DeliversEncodedMessageToClient()
    {
        await using var server = CreateServer();
        using var client = await ConnectAsync(server);
        var connected = await ReadCommandAsync(c => c.Kind == IncomingCommandKind.Connected);

        Assert.True(server.TrySend(connected.SessionId, new ServerWelcome(42, "vila-de-tharn")));

        var received = new byte[256];
        var total = 0;
        using var timeout = new CancellationTokenSource(Deadline);
        while (true)
        {
            var read = await client.GetStream().ReadAsync(received.AsMemory(total), timeout.Token);
            Assert.NotEqual(0, read);
            total += read;

            var buffer = new ReadOnlySequence<byte>(received, 0, total);
            if (MessageCodec.TryDecode(ref buffer, out var message))
            {
                Assert.Equal(new ServerWelcome(42, "vila-de-tharn"), message);
                break;
            }
        }
    }

    [Fact]
    public async Task InvalidFrame_DropsOnlyThatConnection()
    {
        await using var server = CreateServer();
        using var bad = await ConnectAsync(server);
        var badId = (await ReadCommandAsync(c => c.Kind == IncomingCommandKind.Connected)).SessionId;
        using var good = await ConnectAsync(server);
        var goodId = (await ReadCommandAsync(c => c.Kind == IncomingCommandKind.Connected)).SessionId;

        // Tag de união que não existe no protocolo.
        await SendRawAsync(bad, [1, 0, 0, 0, 250]);

        await AssertClosedByServerAsync(bad);
        var disconnected = await ReadCommandAsync(c => c.Kind == IncomingCommandKind.Disconnected);
        Assert.Equal(badId, disconnected.SessionId);
        Assert.Contains("quadro inválido", disconnected.Reason);
        await WaitUntilAsync(() => server.SessionCount == 1, "só a sessão boa no registro");
        // O servidor grava o log depois do Disconnected e da remoção do registro, por isso a espera.
        await WaitUntilAsync(() => _log.Any(line => line.Contains($"sessão {badId} desconectada: quadro inválido")), "registro do quadro inválido");

        await SendAsync(good, new MoveIntent(Direction.West));
        var command = await ReadMessageAsync();
        Assert.Equal(goodId, command.SessionId);
        Assert.Equal(new MoveIntent(Direction.West), command.Message);
    }

    [Fact]
    public async Task FrameAboveLimit_DropsConnection()
    {
        await using var server = CreateServer();
        using var client = await ConnectAsync(server);
        var id = (await ReadCommandAsync(c => c.Kind == IncomingCommandKind.Connected)).SessionId;

        var header = new byte[MessageCodec.HeaderLength];
        BinaryPrimitives.WriteUInt32LittleEndian(header, Protocol.MaxFrameLength + 1);
        await SendRawAsync(client, header);

        await AssertClosedByServerAsync(client);
        var disconnected = await ReadCommandAsync(c => c.Kind == IncomingCommandKind.Disconnected);
        Assert.Equal(id, disconnected.SessionId);
        Assert.Contains("limite", disconnected.Reason);
        await WaitUntilAsync(() => server.SessionCount == 0, "registro vazio");
    }

    [Fact]
    public async Task ClientClosing_RemovesSession()
    {
        await using var server = CreateServer();
        var client = await ConnectAsync(server);
        var id = (await ReadCommandAsync(c => c.Kind == IncomingCommandKind.Connected)).SessionId;

        client.Dispose();

        var disconnected = await ReadCommandAsync(c => c.Kind == IncomingCommandKind.Disconnected);
        Assert.Equal(id, disconnected.SessionId);
        await WaitUntilAsync(() => server.SessionCount == 0, "registro vazio");
    }

    [Fact]
    public async Task Stop_ClosesOpenSessionsAndEmptiesRegistry()
    {
        await using var server = CreateServer();
        using var first = await ConnectAsync(server);
        using var second = await ConnectAsync(server);
        await WaitUntilAsync(() => server.SessionCount == 2, "duas sessões");

        await server.StopAsync().WaitAsync(Deadline);

        await AssertClosedByServerAsync(first);
        await AssertClosedByServerAsync(second);
        Assert.Equal(0, server.SessionCount);
        Assert.Contains(_log, line => line.Contains("desconectada: servidor parando"));

        // Parar de novo é idempotente.
        await server.StopAsync().WaitAsync(Deadline);
    }

    [Fact]
    public async Task ConnectionAboveLimit_IsClosedAndLogged()
    {
        await using var server = CreateServer(maxConnections: 1);
        using var first = await ConnectAsync(server);
        var firstId = (await ReadCommandAsync(c => c.Kind == IncomingCommandKind.Connected)).SessionId;

        using var extra = await ConnectAsync(server);

        await AssertClosedByServerAsync(extra);
        await WaitUntilAsync(
            () => _log.Any(line => line.Contains("recusada: limite de 1 conexões")),
            "registro da recusa");
        Assert.Equal(1, server.SessionCount);

        // A conexão dentro do limite segue funcionando.
        await SendAsync(first, new MoveIntent(Direction.South));
        var command = await ReadMessageAsync();
        Assert.Equal(firstId, command.SessionId);
    }

    [Fact]
    public async Task FullSendQueue_DisconnectsOnlyTheSlowSession()
    {
        await using var server = CreateServer(sendQueueCapacity: 1);
        using var slow = await ConnectAsync(server);
        var slowId = (await ReadCommandAsync(c => c.Kind == IncomingCommandKind.Connected)).SessionId;
        using var other = await ConnectAsync(server);
        var otherId = (await ReadCommandAsync(c => c.Kind == IncomingCommandKind.Connected)).SessionId;

        // O envio nunca bloqueia: enfileirar muito mais rápido que a escrita
        // enche a fila de capacidade 1 e derruba a sessão.
        var refused = false;
        for (var i = 0; i < 100_000 && !refused; i++)
        {
            refused = !server.TrySend(slowId, new EntityMoved(1, i, i, 250));
        }

        Assert.True(refused);
        var disconnected = await ReadCommandAsync(c => c.Kind == IncomingCommandKind.Disconnected);
        Assert.Equal(slowId, disconnected.SessionId);
        Assert.Contains("lento", disconnected.Reason);

        await SendAsync(other, new MoveIntent(Direction.East));
        var command = await ReadMessageAsync();
        Assert.Equal(otherId, command.SessionId);
    }

    [Fact]
    public async Task SendAndDisconnect_DeliversMessageThenCloses()
    {
        await using var server = CreateServer();
        using var client = await ConnectAsync(server);
        var id = (await ReadCommandAsync(c => c.Kind == IncomingCommandKind.Connected)).SessionId;

        server.SendAndDisconnect(id, new ServerReject(RejectReason.NameInUse), "recusa de teste");

        var received = new byte[256];
        var total = 0;
        using (var timeout = new CancellationTokenSource(Deadline))
        {
            while (true)
            {
                var read = await client.GetStream().ReadAsync(received.AsMemory(total), timeout.Token);
                Assert.NotEqual(0, read);
                total += read;

                var buffer = new ReadOnlySequence<byte>(received, 0, total);
                if (MessageCodec.TryDecode(ref buffer, out var message))
                {
                    Assert.Equal(new ServerReject(RejectReason.NameInUse), message);
                    break;
                }
            }
        }

        await AssertClosedByServerAsync(client);
        var disconnected = await ReadCommandAsync(c => c.Kind == IncomingCommandKind.Disconnected);
        Assert.Equal(id, disconnected.SessionId);
        Assert.Equal("recusa de teste", disconnected.Reason);
        await WaitUntilAsync(() => server.SessionCount == 0, "registro vazio");
    }

    [Fact]
    public async Task SendAfterSendAndDisconnect_IsRefusedWithoutChangingReason()
    {
        await using var server = CreateServer();
        using var client = await ConnectAsync(server);
        var id = (await ReadCommandAsync(c => c.Kind == IncomingCommandKind.Connected)).SessionId;

        server.SendAndDisconnect(id, new ServerReject(RejectReason.InvalidName), "recusa de teste");

        Assert.False(server.TrySend(id, new ServerWelcome(1, "vila-de-tharn")));

        await AssertClosedByServerAsync(client);
        var disconnected = await ReadCommandAsync(c => c.Kind == IncomingCommandKind.Disconnected);
        Assert.Equal(id, disconnected.SessionId);
        Assert.Equal("recusa de teste", disconnected.Reason);
        Assert.DoesNotContain(_log, line => line.Contains("lento"));
    }
}

using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using Valdren.Shared.Messages;

namespace Valdren.Server.Network;

/// <summary>
/// Servidor TCP: escuta, aceita conexões até o limite configurado e cria uma
/// <see cref="ClientSession"/> por conexão. As mensagens recebidas vão para a
/// <see cref="CommandQueue"/>; nada aqui chama lógica de jogo.
/// </summary>
public sealed class TcpServer : ISessionControl, IAsyncDisposable
{
    /// <summary>Tempo máximo de espera pelas sessões na parada.</summary>
    public static readonly TimeSpan DefaultShutdownTimeout = TimeSpan.FromSeconds(5);

    private readonly ServerOptions _options;
    private readonly CommandQueue _commands;
    private readonly TcpListener _listener;
    private readonly Action<string> _log;
    private readonly int _sendQueueCapacity;
    private readonly TimeSpan _shutdownTimeout;
    private readonly ConcurrentDictionary<long, ClientSession> _sessions = new();
    private readonly CancellationTokenSource _stopping = new();
    private readonly Lock _gate = new();
    private Task? _acceptTask;
    private Task? _stopTask;
    private CancellationTokenRegistration _externalStop;
    private long _nextSessionId;
    private bool _started;

    /// <summary>Cria o servidor. Só escuta depois de <see cref="Start"/>.</summary>
    /// <param name="options">Porta e limite de conexões.</param>
    /// <param name="commands">Fila que recebe as mensagens e os eventos de conexão.</param>
    /// <param name="address">Endereço de escuta; padrão <see cref="IPAddress.Any"/>.</param>
    /// <param name="log">Destino das linhas de registro; padrão o console.</param>
    /// <param name="sendQueueCapacity">Capacidade da fila de saída de cada sessão.</param>
    /// <param name="shutdownTimeout">Espera máxima pelas sessões na parada; padrão 5 s.</param>
    public TcpServer(
        ServerOptions options,
        CommandQueue commands,
        IPAddress? address = null,
        Action<string>? log = null,
        int sendQueueCapacity = ClientSession.DefaultSendQueueCapacity,
        TimeSpan? shutdownTimeout = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(commands);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sendQueueCapacity);

        var error = options.Validate();
        if (error is not null)
        {
            throw new ArgumentException($"Configuração inválida: {error}", nameof(options));
        }

        _options = options;
        _commands = commands;
        _log = log ?? Console.WriteLine;
        _sendQueueCapacity = sendQueueCapacity;
        _shutdownTimeout = shutdownTimeout ?? DefaultShutdownTimeout;
        _listener = new TcpListener(address ?? IPAddress.Any, options.Port);
    }

    /// <summary>Endereço efetivo de escuta; <c>null</c> antes de <see cref="Start"/>.</summary>
    public IPEndPoint? LocalEndPoint { get; private set; }

    /// <summary>Quantidade de sessões ativas.</summary>
    public int SessionCount => _sessions.Count;

    /// <summary>
    /// Começa a escutar e a aceitar conexões. O cancelamento do token para de
    /// aceitar novas conexões; a parada completa é feita por <see cref="StopAsync"/>.
    /// </summary>
    /// <exception cref="SocketException">Não foi possível escutar na porta.</exception>
    public void Start(CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (_started || _stopTask is not null)
            {
                throw new InvalidOperationException("O servidor já foi iniciado ou parado.");
            }

            _started = true;
        }

        _listener.Start();
        LocalEndPoint = (IPEndPoint)_listener.LocalEndpoint;
        _log($"Rede: escutando na porta {LocalEndPoint.Port} (limite de {_options.MaxConnections} conexões).");

        _externalStop = cancellationToken.Register(static state => ((TcpServer)state!).CancelAccept(), this);
        _acceptTask = Task.Run(AcceptLoopAsync);
    }

    /// <summary>
    /// Envia uma mensagem à sessão, se ela existir. Nunca bloqueia; veja
    /// <see cref="ClientSession.Send"/>.
    /// </summary>
    public bool TrySend(long sessionId, IServerMessage message) =>
        _sessions.TryGetValue(sessionId, out var session) && session.Send(message);

    /// <summary>
    /// Fecha a sessão na hora, se ela existir. Veja <see cref="ClientSession.Disconnect"/>.
    /// </summary>
    public void Disconnect(long sessionId, string reason)
    {
        if (_sessions.TryGetValue(sessionId, out var session))
        {
            session.Disconnect(reason);
        }
    }

    /// <summary>
    /// Envia a mensagem e fecha a sessão depois de escrevê-la, se a sessão
    /// existir. Veja <see cref="ClientSession.SendAndDisconnect"/>.
    /// </summary>
    public void SendAndDisconnect(long sessionId, IServerMessage message, string reason)
    {
        if (_sessions.TryGetValue(sessionId, out var session))
        {
            session.SendAndDisconnect(message, reason);
        }
    }

    /// <summary>
    /// Para de aceitar, desconecta todas as sessões e espera elas fecharem, até
    /// o tempo limite. Pode ser chamado várias vezes; todas esperam a mesma parada.
    /// </summary>
    public Task StopAsync()
    {
        lock (_gate)
        {
            return _stopTask ??= StopCoreAsync();
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await StopAsync().ConfigureAwait(false);
    }

    private void CancelAccept()
    {
        try
        {
            _stopping.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // Já parado.
        }
    }

    private async Task StopCoreAsync()
    {
        await Task.Yield();

        CancelAccept();
        _externalStop.Dispose();
        _listener.Stop();

        if (_acceptTask is not null)
        {
            await _acceptTask.ConfigureAwait(false);
        }

        var sessions = _sessions.Values.ToArray();
        foreach (var session in sessions)
        {
            session.Disconnect("servidor parando");
        }

        try
        {
            await Task.WhenAll(sessions.Select(static s => s.Completion))
                .WaitAsync(_shutdownTimeout)
                .ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            _log($"Rede: {_sessions.Count} sessões não fecharam em {_shutdownTimeout.TotalSeconds:0} s.");
        }

        _stopping.Dispose();

        if (_started)
        {
            _log("Rede: parada.");
        }
    }

    private async Task AcceptLoopAsync()
    {
        var token = _stopping.Token;
        while (!token.IsCancellationRequested)
        {
            Socket socket;
            try
            {
                socket = await _listener.AcceptSocketAsync(token).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException
                || token.IsCancellationRequested)
            {
                break;
            }
            catch (SocketException ex)
            {
                // Erro numa conexão que nem chegou a ser aceita; o servidor segue.
                _log($"Rede: erro ao aceitar conexão: {ex.Message}");
                continue;
            }

            try
            {
                Accept(socket);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // Por exemplo, o cliente desistiu entre a aceitação e a configuração do socket.
                socket.Dispose();
                _log($"Rede: erro ao preparar conexão aceita: {ex.Message}");
            }
        }
    }

    private void Accept(Socket socket)
    {
        // Só este laço adiciona sessões, então contar e depois adicionar não disputa.
        if (_sessions.Count >= _options.MaxConnections)
        {
            var remote = socket.RemoteEndPoint;
            socket.Dispose();
            _log($"Rede: conexão de {remote} recusada: limite de {_options.MaxConnections} conexões atingido.");
            return;
        }

        socket.NoDelay = true;
        var id = Interlocked.Increment(ref _nextSessionId);
        var session = new ClientSession(id, socket, _commands, OnSessionClosed, _sendQueueCapacity);
        _sessions[id] = session;
        _commands.TryWrite(IncomingCommand.Connected(id));
        _log($"Rede: sessão {id} conectada de {session.RemoteEndPoint}.");
        session.Start();
    }

    private void OnSessionClosed(ClientSession session)
    {
        _sessions.TryRemove(session.Id, out _);
        var reason = session.DisconnectReason ?? "motivo desconhecido";
        _commands.TryWrite(IncomingCommand.Disconnected(session.Id, reason));
        _log($"Rede: sessão {session.Id} desconectada: {reason}.");
    }
}

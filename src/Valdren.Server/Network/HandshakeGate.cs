using Valdren.Shared;
using Valdren.Shared.Messages;

namespace Valdren.Server.Network;

/// <summary>Estado de uma sessão no handshake.</summary>
public enum HandshakeState
{
    /// <summary>Conectada, esperando o <see cref="ClientHello"/>.</summary>
    AwaitingHello,

    /// <summary>Handshake aceito; a sessão está dentro do jogo.</summary>
    InGame,

    /// <summary>Recusada ou fechada; o que ainda chegar dela é ignorado.</summary>
    Closing,
}

/// <summary>
/// Handshake de entrada: a primeira mensagem de uma conexão precisa ser
/// <see cref="ClientHello"/>, com a versão do protocolo certa e um nome válido
/// e livre, dentro de <see cref="DefaultTimeout"/>. Entrada só com nome, sem
/// senha, provisória até o marco 2.
/// </summary>
/// <remarks>
/// Uso exclusivo da thread do ciclo: o estado fica numa tabela própria, sem
/// trava, e a rede só é acionada por <see cref="ISessionControl"/>.
/// </remarks>
public sealed class HandshakeGate
{
    /// <summary>Prazo padrão para o <see cref="ClientHello"/> chegar.</summary>
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(5);

    private readonly IClock _clock;
    private readonly ISessionControl _sessions;
    private readonly TimeSpan _timeout;
    private readonly Dictionary<long, Entry> _entries = new();
    private readonly HashSet<string> _namesInUse = new(StringComparer.OrdinalIgnoreCase);
    private int _inGameCount;

    /// <summary>Cria o handshake.</summary>
    /// <param name="clock">Relógio do ciclo.</param>
    /// <param name="sessions">Controle das sessões na rede.</param>
    /// <param name="timeout">Prazo para o <see cref="ClientHello"/>; padrão <see cref="DefaultTimeout"/>.</param>
    public HandshakeGate(IClock clock, ISessionControl sessions, TimeSpan? timeout = null)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(sessions);

        var effective = timeout ?? DefaultTimeout;
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(effective, TimeSpan.Zero, nameof(timeout));

        _clock = clock;
        _sessions = sessions;
        _timeout = effective;
    }

    /// <summary>Quantidade de sessões dentro do jogo.</summary>
    public int InGameCount => _inGameCount;

    /// <summary>
    /// Trata um item da fila de comandos.
    /// </summary>
    /// <returns>
    /// <c>true</c> quando o item foi tratado aqui; <c>false</c> só para
    /// mensagem de jogo de uma sessão dentro do jogo, que segue para o jogo.
    /// </returns>
    public bool Handle(IncomingCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        switch (command.Kind)
        {
            case IncomingCommandKind.Connected:
                _entries[command.SessionId] = new Entry(_clock.Elapsed);
                return true;

            case IncomingCommandKind.Disconnected:
                if (_entries.Remove(command.SessionId, out var removed))
                {
                    ReleaseName(removed);
                }

                return true;

            case IncomingCommandKind.Message:
                return HandleMessage(command.SessionId, command.Message);

            default:
                return true;
        }
    }

    /// <summary>
    /// Fecha as sessões que estão esperando o <see cref="ClientHello"/> há
    /// pelo menos o prazo. Chamar uma vez por passo, depois de drenar a fila.
    /// </summary>
    public void ExpireTimedOut()
    {
        var now = _clock.Elapsed;
        foreach (var (sessionId, entry) in _entries)
        {
            if (entry.State == HandshakeState.AwaitingHello && now - entry.ConnectedAt >= _timeout)
            {
                entry.State = HandshakeState.Closing;
                _sessions.Disconnect(
                    sessionId,
                    $"handshake não concluído em {_timeout.TotalSeconds:0.##} s");
            }
        }
    }

    /// <summary>Lê o estado de handshake da sessão.</summary>
    /// <returns><c>false</c> se a sessão não é conhecida.</returns>
    public bool TryGetState(long sessionId, out HandshakeState state)
    {
        if (_entries.TryGetValue(sessionId, out var entry))
        {
            state = entry.State;
            return true;
        }

        state = default;
        return false;
    }

    /// <summary>Lê o nome do personagem de uma sessão dentro do jogo, como foi enviado.</summary>
    /// <returns><c>false</c> se a sessão não é conhecida ou não está dentro do jogo.</returns>
    public bool TryGetCharacterName(long sessionId, out string? name)
    {
        if (_entries.TryGetValue(sessionId, out var entry) && entry.State == HandshakeState.InGame)
        {
            name = entry.Name;
            return true;
        }

        name = null;
        return false;
    }

    private bool HandleMessage(long sessionId, IMessage? message)
    {
        if (!_entries.TryGetValue(sessionId, out var entry))
        {
            // Sessão desconhecida: ignorada.
            return true;
        }

        switch (entry.State)
        {
            case HandshakeState.AwaitingHello:
                HandleAwaiting(sessionId, entry, message);
                return true;

            case HandshakeState.InGame:
                if (message is ClientHello)
                {
                    Close(sessionId, entry, "ClientHello repetido depois do handshake");
                    return true;
                }

                return false;

            default:
                // Encerrando: o que ainda estava na fila nunca entra no jogo.
                return true;
        }
    }

    private void HandleAwaiting(long sessionId, Entry entry, IMessage? message)
    {
        if (message is not ClientHello hello)
        {
            Close(sessionId, entry, "mensagem antes do ClientHello");
            return;
        }

        if (hello.ProtocolVersion != Protocol.Version)
        {
            Reject(sessionId, entry, RejectReason.VersionMismatch,
                $"versão do protocolo {hello.ProtocolVersion}, esperada {Protocol.Version}");
            return;
        }

        if (!CharacterNameRules.IsValid(hello.CharacterName))
        {
            Reject(sessionId, entry, RejectReason.InvalidName, "nome de personagem inválido");
            return;
        }

        if (!_namesInUse.Add(hello.CharacterName))
        {
            Reject(sessionId, entry, RejectReason.NameInUse, "nome de personagem em uso");
            return;
        }

        entry.State = HandshakeState.InGame;
        entry.Name = hello.CharacterName;
        entry.OwnsName = true;
        _inGameCount++;
    }

    private void Reject(long sessionId, Entry entry, RejectReason reason, string logReason)
    {
        entry.State = HandshakeState.Closing;
        _sessions.SendAndDisconnect(sessionId, new ServerReject(reason), $"handshake recusado: {logReason}");
    }

    private void Close(long sessionId, Entry entry, string reason)
    {
        if (entry.State == HandshakeState.InGame)
        {
            _inGameCount--;
        }

        entry.State = HandshakeState.Closing;
        _sessions.Disconnect(sessionId, reason);
    }

    private void ReleaseName(Entry entry)
    {
        if (entry.State == HandshakeState.InGame)
        {
            _inGameCount--;
        }

        // O nome continua reservado enquanto a sessão dona não termina de
        // fechar; só o Disconnected o libera.
        if (entry.OwnsName && entry.Name is not null)
        {
            _namesInUse.Remove(entry.Name);
        }
    }

    private sealed class Entry(TimeSpan connectedAt)
    {
        public TimeSpan ConnectedAt { get; } = connectedAt;

        public HandshakeState State { get; set; } = HandshakeState.AwaitingHello;

        public string? Name { get; set; }

        public bool OwnsName { get; set; }
    }
}

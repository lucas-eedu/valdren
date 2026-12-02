using Valdren.Server.Network;
using Valdren.Server.World;
using Valdren.Shared.Messages;

namespace Valdren.Server;

/// <summary>
/// O passo do ciclo fixo, testável sem rede: drena a fila de comandos, passa
/// cada item pelo handshake, põe e tira as sessões da zona, entrega as
/// intenções de movimento e, no fim, avança a zona.
/// </summary>
/// <remarks>
/// Único consumidor da fila de comandos e uso exclusivo da thread do ciclo:
/// a rede só enfileira, e todo efeito no jogo acontece aqui.
/// </remarks>
public sealed class GameStep
{
    private readonly CommandQueue _commands;
    private readonly HandshakeGate _gate;
    private readonly Zone _zone;

    /// <summary>Cria o passo do ciclo.</summary>
    public GameStep(CommandQueue commands, HandshakeGate gate, Zone zone)
    {
        ArgumentNullException.ThrowIfNull(commands);
        ArgumentNullException.ThrowIfNull(gate);
        ArgumentNullException.ThrowIfNull(zone);

        _commands = commands;
        _gate = gate;
        _zone = zone;
    }

    /// <summary>Mensagens de jogo recebidas de sessões dentro do jogo.</summary>
    public long MessagesReceived { get; private set; }

    /// <summary>Executa um passo. Chamado pelo <see cref="FixedTickLoop"/>.</summary>
    public void Run()
    {
        while (_commands.TryRead(out var command))
        {
            var handled = _gate.Handle(command);

            switch (command.Kind)
            {
                case IncomingCommandKind.Disconnected:
                    _zone.Leave(command.SessionId);
                    break;

                case IncomingCommandKind.Message when handled:
                    // Handshake recém-aceito: a sessão está dentro do jogo e
                    // ainda não está na zona.
                    if (!_zone.HasSession(command.SessionId)
                        && _gate.TryGetCharacterName(command.SessionId, out var name)
                        && name is not null)
                    {
                        _zone.Join(command.SessionId, name);
                    }

                    break;

                case IncomingCommandKind.Message:
                    MessagesReceived++;
                    if (command.Message is MoveIntent intent)
                    {
                        _zone.SetIntent(command.SessionId, intent.Direction);
                    }

                    break;
            }
        }

        _gate.ExpireTimedOut();
        _zone.Step();
    }
}

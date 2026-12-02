using Valdren.Server.Network;
using Valdren.Server.World;
using Valdren.Shared.Messages;

namespace Valdren.Server;

/// <summary>
/// O passo do ciclo fixo, testável sem rede: drena a fila de comandos, passa
/// cada item pelo handshake, põe na zona inicial as sessões cujo login foi
/// aceito (item <see cref="IncomingCommandKind.AccountCompleted"/>), as tira da zona
/// em que estão, entrega as intenções de movimento e, no fim, avança o mundo
/// (todas as zonas e as trocas de zona).
/// </summary>
/// <remarks>
/// Único consumidor da fila de comandos e uso exclusivo da thread do ciclo:
/// a rede só enfileira, e todo efeito no jogo acontece aqui.
/// </remarks>
public sealed class GameStep
{
    private readonly CommandQueue _commands;
    private readonly HandshakeGate _gate;
    private readonly GameWorld _world;

    /// <summary>Cria o passo do ciclo.</summary>
    public GameStep(CommandQueue commands, HandshakeGate gate, GameWorld world)
    {
        ArgumentNullException.ThrowIfNull(commands);
        ArgumentNullException.ThrowIfNull(gate);
        ArgumentNullException.ThrowIfNull(world);

        _commands = commands;
        _gate = gate;
        _world = world;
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
                    _world.Leave(command.SessionId);
                    break;

                case IncomingCommandKind.Message when handled:
                    // Tratada pelo handshake (versão, pedido de conta ou recusa).
                    break;

                case IncomingCommandKind.AccountCompleted:
                    // Login recém-aceito: a sessão está dentro do jogo e ainda
                    // não está em nenhuma zona. O hash e o banco já rodaram
                    // fora do ciclo; aqui só chega o resultado.
                    if (!_world.HasSession(command.SessionId)
                        && _gate.TryGetCharacterName(command.SessionId, out var name)
                        && name is not null)
                    {
                        _world.Join(command.SessionId, name);
                    }

                    break;

                case IncomingCommandKind.Message:
                    MessagesReceived++;
                    if (command.Message is MoveIntent intent)
                    {
                        _world.SetIntent(command.SessionId, intent.Direction);
                    }

                    break;
            }
        }

        _gate.ExpireTimedOut();
        _world.Step();
    }
}

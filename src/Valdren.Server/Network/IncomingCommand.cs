using Valdren.Server.Accounts;
using Valdren.Server.Characters;
using Valdren.Shared.Messages;

namespace Valdren.Server.Network;

/// <summary>Tipo de um item da fila de comandos.</summary>
public enum IncomingCommandKind
{
    /// <summary>Uma sessão foi aceita.</summary>
    Connected,

    /// <summary>Uma sessão recebeu uma mensagem do cliente.</summary>
    Message,

    /// <summary>Uma sessão foi encerrada.</summary>
    Disconnected,

    /// <summary>
    /// Terminou, fora do ciclo, um pedido de conta (criar ou entrar) da sessão.
    /// </summary>
    AccountCompleted,

    /// <summary>
    /// Terminou, fora do ciclo, um pedido de personagem (listar, criar ou
    /// entrar no mundo) da sessão.
    /// </summary>
    CharacterCompleted,
}

/// <summary>
/// Item da fila de comandos: o que a rede (e o serviço de contas) entrega ao
/// ciclo fixo. Só o passo do ciclo consome esses itens; quem escreve nunca
/// mexe no estado do jogo.
/// </summary>
/// <param name="SessionId">Id da sessão de origem.</param>
/// <param name="Kind">Tipo do item.</param>
/// <param name="Message">Mensagem recebida, quando <paramref name="Kind"/> é <see cref="IncomingCommandKind.Message"/>.</param>
/// <param name="Reason">Motivo, quando <paramref name="Kind"/> é <see cref="IncomingCommandKind.Disconnected"/>.</param>
/// <param name="Account">
/// Resultado do pedido de conta, sem senha, quando <paramref name="Kind"/> é
/// <see cref="IncomingCommandKind.AccountCompleted"/>.
/// </param>
/// <param name="Character">
/// Resultado do pedido de personagem, quando <paramref name="Kind"/> é
/// <see cref="IncomingCommandKind.CharacterCompleted"/>.
/// </param>
public sealed record IncomingCommand(
    long SessionId,
    IncomingCommandKind Kind,
    IMessage? Message = null,
    string? Reason = null,
    AccountOutcome? Account = null,
    CharacterOutcome? Character = null)
{
    /// <summary>Cria o item de sessão aceita.</summary>
    public static IncomingCommand Connected(long sessionId) =>
        new(sessionId, IncomingCommandKind.Connected);

    /// <summary>Cria o item de mensagem recebida.</summary>
    public static IncomingCommand Received(long sessionId, IMessage message) =>
        new(sessionId, IncomingCommandKind.Message, Message: message);

    /// <summary>Cria o item de sessão encerrada, com o motivo.</summary>
    public static IncomingCommand Disconnected(long sessionId, string reason) =>
        new(sessionId, IncomingCommandKind.Disconnected, Reason: reason);

    /// <summary>Cria o item de pedido de conta concluído.</summary>
    public static IncomingCommand AccountCompleted(long sessionId, AccountOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        return new(sessionId, IncomingCommandKind.AccountCompleted, Account: outcome);
    }

    /// <summary>Cria o item de pedido de personagem concluído.</summary>
    public static IncomingCommand CharacterCompleted(long sessionId, CharacterOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        return new(sessionId, IncomingCommandKind.CharacterCompleted, Character: outcome);
    }
}

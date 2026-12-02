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
}

/// <summary>
/// Item da fila de comandos: o que a rede entrega ao ciclo fixo. Só o passo do
/// ciclo consome esses itens; a rede nunca mexe no estado do jogo.
/// </summary>
/// <param name="SessionId">Id da sessão de origem.</param>
/// <param name="Kind">Tipo do item.</param>
/// <param name="Message">Mensagem recebida, quando <paramref name="Kind"/> é <see cref="IncomingCommandKind.Message"/>.</param>
/// <param name="Reason">Motivo, quando <paramref name="Kind"/> é <see cref="IncomingCommandKind.Disconnected"/>.</param>
public sealed record IncomingCommand(
    long SessionId,
    IncomingCommandKind Kind,
    IMessage? Message = null,
    string? Reason = null)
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
}

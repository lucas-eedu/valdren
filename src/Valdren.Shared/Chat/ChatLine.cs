using Valdren.Shared.Messages;

namespace Valdren.Shared.Chat;

/// <summary>Tipo de uma linha do histórico do chat; cada um tem a sua cor no cliente.</summary>
public enum ChatLineKind
{
    /// <summary>Mensagem de jogador no canal local.</summary>
    Local,

    /// <summary>Mensagem de jogador no canal do grupo.</summary>
    Party,

    /// <summary>Mensagem de sistema enviada pelo servidor (hoje, todas do grupo).</summary>
    System,

    /// <summary>Aviso do próprio cliente: recusas, respostas de convite, comandos.</summary>
    Notice,
}

/// <summary>Uma linha do histórico do chat, como chegou (sem limpeza de exibição).</summary>
/// <param name="Kind">Tipo.</param>
/// <param name="Name">Nome de quem falou; vazio em sistema e aviso.</param>
/// <param name="Text">Texto.</param>
public sealed record ChatLine(ChatLineKind Kind, string Name, string Text)
{
    /// <summary>
    /// Linha de uma mensagem recebida: sistema vira <see cref="ChatLineKind.System"/>;
    /// senão pelo canal (grupo é <see cref="ChatLineKind.Party"/>; local ou
    /// canal desconhecido, <see cref="ChatLineKind.Local"/>).
    /// </summary>
    public static ChatLine FromMessage(ChatMessageReceived message)
    {
        ArgumentNullException.ThrowIfNull(message);

        var text = message.Text ?? string.Empty;
        if (message.IsSystem)
        {
            return new ChatLine(ChatLineKind.System, string.Empty, text);
        }

        var kind = message.Channel == ChatChannel.Party ? ChatLineKind.Party : ChatLineKind.Local;
        return new ChatLine(kind, message.SenderName ?? string.Empty, text);
    }

    /// <summary>Linha de aviso do cliente.</summary>
    public static ChatLine Notice(string text) => new(ChatLineKind.Notice, string.Empty, text ?? string.Empty);

    /// <summary>Linha de sistema montada no cliente (por exemplo, o convite recebido).</summary>
    public static ChatLine System(string text) => new(ChatLineKind.System, string.Empty, text ?? string.Empty);
}

using System.Text;
using Valdren.Shared.Messages;

namespace Valdren.Shared.Chat;

/// <summary>
/// Regras puras do chat (ver <c>docs/tecnico/chat.md</c>): alcance do canal
/// local, tamanho máximo, limite de mensagens, limpeza e validação do texto.
/// Sem relógio, rede nem banco.
/// </summary>
public static class ChatRules
{
    /// <summary>
    /// Alcance do chat local, em tiles (Chebyshev), a partir do tile de quem
    /// fala, na mesma zona. PROVISÓRIO: ver
    /// <c>docs/design/2026-12-02-valores-provisorios-chat.md</c>.
    /// </summary>
    public const int LocalRangeTiles = 20;

    /// <summary>
    /// Tamanho máximo do texto depois da limpeza, em <see cref="char"/>
    /// (unidades UTF-16 de <see cref="string.Length"/>). Acima dele, a
    /// mensagem é recusada, não cortada. PROVISÓRIO.
    /// </summary>
    public const int MaxLength = 200;

    /// <summary>Mensagens entregues por jogador dentro de <see cref="RateLimitWindow"/>. PROVISÓRIO.</summary>
    public const int RateLimitCount = 5;

    /// <summary>Janela deslizante do limite de mensagens. PROVISÓRIO.</summary>
    public static readonly TimeSpan RateLimitWindow = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Limpa o texto: nulo vira vazio, todo caractere de controle
    /// (<see cref="char.IsControl(char)"/>: C0, DEL e C1, inclusive quebra de
    /// linha e tab) é removido, sem virar espaço, e as pontas são aparadas.
    /// Não corta o tamanho.
    /// </summary>
    public static string Clean(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            if (!char.IsControl(c))
            {
                builder.Append(c);
            }
        }

        return builder.ToString().Trim();
    }

    /// <summary>
    /// Valida o canal e o tamanho do texto já limpo (o vazio é tratado antes,
    /// ignorado sem resposta).
    /// </summary>
    /// <returns>
    /// <see cref="ChatRejectReason.InvalidChannel"/> para canal diferente de
    /// <see cref="ChatChannel.Local"/> e <see cref="ChatChannel.Party"/>;
    /// <see cref="ChatRejectReason.TooLong"/> acima de <see cref="MaxLength"/>;
    /// senão <c>null</c>.
    /// </returns>
    public static ChatRejectReason? Validate(ChatChannel channel, string cleaned)
    {
        ArgumentNullException.ThrowIfNull(cleaned);

        if (channel is not (ChatChannel.Local or ChatChannel.Party))
        {
            return ChatRejectReason.InvalidChannel;
        }

        if (cleaned.Length > MaxLength)
        {
            return ChatRejectReason.TooLong;
        }

        return null;
    }
}

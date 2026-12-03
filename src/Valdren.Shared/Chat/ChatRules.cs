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
    /// Tamanho máximo do texto depois da limpeza de <see cref="Clean"/>
    /// (controles e caracteres invisíveis e de direção já removidos), em
    /// <see cref="char"/> (unidades UTF-16 de <see cref="string.Length"/>).
    /// Acima dele, a mensagem é recusada, não cortada. PROVISÓRIO.
    /// </summary>
    public const int MaxLength = 200;

    /// <summary>Mensagens entregues por jogador dentro de <see cref="RateLimitWindow"/>. PROVISÓRIO.</summary>
    public const int RateLimitCount = 5;

    /// <summary>Janela deslizante do limite de mensagens. PROVISÓRIO.</summary>
    public static readonly TimeSpan RateLimitWindow = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Limpa o texto: nulo vira vazio, todo caractere de controle
    /// (<see cref="char.IsControl(char)"/>: C0, DEL e C1, inclusive quebra de
    /// linha e tab) e os caracteres invisíveis e de direção (controles
    /// bidirecionais U+200E, U+200F, U+202A a U+202E e U+2066 a U+2069;
    /// largura zero U+200B a U+200D, U+2060 e U+FEFF; separadores U+2028 e
    /// U+2029) são removidos, sem virar espaço, e depois as pontas são
    /// aparadas. Não corta o tamanho. Decisão do dono em 2026-12-02 (#130).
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
            if (!char.IsControl(c) && !IsInvisibleOrDirectional(c))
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

    /// <summary>
    /// Os caracteres invisíveis e de direção que <see cref="Clean"/> remove,
    /// listados um a um (não toda a categoria Format).
    /// </summary>
    private static bool IsInvisibleOrDirectional(char c) => (int)c switch
    {
        // Controles bidirecionais.
        0x200E or 0x200F => true,
        >= 0x202A and <= 0x202E => true,
        >= 0x2066 and <= 0x2069 => true,

        // Largura zero.
        >= 0x200B and <= 0x200D => true,
        0x2060 or 0xFEFF => true,

        // Separadores de linha e de parágrafo.
        0x2028 or 0x2029 => true,

        _ => false,
    };
}

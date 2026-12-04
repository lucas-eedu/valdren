using System.Globalization;
using System.Text;

namespace Valdren.Shared.Chat;

/// <summary>
/// Texto mostrado de cada linha do chat. A limpeza daqui é só de exibição:
/// nada mais do que quebras é tirado. O servidor, em
/// <see cref="ChatRules.Clean"/>, já remove os controles e os caracteres
/// invisíveis e de direção (#130); a troca de U+2028 e U+2029 por espaço fica
/// aqui como defesa na exibição (ver
/// <c>docs/tecnico/interface-de-chat-e-grupo.md</c>).
/// </summary>
public static class ChatDisplay
{
    /// <summary>
    /// Troca por um espaço todo caractere de controle
    /// (<see cref="char.IsControl(char)"/>) e os separadores de linha e de
    /// parágrafo (U+2028 e U+2029), para nenhuma linha quebrar. Nulo vira vazio.
    /// </summary>
    public static string Sanitize(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            var category = char.GetUnicodeCategory(c);
            var breaks = char.IsControl(c)
                || category is UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;
            builder.Append(breaks ? ' ' : c);
        }

        return builder.ToString();
    }

    /// <summary>
    /// Texto da linha, com nome e texto já passados por <see cref="Sanitize"/>.
    /// Local: "nome: texto"; grupo: "[Grupo] nome: texto"; sistema:
    /// "[Grupo] texto"; aviso: o texto. PROVISÓRIO.
    /// </summary>
    public static string Format(ChatLine line)
    {
        ArgumentNullException.ThrowIfNull(line);

        var name = Sanitize(line.Name);
        var text = Sanitize(line.Text);
        return line.Kind switch
        {
            ChatLineKind.Party => $"{ChatClientTexts.PartyPrefix} {name}: {text}",
            ChatLineKind.System => $"{ChatClientTexts.PartyPrefix} {text}",
            ChatLineKind.Notice => text,
            _ => $"{name}: {text}",
        };
    }
}

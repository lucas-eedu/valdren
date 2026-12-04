namespace Valdren.Shared.Chat;

/// <summary>O que a linha digitada no chat pede (ver <c>docs/tecnico/interface-de-chat-e-grupo.md</c>).</summary>
public enum ChatCommandKind
{
    /// <summary>Linha vazia ou só com espaços: nada é enviado.</summary>
    Empty,

    /// <summary>Texto para o canal local.</summary>
    Say,

    /// <summary><c>/g &lt;texto&gt;</c>: texto para o canal do grupo.</summary>
    Party,

    /// <summary><c>/convidar &lt;nome&gt;</c>: convite pelo nome.</summary>
    Invite,

    /// <summary><c>/sair</c>: sair do grupo.</summary>
    Leave,

    /// <summary><c>/g</c>, <c>/convidar</c> ou <c>/trocar</c> sem argumento.</summary>
    MissingArgument,

    /// <summary>Outra palavra começando com <c>/</c>.</summary>
    Unknown,

    /// <summary>Texto local ou de grupo, depois da limpeza, maior que <see cref="ChatRules.MaxLength"/>.</summary>
    TooLong,

    /// <summary><c>/recolher</c>: alterna o recolhimento automático do loot (o resto da linha é ignorado).</summary>
    ToggleAutoLoot,

    /// <summary><c>/cacar</c> ou <c>/caçar</c>: liga ou desliga o macro de caça (o resto da linha é ignorado).</summary>
    ToggleHunt,

    /// <summary><c>/trocar &lt;nome&gt;</c>: pedido de troca pelo nome.</summary>
    Trade,

    /// <summary><c>/loja</c>: abre a montagem da loja de jogador, ou a janela da própria loja aberta (o resto da linha é ignorado).</summary>
    Shop,
}

/// <summary>
/// Resultado do <see cref="ChatCommandParser"/>.
/// </summary>
/// <param name="Kind">Tipo.</param>
/// <param name="Argument">
/// <see cref="ChatCommandKind.Say"/> e <see cref="ChatCommandKind.Party"/>: o
/// texto já limpo; <see cref="ChatCommandKind.Invite"/> e
/// <see cref="ChatCommandKind.Trade"/>: o nome;
/// <see cref="ChatCommandKind.MissingArgument"/>: o comando reconhecido, em
/// minúsculas (<c>/g</c>, <c>/convidar</c> ou <c>/trocar</c>); <see cref="ChatCommandKind.Unknown"/>:
/// o comando como foi digitado; <see cref="ChatCommandKind.TooLong"/>: o texto
/// limpo; nos demais, vazio.
/// </param>
public sealed record ChatCommand(ChatCommandKind Kind, string Argument)
{
    /// <summary>Linha vazia.</summary>
    public static ChatCommand Empty { get; } = new(ChatCommandKind.Empty, string.Empty);
}

/// <summary>
/// Interpreta a linha digitada na caixa do chat. Comando só no início da
/// linha (depois de espaços), sem diferenciar maiúsculas, seguido de espaço ou
/// do fim da linha. Sem Godot nem rede: o cliente decide o que enviar a partir
/// do resultado.
/// </summary>
public static class ChatCommandParser
{
    /// <summary>Comando do chat de grupo.</summary>
    public const string PartyCommand = "/g";

    /// <summary>Comando de convite pelo nome.</summary>
    public const string InviteCommand = "/convidar";

    /// <summary>Comando de sair do grupo.</summary>
    public const string LeaveCommand = "/sair";

    /// <summary>
    /// Comando de alternar o recolhimento automático do loot. PROVISÓRIO: ver
    /// <c>docs/design/2026-12-04-valores-provisorios-auto-loot.md</c>.
    /// </summary>
    public const string AutoLootCommand = "/recolher";

    /// <summary>
    /// Comando de ligar ou desligar o macro de caça. PROVISÓRIO: ver
    /// <c>docs/design/2026-12-04-valores-provisorios-macro-de-caca.md</c>.
    /// </summary>
    public const string HuntCommand = "/cacar";

    /// <summary>O mesmo comando de <see cref="HuntCommand"/>, com cedilha. PROVISÓRIO.</summary>
    public const string HuntCommandAccented = "/caçar";

    /// <summary>
    /// Comando de pedir troca pelo nome. PROVISÓRIO: ver
    /// <c>docs/design/2026-12-04-valores-provisorios-troca.md</c>.
    /// </summary>
    public const string TradeCommand = "/trocar";

    /// <summary>
    /// Comando de abrir a loja de jogador. PROVISÓRIO: ver
    /// <c>docs/design/2026-12-04-valores-provisorios-lojas.md</c>.
    /// </summary>
    public const string ShopCommand = "/loja";

    /// <summary>Interpreta a linha.</summary>
    public static ChatCommand Parse(string? line)
    {
        if (line is null)
        {
            return ChatCommand.Empty;
        }

        var trimmed = line.TrimStart();
        if (!trimmed.StartsWith('/'))
        {
            return Text(ChatCommandKind.Say, line);
        }

        var end = 0;
        while (end < trimmed.Length && !IsSeparator(trimmed[end]))
        {
            end++;
        }

        var command = trimmed[..end];
        var rest = trimmed[end..];

        if (string.Equals(command, PartyCommand, StringComparison.OrdinalIgnoreCase))
        {
            return ChatRules.Clean(rest).Length == 0
                ? new ChatCommand(ChatCommandKind.MissingArgument, PartyCommand)
                : Text(ChatCommandKind.Party, rest);
        }

        if (string.Equals(command, InviteCommand, StringComparison.OrdinalIgnoreCase))
        {
            var name = FirstWord(rest);
            return name.Length == 0
                ? new ChatCommand(ChatCommandKind.MissingArgument, InviteCommand)
                : new ChatCommand(ChatCommandKind.Invite, name);
        }

        if (string.Equals(command, LeaveCommand, StringComparison.OrdinalIgnoreCase))
        {
            return new ChatCommand(ChatCommandKind.Leave, string.Empty);
        }

        if (string.Equals(command, AutoLootCommand, StringComparison.OrdinalIgnoreCase))
        {
            return new ChatCommand(ChatCommandKind.ToggleAutoLoot, string.Empty);
        }

        if (string.Equals(command, HuntCommand, StringComparison.OrdinalIgnoreCase)
            || string.Equals(command, HuntCommandAccented, StringComparison.OrdinalIgnoreCase))
        {
            return new ChatCommand(ChatCommandKind.ToggleHunt, string.Empty);
        }

        if (string.Equals(command, TradeCommand, StringComparison.OrdinalIgnoreCase))
        {
            var name = FirstWord(rest);
            return name.Length == 0
                ? new ChatCommand(ChatCommandKind.MissingArgument, TradeCommand)
                : new ChatCommand(ChatCommandKind.Trade, name);
        }

        if (string.Equals(command, ShopCommand, StringComparison.OrdinalIgnoreCase))
        {
            return new ChatCommand(ChatCommandKind.Shop, string.Empty);
        }

        return new ChatCommand(ChatCommandKind.Unknown, command);
    }

    /// <summary>Texto local ou de grupo: limpo, vazio vira <see cref="ChatCommandKind.Empty"/> e longo vira <see cref="ChatCommandKind.TooLong"/>.</summary>
    private static ChatCommand Text(ChatCommandKind kind, string raw)
    {
        var cleaned = ChatRules.Clean(raw);
        if (cleaned.Length == 0)
        {
            return ChatCommand.Empty;
        }

        return cleaned.Length > ChatRules.MaxLength
            ? new ChatCommand(ChatCommandKind.TooLong, cleaned)
            : new ChatCommand(kind, cleaned);
    }

    /// <summary>Primeira palavra depois do comando, aparada e sem caracteres de controle.</summary>
    private static string FirstWord(string rest)
    {
        var start = 0;
        while (start < rest.Length && IsSeparator(rest[start]))
        {
            start++;
        }

        var end = start;
        while (end < rest.Length && !IsSeparator(rest[end]))
        {
            end++;
        }

        return rest[start..end];
    }

    private static bool IsSeparator(char c) => char.IsWhiteSpace(c) || char.IsControl(c);
}

using Valdren.Shared.Messages;

namespace Valdren.Shared.Chat;

/// <summary>
/// Textos do cliente para o chat e o grupo: recusas, respostas de convite,
/// saída do grupo, avisos dos comandos e rótulos do quadro e dos menus (ver
/// <c>docs/tecnico/interface-de-chat-e-grupo.md</c>). As mensagens de sistema
/// que o servidor manda ficam em <see cref="ChatTexts"/>. PROVISÓRIO: ver
/// <c>docs/design/2026-12-02-valores-provisorios-interface-de-chat-e-grupo.md</c>.
/// </summary>
public static class ChatClientTexts
{
    /// <summary>Prefixo das linhas do grupo e de sistema. PROVISÓRIO.</summary>
    public const string PartyPrefix = "[Grupo]";

    /// <summary>Título do quadro do grupo. PROVISÓRIO.</summary>
    public const string PartyTitle = "Grupo";

    /// <summary>Botão do quadro para sair do grupo. PROVISÓRIO.</summary>
    public const string LeaveParty = "Sair do grupo";

    /// <summary>Item do menu do líder na linha de outro membro. PROVISÓRIO.</summary>
    public const string Promote = "Passar a liderança";

    /// <summary>Item do menu do líder na linha de outro membro. PROVISÓRIO.</summary>
    public const string Kick = "Expulsar do grupo";

    /// <summary>Item do menu do botão direito num jogador. PROVISÓRIO.</summary>
    public const string InviteToParty = "Convidar para o grupo";

    /// <summary>Marca do líder no quadro. PROVISÓRIO.</summary>
    public const string LeaderMark = "(líder)";

    /// <summary>Marca do próprio jogador no quadro. PROVISÓRIO.</summary>
    public const string SelfMark = "(você)";

    /// <summary>Botão de aceitar o convite. PROVISÓRIO.</summary>
    public const string Accept = "Aceitar";

    /// <summary>Botão de recusar o convite. PROVISÓRIO.</summary>
    public const string Decline = "Recusar";

    /// <summary>Clique num membro sem boneco na zona atual. PROVISÓRIO.</summary>
    public const string MemberTooFar = "Esse membro está longe demais.";

    /// <summary><c>/g</c> sem texto. PROVISÓRIO.</summary>
    public const string MissingPartyText = "Escreva a mensagem depois de /g.";

    /// <summary><c>/convidar</c> sem nome. PROVISÓRIO.</summary>
    public const string MissingInviteName = "Escreva o nome depois de /convidar.";

    /// <summary>
    /// <c>/trocar</c> sem nome. PROVISÓRIO: ver
    /// <c>docs/design/2026-12-04-valores-provisorios-troca.md</c>.
    /// </summary>
    public const string MissingTradeName = "Use /trocar <nome>.";

    /// <summary>Texto acima do máximo (o mesmo da recusa do servidor). PROVISÓRIO.</summary>
    public static readonly string MessageTooLong = $"Mensagem longa demais (máximo de {ChatRules.MaxLength} caracteres).";

    /// <summary>Membro em outra zona, no quadro. PROVISÓRIO.</summary>
    public static string InOtherZone(string zoneName) => $"em {zoneName}";

    /// <summary>Convite recebido (painel e linha de sistema). PROVISÓRIO.</summary>
    public static string InviteReceived(string name) => $"{name} convida você para o grupo.";

    /// <summary>Convite enviado (o servidor não confirma o envio). PROVISÓRIO.</summary>
    public static string InviteSent(string name) => $"Convite enviado para {name}.";

    /// <summary>Comando desconhecido. PROVISÓRIO.</summary>
    public static string UnknownCommand(string command) =>
        $"Comando desconhecido: {command}. Use /g, /convidar, /sair, /recolher, /trocar, /loja ou /cacar.";

    /// <summary>Comando sem argumento: o texto do comando reconhecido.</summary>
    public static string MissingArgument(string command) => command?.ToLowerInvariant() switch
    {
        ChatCommandParser.InviteCommand => MissingInviteName,
        ChatCommandParser.TradeCommand => MissingTradeName,
        _ => MissingPartyText,
    };

    /// <summary>Convite terminado sem virar grupo. PROVISÓRIO.</summary>
    public static string InviteAnswered(string name, PartyInviteOutcome outcome) => outcome switch
    {
        PartyInviteOutcome.Declined => $"{name} recusou o convite.",
        PartyInviteOutcome.Expired => $"O convite com {name} expirou.",
        _ => $"O convite com {name} terminou.",
    };

    /// <summary>O próprio jogador deixou o grupo. PROVISÓRIO.</summary>
    public static string PartyLeft(PartyLeftReason reason) => reason switch
    {
        PartyLeftReason.Left => "Você saiu do grupo.",
        PartyLeftReason.Kicked => "Você foi expulso do grupo.",
        PartyLeftReason.Disbanded => "O grupo se desfez.",
        _ => "Você não está mais no grupo.",
    };

    /// <summary>Recusa de um pedido de grupo. PROVISÓRIO.</summary>
    public static string PartyRejected(PartyRejectReason reason) => reason switch
    {
        PartyRejectReason.TargetNotFound => "Jogador não encontrado.",
        PartyRejectReason.CannotInviteSelf => "Você não pode convidar a si mesmo.",
        PartyRejectReason.NotLeader => "Só o líder do grupo pode fazer isso.",
        PartyRejectReason.TargetInParty => "Esse jogador já está em um grupo.",
        PartyRejectReason.TargetHasInvite => "Esse jogador já tem um convite pendente.",
        PartyRejectReason.PartyFull => "O grupo está cheio.",
        PartyRejectReason.NoInvite => "Não há convite pendente.",
        PartyRejectReason.InviterUnavailable => "Quem convidou não está mais disponível.",
        PartyRejectReason.NotInParty => NotInParty,
        PartyRejectReason.NotMember => "Esse jogador não é do seu grupo.",
        _ => "Não foi possível concluir o pedido do grupo.",
    };

    /// <summary>Recusa de uma mensagem de chat. PROVISÓRIO.</summary>
    public static string ChatRejected(ChatRejectReason reason) => reason switch
    {
        ChatRejectReason.InvalidChannel => "Canal de chat inválido.",
        ChatRejectReason.TooLong => MessageTooLong,
        ChatRejectReason.RateLimited => "Mensagens demais em pouco tempo. Aguarde um instante.",
        ChatRejectReason.NotInParty => NotInParty,
        _ => "Não foi possível enviar a mensagem.",
    };

    private const string NotInParty = "Você não está em um grupo.";
}

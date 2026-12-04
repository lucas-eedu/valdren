using Valdren.Shared.Chat;
using Valdren.Shared.Messages;

namespace Valdren.Tests;

/// <summary>Textos do cliente para o chat e o grupo (<see cref="ChatClientTexts"/>).</summary>
public class ChatClientTextsTests
{
    public static TheoryData<ChatRejectReason> ChatReasons() => WithOutside<ChatRejectReason>();

    public static TheoryData<PartyRejectReason> PartyReasons() => WithOutside<PartyRejectReason>();

    public static TheoryData<PartyInviteOutcome> Outcomes() => WithOutside<PartyInviteOutcome>();

    public static TheoryData<PartyLeftReason> LeftReasons() => WithOutside<PartyLeftReason>();

    [Theory]
    [MemberData(nameof(ChatReasons))]
    public void ChatRejected_HasTextForEveryReason(ChatRejectReason reason)
    {
        Assert.False(string.IsNullOrWhiteSpace(ChatClientTexts.ChatRejected(reason)));
    }

    [Theory]
    [MemberData(nameof(PartyReasons))]
    public void PartyRejected_HasTextForEveryReason(PartyRejectReason reason)
    {
        Assert.False(string.IsNullOrWhiteSpace(ChatClientTexts.PartyRejected(reason)));
    }

    [Theory]
    [MemberData(nameof(Outcomes))]
    public void InviteAnswered_HasTextForEveryOutcome_WithTheName(PartyInviteOutcome outcome)
    {
        Assert.Contains("Aria", ChatClientTexts.InviteAnswered("Aria", outcome));
    }

    [Theory]
    [MemberData(nameof(LeftReasons))]
    public void PartyLeft_HasTextForEveryReason(PartyLeftReason reason)
    {
        Assert.False(string.IsNullOrWhiteSpace(ChatClientTexts.PartyLeft(reason)));
    }

    [Fact]
    public void TextsWithAName_IncludeTheName()
    {
        Assert.Contains("Aria", ChatClientTexts.InviteReceived("Aria"));
        Assert.Contains("Aria", ChatClientTexts.InviteSent("Aria"));
        Assert.Contains("/xyz", ChatClientTexts.UnknownCommand("/xyz"));
        Assert.Contains("Vila de Tharn", ChatClientTexts.InOtherZone("Vila de Tharn"));
    }

    [Fact]
    public void ProvisionalTexts_AreTheProposedOnes()
    {
        Assert.Equal("Aria convida você para o grupo.", ChatClientTexts.InviteReceived("Aria"));
        Assert.Equal("Convite enviado para Aria.", ChatClientTexts.InviteSent("Aria"));
        Assert.Equal("Aria recusou o convite.", ChatClientTexts.InviteAnswered("Aria", PartyInviteOutcome.Declined));
        Assert.Equal("O convite com Aria expirou.", ChatClientTexts.InviteAnswered("Aria", PartyInviteOutcome.Expired));
        Assert.Equal("O convite com Aria terminou.", ChatClientTexts.InviteAnswered("Aria", PartyInviteOutcome.Unknown));
        Assert.Equal("Você saiu do grupo.", ChatClientTexts.PartyLeft(PartyLeftReason.Left));
        Assert.Equal("Você foi expulso do grupo.", ChatClientTexts.PartyLeft(PartyLeftReason.Kicked));
        Assert.Equal("O grupo se desfez.", ChatClientTexts.PartyLeft(PartyLeftReason.Disbanded));
        Assert.Equal("Você não está mais no grupo.", ChatClientTexts.PartyLeft(PartyLeftReason.Unknown));
        Assert.Equal("Jogador não encontrado.", ChatClientTexts.PartyRejected(PartyRejectReason.TargetNotFound));
        Assert.Equal("Você não pode convidar a si mesmo.", ChatClientTexts.PartyRejected(PartyRejectReason.CannotInviteSelf));
        Assert.Equal("Só o líder do grupo pode fazer isso.", ChatClientTexts.PartyRejected(PartyRejectReason.NotLeader));
        Assert.Equal("Esse jogador já está em um grupo.", ChatClientTexts.PartyRejected(PartyRejectReason.TargetInParty));
        Assert.Equal("Esse jogador já tem um convite pendente.", ChatClientTexts.PartyRejected(PartyRejectReason.TargetHasInvite));
        Assert.Equal("O grupo está cheio.", ChatClientTexts.PartyRejected(PartyRejectReason.PartyFull));
        Assert.Equal("Não há convite pendente.", ChatClientTexts.PartyRejected(PartyRejectReason.NoInvite));
        Assert.Equal("Quem convidou não está mais disponível.", ChatClientTexts.PartyRejected(PartyRejectReason.InviterUnavailable));
        Assert.Equal("Você não está em um grupo.", ChatClientTexts.PartyRejected(PartyRejectReason.NotInParty));
        Assert.Equal("Esse jogador não é do seu grupo.", ChatClientTexts.PartyRejected(PartyRejectReason.NotMember));
        Assert.Equal("Não foi possível concluir o pedido do grupo.", ChatClientTexts.PartyRejected(PartyRejectReason.Unknown));
        Assert.Equal("Canal de chat inválido.", ChatClientTexts.ChatRejected(ChatRejectReason.InvalidChannel));
        Assert.Equal("Mensagem longa demais (máximo de 200 caracteres).", ChatClientTexts.ChatRejected(ChatRejectReason.TooLong));
        Assert.Equal("Mensagens demais em pouco tempo. Aguarde um instante.", ChatClientTexts.ChatRejected(ChatRejectReason.RateLimited));
        Assert.Equal("Você não está em um grupo.", ChatClientTexts.ChatRejected(ChatRejectReason.NotInParty));
        Assert.Equal("Não foi possível enviar a mensagem.", ChatClientTexts.ChatRejected(ChatRejectReason.Unknown));
        Assert.Equal("Mensagem longa demais (máximo de 200 caracteres).", ChatClientTexts.MessageTooLong);
        Assert.Equal("Comando desconhecido: /xyz. Use /g, /convidar, /sair, /recolher, /trocar, /loja ou /cacar.", ChatClientTexts.UnknownCommand("/xyz"));
        Assert.Equal("Escreva a mensagem depois de /g.", ChatClientTexts.MissingArgument("/g"));
        Assert.Equal("Escreva o nome depois de /convidar.", ChatClientTexts.MissingArgument("/convidar"));
        Assert.Equal("Use /trocar <nome>.", ChatClientTexts.MissingArgument("/trocar"));
        Assert.Equal("Use /trocar <nome>.", ChatClientTexts.MissingArgument("/TROCAR"));
        Assert.Equal("Esse membro está longe demais.", ChatClientTexts.MemberTooFar);
        Assert.Equal("em Vila de Tharn", ChatClientTexts.InOtherZone("Vila de Tharn"));
    }

    [Fact]
    public void Labels_AreTheProposedOnes()
    {
        Assert.Equal("Grupo", ChatClientTexts.PartyTitle);
        Assert.Equal("Sair do grupo", ChatClientTexts.LeaveParty);
        Assert.Equal("Passar a liderança", ChatClientTexts.Promote);
        Assert.Equal("Expulsar do grupo", ChatClientTexts.Kick);
        Assert.Equal("Convidar para o grupo", ChatClientTexts.InviteToParty);
        Assert.Equal("(líder)", ChatClientTexts.LeaderMark);
        Assert.Equal("(você)", ChatClientTexts.SelfMark);
        Assert.Equal("Aceitar", ChatClientTexts.Accept);
        Assert.Equal("Recusar", ChatClientTexts.Decline);
    }

    private static TheoryData<T> WithOutside<T>()
        where T : struct, Enum
    {
        var data = new TheoryData<T>();
        foreach (var value in Enum.GetValues<T>())
        {
            data.Add(value);
        }

        data.Add((T)(object)(byte)200);
        return data;
    }
}

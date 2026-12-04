using Valdren.Shared.Messages;
using Valdren.Shared.Trade;

namespace Valdren.Tests;

/// <summary>Textos provisórios da troca.</summary>
public class TradeTextsTests
{
    [Fact]
    public void EveryCloseReason_HasAText()
    {
        foreach (var reason in Enum.GetValues<TradeCloseReason>())
        {
            Assert.False(string.IsNullOrWhiteSpace(TradeTexts.Closed("Brann", reason)));
        }

        Assert.False(string.IsNullOrWhiteSpace(TradeTexts.Closed("Brann", (TradeCloseReason)200)));
    }

    [Fact]
    public void EveryRejectReason_HasAText()
    {
        foreach (var reason in Enum.GetValues<TradeRejectReason>())
        {
            Assert.False(string.IsNullOrWhiteSpace(TradeTexts.Rejected(reason)));
        }

        Assert.False(string.IsNullOrWhiteSpace(TradeTexts.Rejected((TradeRejectReason)200)));
    }

    [Fact]
    public void Texts_AreTheProposedOnes()
    {
        Assert.Equal("Propor troca", TradeTexts.ProposeTrade);
        Assert.Equal("Pedido de troca enviado a Brann.", TradeTexts.RequestSent("Brann"));
        Assert.Equal("Brann quer trocar com você.", TradeTexts.RequestReceived("Brann"));
        Assert.Equal("Aceitar", TradeTexts.Accept);
        Assert.Equal("Recusar", TradeTexts.Decline);
        Assert.Equal("Confirmar", TradeTexts.Confirm);
        Assert.Equal("Cancelar", TradeTexts.Cancel);
        Assert.Equal("Sua oferta", TradeTexts.MyOfferTitle);
        Assert.Equal("Oferta de Brann", TradeTexts.PartnerOfferTitle("Brann"));
        Assert.Equal("Confirmado", TradeTexts.ConfirmedMark);
        Assert.Equal("Troca com Brann concluída.", TradeTexts.Closed("Brann", TradeCloseReason.Completed));
        Assert.Equal("Você cancelou a troca.", TradeTexts.Closed("Brann", TradeCloseReason.Cancelled));
        Assert.Equal("Brann cancelou a troca.", TradeTexts.Closed("Brann", TradeCloseReason.PartnerCancelled));
        Assert.Equal("Brann recusou a troca.", TradeTexts.Closed("Brann", TradeCloseReason.Declined));
        Assert.Equal("O pedido de troca expirou.", TradeTexts.Closed("Brann", TradeCloseReason.Expired));
        Assert.Equal("A troca foi cancelada: vocês se afastaram.", TradeTexts.Closed("Brann", TradeCloseReason.TooFar));
        Assert.Equal("A troca foi cancelada: alguém morreu.", TradeTexts.Closed("Brann", TradeCloseReason.Died));
        Assert.Equal("A troca foi cancelada: alguém entrou em combate.", TradeTexts.Closed("Brann", TradeCloseReason.InCombat));
        Assert.Equal("Brann saiu do jogo.", TradeTexts.Closed("Brann", TradeCloseReason.Disconnected));
        Assert.Equal("A troca falhou: inventário cheio.", TradeTexts.Closed("Brann", TradeCloseReason.InventoryFull));
        Assert.Equal(
            "A troca falhou: um item oferecido não está mais no inventário.",
            TradeTexts.Closed("Brann", TradeCloseReason.OfferUnavailable));
        Assert.Equal("Oferta grande demais (máximo de 10 itens).", TradeTexts.Rejected(TradeRejectReason.OfferTooLarge));
        Assert.Equal("A oferta mudou; confira e confirme de novo.", TradeTexts.Rejected(TradeRejectReason.StaleRevision));
        Assert.Equal("Esse jogador está morto.", TradeTexts.Rejected(TradeRejectReason.TargetDead));
    }

    [Fact]
    public void RejectTexts_AreDistinctPerReason()
    {
        var texts = Enum.GetValues<TradeRejectReason>()
            .Where(r => r != TradeRejectReason.Unknown)
            .Select(TradeTexts.Rejected)
            .ToArray();

        Assert.Equal(texts.Length, texts.Distinct(StringComparer.Ordinal).Count());
    }
}

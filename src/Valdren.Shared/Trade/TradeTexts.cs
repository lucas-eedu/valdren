using Valdren.Shared.Messages;

namespace Valdren.Shared.Trade;

/// <summary>
/// Textos do cliente para a troca direta: o menu, o pedido, a janela, os
/// fechamentos e as recusas (ver
/// <c>docs/tecnico/2026-12-04-troca-entre-jogadores.md</c>). PROVISÓRIO: ver
/// <c>docs/design/2026-12-04-valores-provisorios-troca.md</c>.
/// </summary>
public static class TradeTexts
{
    /// <summary>Item do menu do botão direito num jogador.</summary>
    public const string ProposeTrade = "Propor troca";

    /// <summary>Botão de aceitar o pedido.</summary>
    public const string Accept = "Aceitar";

    /// <summary>Botão de recusar o pedido.</summary>
    public const string Decline = "Recusar";

    /// <summary>Botão de confirmar a troca.</summary>
    public const string Confirm = "Confirmar";

    /// <summary>Botão de cancelar a troca.</summary>
    public const string Cancel = "Cancelar";

    /// <summary>Título da coluna da própria oferta.</summary>
    public const string MyOfferTitle = "Sua oferta";

    /// <summary>Marca de confirmação de um lado.</summary>
    public const string ConfirmedMark = "Confirmado";

    /// <summary>Dica da janela: como oferecer e tirar itens.</summary>
    public const string DropHint = "Arraste itens do inventário para cá; clique numa entrada para tirá-la.";

    /// <summary>Título da coluna da oferta do parceiro.</summary>
    public static string PartnerOfferTitle(string name) => $"Oferta de {name}";

    /// <summary>Pedido enviado (o servidor não confirma o envio).</summary>
    public static string RequestSent(string name) => $"Pedido de troca enviado a {name}.";

    /// <summary>Pedido recebido (diálogo e linha do chat).</summary>
    public static string RequestReceived(string name) => $"{name} quer trocar com você.";

    /// <summary>Linha do chat de cada fechamento.</summary>
    public static string Closed(string name, TradeCloseReason reason) => reason switch
    {
        TradeCloseReason.Completed => $"Troca com {name} concluída.",
        TradeCloseReason.Cancelled => "Você cancelou a troca.",
        TradeCloseReason.PartnerCancelled => $"{name} cancelou a troca.",
        TradeCloseReason.Declined => $"{name} recusou a troca.",
        TradeCloseReason.Expired => "O pedido de troca expirou.",
        TradeCloseReason.TooFar => "A troca foi cancelada: vocês se afastaram.",
        TradeCloseReason.Died => "A troca foi cancelada: alguém morreu.",
        TradeCloseReason.InCombat => "A troca foi cancelada: alguém entrou em combate.",
        TradeCloseReason.Disconnected => $"{name} saiu do jogo.",
        TradeCloseReason.InventoryFull => "A troca falhou: inventário cheio.",
        TradeCloseReason.OfferUnavailable => "A troca falhou: um item oferecido não está mais no inventário.",
        _ => "A troca foi encerrada.",
    };

    /// <summary>Linha do chat de cada recusa.</summary>
    public static string Rejected(TradeRejectReason reason) => reason switch
    {
        TradeRejectReason.TargetNotFound => "Jogador não encontrado.",
        TradeRejectReason.CannotTradeSelf => "Você não pode trocar consigo mesmo.",
        TradeRejectReason.TooFar => "Longe demais para trocar.",
        TradeRejectReason.TargetBusy => "Esse jogador já está em uma troca.",
        TradeRejectReason.AlreadyTrading => "Você já está em uma troca.",
        TradeRejectReason.InCombat => "Não é possível trocar em combate.",
        TradeRejectReason.Dead => "Não é possível trocar morto.",
        TradeRejectReason.TargetHasRequest => "Esse jogador já tem um pedido de troca.",
        TradeRejectReason.NoRequest => "Nenhum pedido de troca.",
        TradeRejectReason.NotTrading => "Você não está em uma troca.",
        TradeRejectReason.ItemNotTradable => "Esse item não pode ser trocado.",
        TradeRejectReason.NotEnough => "Você não tem essa quantidade.",
        TradeRejectReason.OfferTooLarge => $"Oferta grande demais (máximo de {TradeRules.MaxOfferEntries} itens).",
        TradeRejectReason.InvalidQuantity => "Quantidade inválida.",
        TradeRejectReason.StaleRevision => "A oferta mudou; confira e confirme de novo.",
        TradeRejectReason.TargetInCombat => "Esse jogador está em combate.",
        TradeRejectReason.TargetDead => "Esse jogador está morto.",
        _ => "Não foi possível concluir o pedido de troca.",
    };
}

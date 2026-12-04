using Valdren.Shared.Messages;
using Valdren.Shared.Trade;

namespace Valdren.Tests;

/// <summary>Espelho da troca no cliente: só muda com o servidor e monta os pedidos.</summary>
public class ClientTradeStateTests
{
    private static ClientTradeState Opened()
    {
        var state = new ClientTradeState();
        state.Open(new TradeOpened(7, "Brann"));
        state.Apply(new TradeState(1, [], [], false, false));
        return state;
    }

    [Fact]
    public void StartsClosed_AndBuildsNothing()
    {
        var state = new ClientTradeState();

        Assert.False(state.IsOpen);
        Assert.Null(state.WithItemAdded("tonico-de-cicatriz", 1, 5));
        Assert.Null(state.WithItemRemoved("tonico-de-cicatriz"));
        Assert.Null(state.Confirm());

        // Estado sem troca aberta é ignorado.
        state.Apply(new TradeState(3, [new("a", 1)], [], true, true));
        Assert.Equal(0, state.Revision);
        Assert.Empty(state.MyOffer);
    }

    [Fact]
    public void Open_KeepsThePartner_WithEmptyOffers()
    {
        var state = Opened();

        Assert.True(state.IsOpen);
        Assert.Equal(7, state.PartnerEntityId);
        Assert.Equal("Brann", state.PartnerName);
        Assert.Equal(1, state.Revision);
        Assert.Empty(state.MyOffer);
        Assert.Empty(state.PartnerOffer);
        Assert.False(state.MyConfirmed);
        Assert.False(state.PartnerConfirmed);
    }

    [Fact]
    public void Apply_CopiesTheServerState()
    {
        var state = Opened();

        state.Apply(new TradeState(4, [new("tonico-de-cicatriz", 2)], [new("espada-de-desbravador", 1)], true, false));

        Assert.Equal(4, state.Revision);
        Assert.Equal([new TradeOfferItem("tonico-de-cicatriz", 2)], state.MyOffer);
        Assert.Equal([new TradeOfferItem("espada-de-desbravador", 1)], state.PartnerOffer);
        Assert.True(state.MyConfirmed);
        Assert.False(state.PartnerConfirmed);
    }

    [Fact]
    public void WithItemAdded_SumsToWhatIsOffered_LimitedToTheInventoryTotal_InOrdinalOrder()
    {
        var state = Opened();
        state.Apply(new TradeState(2, [new("tonico-de-cicatriz", 3)], [], false, false));

        var offer = state.WithItemAdded("tonico-de-cicatriz", 5, 6);
        Assert.Equal(new TradeSetOffer([new TradeOfferItem("tonico-de-cicatriz", 6)]), offer);

        offer = state.WithItemAdded("espada-de-desbravador", 1, 1);
        Assert.Equal(
            new TradeSetOffer([new TradeOfferItem("espada-de-desbravador", 1), new TradeOfferItem("tonico-de-cicatriz", 3)]),
            offer);

        // O pedido não muda o estado: só o TradeState do servidor muda.
        Assert.Equal([new TradeOfferItem("tonico-de-cicatriz", 3)], state.MyOffer);
    }

    [Fact]
    public void WithItemAdded_NothingNew_IsNull()
    {
        var state = Opened();
        state.Apply(new TradeState(2, [new("tonico-de-cicatriz", 5)], [], false, false));

        Assert.Null(state.WithItemAdded("tonico-de-cicatriz", 3, 5));
        Assert.Null(state.WithItemAdded("tonico-de-cicatriz", 0, 9));
        Assert.Null(state.WithItemAdded(string.Empty, 1, 9));
        Assert.Null(state.WithItemAdded(null, 1, 9));
        Assert.Null(state.WithItemAdded("espada-de-desbravador", 1, 0));
    }

    [Fact]
    public void WithItemRemoved_TakesTheEntryOut()
    {
        var state = Opened();
        state.Apply(new TradeState(2, [new("espada-de-desbravador", 1), new("tonico-de-cicatriz", 5)], [], false, false));

        Assert.Equal(
            new TradeSetOffer([new TradeOfferItem("tonico-de-cicatriz", 5)]),
            state.WithItemRemoved("espada-de-desbravador"));
        Assert.Null(state.WithItemRemoved("infusao-de-vigilia"));
    }

    [Fact]
    public void Confirm_UsesTheCurrentRevision_OnlyOncePerRevision()
    {
        var state = Opened();
        state.Apply(new TradeState(5, [], [], false, true));

        Assert.Equal(new TradeConfirm(5), state.Confirm());

        state.Apply(new TradeState(5, [], [], true, true));
        Assert.Null(state.Confirm());

        state.Apply(new TradeState(6, [], [], false, false));
        Assert.Equal(new TradeConfirm(6), state.Confirm());
    }

    [Fact]
    public void Clear_ForgetsEverything()
    {
        var state = Opened();
        state.Apply(new TradeState(5, [new("a", 1)], [new("b", 2)], true, true));

        state.Clear();

        Assert.False(state.IsOpen);
        Assert.Equal(0, state.PartnerEntityId);
        Assert.Equal(string.Empty, state.PartnerName);
        Assert.Equal(0, state.Revision);
        Assert.Empty(state.MyOffer);
        Assert.Empty(state.PartnerOffer);
        Assert.False(state.MyConfirmed);
        Assert.False(state.PartnerConfirmed);
    }
}

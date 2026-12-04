using Valdren.Shared.ActionBar;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;
using static Valdren.Tests.TradeTestWorld;

namespace Valdren.Tests;

/// <summary>
/// Troca entre jogadores no passo do ciclo (#236), sem rede nem banco (ver
/// <see cref="TradeTestWorld"/>): a troca completa pelas mensagens, a
/// gravação conjunta com a barra de ação, os cancelamentos por distância,
/// morte, combate, troca de zona e desconexão, o <c>/trocar</c> entre zonas e
/// os comandos de sessão fora do jogo.
/// </summary>
public class TradeStepTests
{
    private readonly TradeTestWorld _w = new();

    [Fact]
    public void FullTrade_ThroughTheMessages()
    {
        _w.OpenTrade();
        _w.OfferBothAndConfirmAna();

        _w.Send(2, new TradeConfirm(3));
        _w.Run();

        Assert.False(_w.Step.Trades.IsTrading(1));
        Assert.Equal([new InventoryEntry(0, Tonic, 2), new InventoryEntry(1, Sword, 1)], _w.InventoryOf(1));
        Assert.Equal([new InventoryEntry(0, Tonic, 3)], _w.InventoryOf(2));
        Assert.Equal(
            [new InventorySlotChanged(0, Tonic, 2), new InventorySlotChanged(1, Sword, 1)],
            _w.Sent<InventorySlotChanged>(1));
        Assert.Equal([new InventorySlotChanged(0, Tonic, 3)], _w.Sent<InventorySlotChanged>(2));
        Assert.Equal([new TradeClosed("Brann", TradeCloseReason.Completed)], _w.Sent<TradeClosed>(1));
        Assert.Equal([new TradeClosed("Ana", TradeCloseReason.Completed)], _w.Sent<TradeClosed>(2));
        Assert.Contains(
            "Troca concluída: Ana (personagem 1) deu [tonico-de-cicatriz x3]; Brann (personagem 2) deu [espada-de-desbravador x1].",
            _w.Log.ToString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void JointSave_CarriesTheSameCopyAsSaveSession_WithTheActionBar()
    {
        _w.OpenTrade();
        _w.OfferBothAndConfirmAna();

        _w.Send(2, new TradeConfirm(3));
        _w.Run();

        var group = Assert.Single(_w.Saver.SubmittedTogether);
        Assert.Equal(new long[] { 1, 2 }, group.Select(s => s.CharacterId));
        Assert.Equal([new ActionBarEntry(3, ActionBarSlotKind.Item, Tonic, true)], group[0].ActionBar);
        Assert.Equal(_w.InventoryOf(1), group[0].Inventory);
        Assert.Equal(_w.InventoryOf(2), group[1].Inventory);
        Assert.Equal(("a", 2, 2), (group[0].ZoneId, group[0].X, group[0].Y));

        // A cópia do grupo é a mesma que a desconexão tira logo depois.
        _w.Disconnect(1);
        _w.Run();
        Assert.Equal(group[0], _w.Saver.Submitted.Last());
    }

    private void AssertCancelledWithoutChange(TradeCloseReason reason, long? onlyPartner = null)
    {
        Assert.False(_w.Step.Trades.IsTrading(1));
        Assert.False(_w.Step.Trades.IsTrading(2));
        if (onlyPartner is { } partner)
        {
            Assert.Equal([new TradeClosed(partner == 1 ? "Brann" : "Ana", reason)], _w.Sent<TradeClosed>(partner));
        }
        else
        {
            Assert.Equal([new TradeClosed("Brann", reason)], _w.Sent<TradeClosed>(1));
            Assert.Equal([new TradeClosed("Ana", reason)], _w.Sent<TradeClosed>(2));
        }

        Assert.Empty(_w.Saver.SubmittedTogether);
        Assert.Empty(_w.Sent<InventorySlotChanged>(1));
        Assert.Empty(_w.Sent<InventorySlotChanged>(2));
    }

    [Fact]
    public void Distance_CancelsWithoutChangingTheInventories()
    {
        _w.OpenTrade();
        _w.OfferBothAndConfirmAna();

        // Brann anda para o leste até ficar a mais de 5 tiles de Ana (2, 2).
        _w.Send(2, new MoveIntent(Direction.East));
        for (var i = 0; i < 80 && _w.Step.Trades.IsTrading(1); i++)
        {
            _w.Run();
        }

        Assert.True(_w.A.TryGetEntity(2, out var brann));
        Assert.Equal(8, brann.X);
        AssertCancelledWithoutChange(TradeCloseReason.TooFar);
        Assert.Equal([new InventoryEntry(0, Tonic, 5)], _w.InventoryOf(1));
    }

    [Fact]
    public void Death_CancelsWithoutChangingTheInventories()
    {
        _w.OpenTrade();
        _w.OfferBothAndConfirmAna();
        Assert.True(_w.Step.Online.TryGet(2, out var brann));

        brann.Vitals.TakeDamage(brann.Vitals.MaxHp);
        _w.Run();

        AssertCancelledWithoutChange(TradeCloseReason.Died);
        Assert.Equal([new InventoryEntry(0, Sword, 1)], _w.InventoryOf(2));
    }

    [Fact]
    public void Combat_CancelsWithoutChangingTheInventories()
    {
        _w.OpenTrade();
        _w.OfferBothAndConfirmAna();

        _w.A.SetInCombat(1, true);
        _w.Run();

        AssertCancelledWithoutChange(TradeCloseReason.InCombat);
    }

    [Fact]
    public void ZoneChange_CancelsWithoutChangingTheInventories()
    {
        _w.OpenTrade(anaX: 14, brannX: 17);
        _w.OfferBothAndConfirmAna();

        _w.Send(2, new MoveIntent(Direction.East));
        for (var i = 0; i < 80 && !_w.B.HasSession(2); i++)
        {
            _w.Run();
        }

        Assert.True(_w.B.HasSession(2));
        AssertCancelledWithoutChange(TradeCloseReason.TooFar);
        Assert.Equal([new InventoryEntry(0, Sword, 1)], _w.InventoryOf(2));
    }

    [Fact]
    public void Disconnect_CancelsForThePartner_BeforeTheSaveOfWhoLeft()
    {
        _w.OpenTrade();
        _w.OfferBothAndConfirmAna();

        _w.Disconnect(1);
        _w.Run();

        AssertCancelledWithoutChange(TradeCloseReason.Disconnected, onlyPartner: 2);
        var saved = Assert.Single(_w.Saver.Submitted);
        Assert.Equal([new InventoryEntry(0, Tonic, 5)], saved.Inventory);
        Assert.Equal([new InventoryEntry(0, Sword, 1)], _w.InventoryOf(2));
    }

    [Fact]
    public void TradeCommandByName_InAnotherZone_IsTooFar()
    {
        _w.EnterGame(1, "Ana", 2);
        _w.EnterGame(3, "Carla", 5, zoneId: "b");
        _w.Sessions.Sends.Clear();

        _w.Send(1, new TradeRequest(0, "carla"));
        _w.Run();

        Assert.Equal([new TradeRejected(TradeRejectReason.TooFar)], _w.Sent<TradeRejected>(1));
        Assert.Empty(_w.Sent<TradeRequestReceived>(3));
    }

    [Fact]
    public void TradeCommands_FromASessionOutsideTheGame_AreIgnored()
    {
        _w.EnterGame(1, "Ana", 2);
        _w.LogInOnly(2, "Brann", 3);
        _w.Sessions.Sends.Clear();

        _w.Send(2, new TradeRequest(0, "Ana"));
        _w.Send(2, new TradeCancel());
        _w.Run();

        Assert.Empty(_w.Sent<TradeRequestReceived>(1));
        Assert.Empty(_w.Sent<TradeRejected>(2));
        Assert.Equal(0, _w.Step.Trades.PendingRequestCount);
    }
}

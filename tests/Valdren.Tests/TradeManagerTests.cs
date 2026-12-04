using System.Diagnostics.CodeAnalysis;
using Valdren.Server.Characters;
using Valdren.Server.Trades;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;
using Valdren.Shared.Trade;

namespace Valdren.Tests;

/// <summary>
/// Diretório falso da troca: jogadores mutáveis por sessão, com inventário
/// real, zona, tile, morte e combate.
/// </summary>
public sealed class FakeTradeDirectory : ITradeDirectory
{
    public Dictionary<long, FakeTrader> Players { get; } = new();

    public FakeTrader Add(long sessionId, string name, int x = 3, int y = 3, string zoneId = "zona-de-teste")
    {
        var trader = new FakeTrader
        {
            Name = name,
            EntityId = (int)sessionId * 10,
            CharacterId = sessionId * 100,
            Inventory = new Inventory(TestGameData.Real),
            ZoneId = zoneId,
            X = x,
            Y = y,
        };
        Players[sessionId] = trader;
        return trader;
    }

    public bool TryGetTrader(long sessionId, [NotNullWhen(true)] out TraderInfo? info)
    {
        if (Players.TryGetValue(sessionId, out var p))
        {
            info = new TraderInfo(p.Name, p.EntityId, p.CharacterId, p.Inventory, p.ZoneId, p.X, p.Y, p.IsDead, p.InCombat);
            return true;
        }

        info = null;
        return false;
    }

    public bool TryFindByEntity(long askingSessionId, int entityId, out long sessionId)
    {
        sessionId = 0;
        if (!Players.TryGetValue(askingSessionId, out var asking))
        {
            return false;
        }

        foreach (var (id, p) in Players)
        {
            if (p.EntityId == entityId && p.ZoneId == asking.ZoneId)
            {
                sessionId = id;
                return true;
            }
        }

        return false;
    }

    public bool TryFindByName(string name, out long sessionId)
    {
        foreach (var (id, p) in Players)
        {
            if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                sessionId = id;
                return true;
            }
        }

        sessionId = 0;
        return false;
    }

    public CharacterSnapshot? Snapshot(long sessionId) =>
        Players.TryGetValue(sessionId, out var p)
            ? new CharacterSnapshot(
                p.CharacterId, p.ZoneId, p.X, p.Y, 1, 0, 100, 10, DateTimeOffset.UnixEpoch, p.Inventory.ToEntries(), [])
            : null;
}

/// <summary>Um jogador do <see cref="FakeTradeDirectory"/>.</summary>
public sealed class FakeTrader
{
    public required string Name { get; set; }

    public int EntityId { get; set; }

    public long CharacterId { get; set; }

    public required Inventory Inventory { get; set; }

    public required string ZoneId { get; set; }

    public int X { get; set; }

    public int Y { get; set; }

    public bool IsDead { get; set; }

    public bool InCombat { get; set; }

    public void Give(string itemId, int quantity) => Assert.True(Inventory.TryAdd(itemId, quantity).Success);
}

/// <summary>O gerenciador de trocas, sem rede, com relógio, diretório e gravador falsos.</summary>
public class TradeManagerTests
{
    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();
    private readonly FakeTradeDirectory _directory = new();
    private readonly RecordingSnapshotSink _saver = new();
    private readonly StringWriter _log = new();
    private readonly TradeManager _trades;
    private readonly FakeTrader _ana;
    private readonly FakeTrader _brann;

    public TradeManagerTests()
    {
        _trades = new TradeManager(_clock, _sessions, _directory, TestGameData.Real, _saver, _log);
        _ana = _directory.Add(1, "Ana");
        _brann = _directory.Add(2, "Brann", x: 5, y: 3);
    }

    [Fact]
    public void IsBusy_WithPendingRequestOrOpenTrade()
    {
        Assert.False(_trades.IsBusy(1));
        Assert.False(_trades.IsBusy(2));

        // Pedido pendente: quem pediu e quem recebeu estão ocupados.
        Assert.True(_trades.Request(1, _brann.EntityId, null));
        Assert.True(_trades.IsBusy(1));
        Assert.True(_trades.IsBusy(2));
        Assert.False(_trades.IsBusy(3));

        // Troca aberta: os dois continuam ocupados.
        Assert.True(_trades.Respond(2, accept: true));
        Assert.True(_trades.IsBusy(1));
        Assert.True(_trades.IsBusy(2));

        Assert.True(_trades.Cancel(1));
        Assert.False(_trades.IsBusy(1));
        Assert.False(_trades.IsBusy(2));
    }

    /// <summary>Ana pede, Brann aceita; as mensagens são limpas.</summary>
    private void OpenAnaBrann()
    {
        Assert.True(_trades.Request(1, _brann.EntityId, null));
        Assert.True(_trades.Respond(2, accept: true));
        _sessions.Sends.Clear();
    }

    private void AssertOnlyRejected(long sessionId, TradeRejectReason reason)
    {
        Assert.Equal(new IServerMessage[] { new TradeRejected(reason) }, _sessions.SentTo(sessionId));
        Assert.All(_sessions.Sends, s => Assert.Equal(sessionId, s.SessionId));
    }

    [Fact]
    public void Request_ByEntity_IsPending_AndTheTargetIsAsked()
    {
        Assert.True(_trades.Request(1, _brann.EntityId, null));

        Assert.Equal(1, _trades.PendingRequestCount);
        Assert.Empty(_sessions.SentTo(1));
        Assert.Equal(new IServerMessage[] { new TradeRequestReceived(_ana.EntityId, "Ana", 30) }, _sessions.SentTo(2));
    }

    [Fact]
    public void Request_ByName_IgnoresCase()
    {
        Assert.True(_trades.Request(1, 0, "bRANN"));

        Assert.Equal(new IServerMessage[] { new TradeRequestReceived(_ana.EntityId, "Ana", 30) }, _sessions.SentTo(2));
    }

    [Fact]
    public void Request_FromOutsideTheGame_IsIgnored()
    {
        Assert.False(_trades.Request(99, _brann.EntityId, null));

        Assert.Empty(_sessions.Sends);
        Assert.Equal(0, _trades.PendingRequestCount);
    }

    [Fact]
    public void Request_TargetNotFound()
    {
        Assert.False(_trades.Request(1, 999, null));
        AssertOnlyRejected(1, TradeRejectReason.TargetNotFound);
        _sessions.Sends.Clear();

        Assert.False(_trades.Request(1, 0, "Ninguem"));
        AssertOnlyRejected(1, TradeRejectReason.TargetNotFound);
        _sessions.Sends.Clear();

        Assert.False(_trades.Request(1, 0, null));
        AssertOnlyRejected(1, TradeRejectReason.TargetNotFound);
    }

    [Fact]
    public void Request_ByEntityInAnotherZone_IsTargetNotFound()
    {
        _brann.ZoneId = "outra-zona";

        Assert.False(_trades.Request(1, _brann.EntityId, null));

        AssertOnlyRejected(1, TradeRejectReason.TargetNotFound);
    }

    [Fact]
    public void Request_RejectionsComeInOrder()
    {
        // Tudo errado ao mesmo tempo: cada correção revela a recusa seguinte.
        _ana.IsDead = true;
        _ana.InCombat = true;
        _brann.IsDead = true;
        _brann.InCombat = true;
        _brann.X = 20;
        var carla = _directory.Add(3, "Carla", x: 4, y: 4);
        var duda = _directory.Add(4, "Duda", x: 4, y: 5);

        Assert.False(_trades.Request(1, 0, "Ana"));
        AssertOnlyRejected(1, TradeRejectReason.CannotTradeSelf);

        void Expect(TradeRejectReason reason)
        {
            _sessions.Sends.Clear();
            Assert.False(_trades.Request(1, 0, "Brann"));
            AssertOnlyRejected(1, reason);
        }

        Expect(TradeRejectReason.Dead);
        _ana.IsDead = false;
        Expect(TradeRejectReason.InCombat);
        _ana.InCombat = false;

        // Ana com pedido recebido (de Carla).
        _sessions.Sends.Clear();
        Assert.True(_trades.Request(3, 0, "Ana"));
        Expect(TradeRejectReason.AlreadyTrading);
        Assert.False(_trades.Respond(1, accept: false));
        Assert.Equal(0, _trades.PendingRequestCount);

        Expect(TradeRejectReason.TooFar);
        _brann.X = 8;
        Expect(TradeRejectReason.TargetDead);
        _brann.IsDead = false;
        Expect(TradeRejectReason.TargetInCombat);
        _brann.InCombat = false;

        // Brann numa troca com Carla.
        _sessions.Sends.Clear();
        Assert.True(_trades.Request(3, 0, "Brann"));
        Assert.True(_trades.Respond(2, accept: true));
        Expect(TradeRejectReason.TargetBusy);
        Assert.True(_trades.Cancel(3));

        // Brann com pedido pendente (de Duda).
        _sessions.Sends.Clear();
        Assert.True(_trades.Request(4, 0, "Brann"));
        Expect(TradeRejectReason.TargetHasRequest);

        _ = carla;
        _ = duda;
    }

    [Fact]
    public void Request_RequesterWithOwnPendingRequest_IsAlreadyTrading()
    {
        _directory.Add(3, "Carla", x: 4, y: 4);
        Assert.True(_trades.Request(1, 0, "Brann"));
        _sessions.Sends.Clear();

        Assert.False(_trades.Request(1, 0, "Carla"));

        AssertOnlyRejected(1, TradeRejectReason.AlreadyTrading);
    }

    [Fact]
    public void Request_TooFar_IsChebyshevFiveTiles_AndSameZone()
    {
        _brann.X = _ana.X + 5;
        _brann.Y = _ana.Y + 5;
        Assert.True(_trades.Request(1, 0, "Brann"));
        Assert.False(_trades.Respond(2, accept: false));
        _sessions.Sends.Clear();

        _brann.X = _ana.X + 6;
        Assert.False(_trades.Request(1, 0, "Brann"));
        AssertOnlyRejected(1, TradeRejectReason.TooFar);
        _sessions.Sends.Clear();

        _brann.X = _ana.X;
        _brann.ZoneId = "outra-zona";
        Assert.False(_trades.Request(1, 0, "Brann"));
        AssertOnlyRejected(1, TradeRejectReason.TooFar);
    }

    [Fact]
    public void Respond_WithoutRequest_IsNoRequest()
    {
        Assert.False(_trades.Respond(2, accept: true));

        AssertOnlyRejected(2, TradeRejectReason.NoRequest);
    }

    [Fact]
    public void Respond_Decline_TellsTheRequester()
    {
        Assert.True(_trades.Request(1, 0, "Brann"));
        _sessions.Sends.Clear();

        Assert.False(_trades.Respond(2, accept: false));

        Assert.Equal(new IServerMessage[] { new TradeClosed("Brann", TradeCloseReason.Declined) }, _sessions.SentTo(1));
        Assert.Empty(_sessions.SentTo(2));
        Assert.Equal(0, _trades.PendingRequestCount);
    }

    [Fact]
    public void Respond_Accept_OpensTheTrade_WithRevisionOne()
    {
        Assert.True(_trades.Request(1, 0, "Brann"));
        _sessions.Sends.Clear();

        Assert.True(_trades.Respond(2, accept: true));

        Assert.Equal(
            new IServerMessage[] { new TradeOpened(_brann.EntityId, "Brann"), new TradeState(1, [], [], false, false) },
            _sessions.SentTo(1));
        Assert.Equal(
            new IServerMessage[] { new TradeOpened(_ana.EntityId, "Ana"), new TradeState(1, [], [], false, false) },
            _sessions.SentTo(2));
        Assert.True(_trades.IsTrading(1));
        Assert.True(_trades.IsTrading(2));
        Assert.Equal(1, _trades.OpenTradeCount);
        Assert.Equal(0, _trades.PendingRequestCount);
    }

    [Theory]
    [InlineData("dead", TradeCloseReason.Died)]
    [InlineData("far", TradeCloseReason.TooFar)]
    [InlineData("zone", TradeCloseReason.TooFar)]
    [InlineData("combat", TradeCloseReason.InCombat)]
    public void Respond_Accept_ChecksTheConditionsAgain(string change, TradeCloseReason reason)
    {
        Assert.True(_trades.Request(1, 0, "Brann"));
        _sessions.Sends.Clear();
        switch (change)
        {
            case "dead": _ana.IsDead = true; break;
            case "far": _ana.X = 30; break;
            case "zone": _ana.ZoneId = "outra-zona"; break;
            default: _brann.InCombat = true; break;
        }

        Assert.False(_trades.Respond(2, accept: true));

        Assert.Equal(new IServerMessage[] { new TradeClosed("Brann", reason) }, _sessions.SentTo(1));
        Assert.Equal(new IServerMessage[] { new TradeClosed("Ana", reason) }, _sessions.SentTo(2));
        Assert.False(_trades.IsTrading(1));
    }

    [Fact]
    public void Request_Expires_AfterThirtySeconds_ForBothSides()
    {
        Assert.True(_trades.Request(1, 0, "Brann"));
        _sessions.Sends.Clear();

        _clock.Advance(TimeSpan.FromSeconds(29.9));
        _trades.Check();
        Assert.Empty(_sessions.Sends);

        _clock.Advance(TimeSpan.FromSeconds(0.1));
        _trades.Check();

        Assert.Equal(new IServerMessage[] { new TradeClosed("Brann", TradeCloseReason.Expired) }, _sessions.SentTo(1));
        Assert.Equal(new IServerMessage[] { new TradeClosed("Ana", TradeCloseReason.Expired) }, _sessions.SentTo(2));
        Assert.Equal(0, _trades.PendingRequestCount);

        _sessions.Sends.Clear();
        Assert.False(_trades.Respond(2, accept: true));
        AssertOnlyRejected(2, TradeRejectReason.NoRequest);
    }

    [Fact]
    public void SetOffer_OutsideATrade_IsNotTrading()
    {
        Assert.False(_trades.SetOffer(1, []));

        AssertOnlyRejected(1, TradeRejectReason.NotTrading);
    }

    [Fact]
    public void SetOffer_RaisesTheRevision_AndSendsEachSideItsView()
    {
        _ana.Give("tonico-de-cicatriz", 5);
        OpenAnaBrann();

        Assert.True(_trades.SetOffer(1, [new("tonico-de-cicatriz", 2), new("tonico-de-cicatriz", 1)]));

        TradeOfferItem[] offer = [new("tonico-de-cicatriz", 3)];
        Assert.Equal(new IServerMessage[] { new TradeState(2, offer, [], false, false) }, _sessions.SentTo(1));
        Assert.Equal(new IServerMessage[] { new TradeState(2, [], offer, false, false) }, _sessions.SentTo(2));
        Assert.Equal(2, _trades.RevisionOf(1));

        // A mesma oferta de novo também sobe a revisão.
        _sessions.Sends.Clear();
        Assert.True(_trades.SetOffer(1, offer));
        Assert.Equal(new IServerMessage[] { new TradeState(3, offer, [], false, false) }, _sessions.SentTo(1));
    }

    [Theory]
    [InlineData("tonico-de-cicatriz", 0, TradeRejectReason.InvalidQuantity)]
    [InlineData("pedra-com-marca", 1, TradeRejectReason.ItemNotTradable)]
    [InlineData("nao-existe", 1, TradeRejectReason.ItemNotTradable)]
    [InlineData("tonico-de-cicatriz", 6, TradeRejectReason.NotEnough)]
    [InlineData("espada-de-desbravador", 1, TradeRejectReason.NotEnough)]
    public void SetOffer_Rejected_KeepsThePreviousOffer(string itemId, int quantity, TradeRejectReason reason)
    {
        _ana.Give("tonico-de-cicatriz", 5);
        _ana.Give("pedra-com-marca", 2);
        OpenAnaBrann();
        Assert.True(_trades.SetOffer(1, [new("tonico-de-cicatriz", 1)]));
        _sessions.Sends.Clear();

        Assert.False(_trades.SetOffer(1, [new(itemId, quantity)]));

        AssertOnlyRejected(1, reason);
        Assert.Equal(2, _trades.RevisionOf(1));
    }

    [Fact]
    public void SetOffer_EquippedItemDoesNotCount()
    {
        // A espada vestida não está no inventário: não entra na oferta.
        OpenAnaBrann();

        Assert.False(_trades.SetOffer(1, [new("espada-de-desbravador", 1)]));

        AssertOnlyRejected(1, TradeRejectReason.NotEnough);
    }

    [Fact]
    public void SetOffer_TooManyEntries_IsOfferTooLarge()
    {
        OpenAnaBrann();
        var items = TestGameData.Real.Items
            .Where(TradeRules.IsTradable)
            .Take(TradeRules.MaxOfferEntries + 1)
            .Select(i => new TradeOfferItem(i.Id, 1))
            .ToArray();

        Assert.False(_trades.SetOffer(1, items));

        AssertOnlyRejected(1, TradeRejectReason.OfferTooLarge);
    }

    [Fact]
    public void Confirm_OutsideATrade_IsNotTrading_AndWrongRevisionIsStale()
    {
        Assert.False(_trades.Confirm(1, 1));
        AssertOnlyRejected(1, TradeRejectReason.NotTrading);

        OpenAnaBrann();
        Assert.False(_trades.Confirm(1, 2));
        AssertOnlyRejected(1, TradeRejectReason.StaleRevision);
    }

    [Fact]
    public void Confirm_MarksOneSide_AndSendsTheStateToBoth()
    {
        OpenAnaBrann();

        Assert.True(_trades.Confirm(1, 1));

        Assert.Equal(new IServerMessage[] { new TradeState(1, [], [], true, false) }, _sessions.SentTo(1));
        Assert.Equal(new IServerMessage[] { new TradeState(1, [], [], false, true) }, _sessions.SentTo(2));
        Assert.True(_trades.IsTrading(1));
    }

    [Theory]
    [InlineData(1L)]
    [InlineData(2L)]
    public void AnyOfferChange_DropsBothConfirmations(long changer)
    {
        _ana.Give("tonico-de-cicatriz", 5);
        _brann.Give("infusao-de-vigilia", 5);
        OpenAnaBrann();
        Assert.True(_trades.Confirm(1, 1));
        Assert.True(_trades.SetOffer(2, [new("infusao-de-vigilia", 1)]));
        Assert.True(_trades.Confirm(1, 2));
        Assert.True(_trades.IsTrading(1));
        _sessions.Sends.Clear();

        var item = changer == 1 ? "tonico-de-cicatriz" : "infusao-de-vigilia";
        Assert.True(_trades.SetOffer(changer, [new(item, 2)]));

        var state = Assert.IsType<TradeState>(_sessions.SentTo(1).Single());
        Assert.Equal(3, state.Revision);
        Assert.False(state.MyConfirmed);
        Assert.False(state.PartnerConfirmed);

        // A confirmação velha não vale mais.
        Assert.False(_trades.Confirm(2, 2));
        Assert.True(_trades.IsTrading(1));
    }

    [Fact]
    public void BothConfirmed_ExecutesInTheSameCall_WithSlotsClosedLogAndJointSave()
    {
        _ana.Give("tonico-de-cicatriz", 5);
        _brann.Give("espada-de-desbravador", 1);
        OpenAnaBrann();
        Assert.True(_trades.SetOffer(1, [new("tonico-de-cicatriz", 3)]));
        Assert.True(_trades.SetOffer(2, [new("espada-de-desbravador", 1)]));
        Assert.True(_trades.Confirm(2, 3));
        _sessions.Sends.Clear();

        Assert.True(_trades.Confirm(1, 3));

        Assert.False(_trades.IsTrading(1));
        Assert.False(_trades.IsTrading(2));
        Assert.Equal(2, _ana.Inventory.CountOf("tonico-de-cicatriz"));
        Assert.Equal(1, _ana.Inventory.CountOf("espada-de-desbravador"));
        Assert.Equal(3, _brann.Inventory.CountOf("tonico-de-cicatriz"));
        Assert.Equal(0, _brann.Inventory.CountOf("espada-de-desbravador"));

        Assert.Equal(
            new IServerMessage[]
            {
                new TradeState(3, [new("tonico-de-cicatriz", 3)], [new("espada-de-desbravador", 1)], true, true),
                new InventorySlotChanged(0, "tonico-de-cicatriz", 2),
                new InventorySlotChanged(1, "espada-de-desbravador", 1),
                new TradeClosed("Brann", TradeCloseReason.Completed),
            },
            _sessions.SentTo(1));
        Assert.Equal(
            new IServerMessage[]
            {
                new TradeState(3, [new("espada-de-desbravador", 1)], [new("tonico-de-cicatriz", 3)], true, true),
                new InventorySlotChanged(0, "tonico-de-cicatriz", 3),
                new TradeClosed("Ana", TradeCloseReason.Completed),
            },
            _sessions.SentTo(2));

        var group = Assert.Single(_saver.SubmittedTogether);
        Assert.Equal(new[] { _ana.CharacterId, _brann.CharacterId }, group.Select(s => s.CharacterId));
        Assert.Equal(_ana.Inventory.ToEntries(), group[0].Inventory);
        Assert.Equal(_brann.Inventory.ToEntries(), group[1].Inventory);

        Assert.Equal(
            "Troca concluída: Ana (personagem 100) deu [tonico-de-cicatriz x3]; Brann (personagem 200) deu [espada-de-desbravador x1]."
                + Environment.NewLine,
            _log.ToString());
    }

    [Fact]
    public void Gift_OneSideEmpty_IsCompleted()
    {
        _ana.Give("tonico-de-cicatriz", 5);
        OpenAnaBrann();
        Assert.True(_trades.SetOffer(1, [new("tonico-de-cicatriz", 5)]));
        Assert.True(_trades.Confirm(1, 2));
        Assert.True(_trades.Confirm(2, 2));

        Assert.Equal(0, _ana.Inventory.CountOf("tonico-de-cicatriz"));
        Assert.Equal(5, _brann.Inventory.CountOf("tonico-de-cicatriz"));
        Assert.Single(_saver.SubmittedTogether);
        Assert.Contains("Brann (personagem 200) deu [].", _log.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void BothEmpty_CompletesWithLogButWithoutJointSave()
    {
        OpenAnaBrann();
        Assert.True(_trades.Confirm(1, 1));
        Assert.True(_trades.Confirm(2, 1));

        Assert.Equal(new TradeClosed("Brann", TradeCloseReason.Completed), _sessions.SentTo(1).Last());
        Assert.Empty(_saver.SubmittedTogether);
        Assert.Empty(_saver.Submitted);
        Assert.Equal(
            "Troca concluída: Ana (personagem 100) deu []; Brann (personagem 200) deu []." + Environment.NewLine,
            _log.ToString());
    }

    [Fact]
    public void QuestItem_IsRefused_AndNeverTraded()
    {
        _ana.Give("pedra-com-marca", 3);
        OpenAnaBrann();

        Assert.False(_trades.SetOffer(1, [new("pedra-com-marca", 3)]));

        AssertOnlyRejected(1, TradeRejectReason.ItemNotTradable);
        Assert.Equal(3, _ana.Inventory.CountOf("pedra-com-marca"));
    }

    [Fact]
    public void Execute_ChecksTheConditionsAgain()
    {
        _ana.Give("tonico-de-cicatriz", 5);
        OpenAnaBrann();
        Assert.True(_trades.SetOffer(1, [new("tonico-de-cicatriz", 5)]));
        Assert.True(_trades.Confirm(1, 2));
        _brann.InCombat = true;
        _sessions.Sends.Clear();

        Assert.True(_trades.Confirm(2, 2));

        Assert.Equal(new TradeClosed("Brann", TradeCloseReason.InCombat), _sessions.SentTo(1).Last());
        Assert.Equal(new TradeClosed("Ana", TradeCloseReason.InCombat), _sessions.SentTo(2).Last());
        Assert.Equal(5, _ana.Inventory.CountOf("tonico-de-cicatriz"));
        Assert.Empty(_saver.Submitted);
        Assert.Equal(string.Empty, _log.ToString());
    }

    [Fact]
    public void Execute_InventoryFull_ChangesNothing()
    {
        _ana.Give("espada-de-desbravador", 1);
        for (var i = 0; i < Inventory.SlotCount; i++)
        {
            _brann.Give("gibao-de-tharn", 1);
        }

        OpenAnaBrann();
        Assert.True(_trades.SetOffer(1, [new("espada-de-desbravador", 1)]));
        Assert.True(_trades.Confirm(1, 2));
        _sessions.Sends.Clear();

        Assert.True(_trades.Confirm(2, 2));

        Assert.Equal(new TradeClosed("Brann", TradeCloseReason.InventoryFull), _sessions.SentTo(1).Last());
        Assert.Equal(new TradeClosed("Ana", TradeCloseReason.InventoryFull), _sessions.SentTo(2).Last());
        Assert.Equal(1, _ana.Inventory.CountOf("espada-de-desbravador"));
        Assert.Equal(Inventory.SlotCount, _brann.Inventory.CountOf("gibao-de-tharn"));
        Assert.DoesNotContain(_sessions.Sends, s => s.Message is InventorySlotChanged);
        Assert.Empty(_saver.Submitted);
    }

    [Fact]
    public void Cancel_InATrade_TellsEachSideItsReason()
    {
        OpenAnaBrann();

        Assert.True(_trades.Cancel(2));

        Assert.Equal(new IServerMessage[] { new TradeClosed("Ana", TradeCloseReason.Cancelled) }, _sessions.SentTo(2));
        Assert.Equal(new IServerMessage[] { new TradeClosed("Brann", TradeCloseReason.PartnerCancelled) }, _sessions.SentTo(1));
        Assert.False(_trades.IsTrading(1));
        Assert.False(_trades.IsTrading(2));
    }

    [Fact]
    public void Cancel_OwnPendingRequest_DropsIt_AndWithoutAnything_IsNotTrading()
    {
        Assert.True(_trades.Request(1, 0, "Brann"));
        _sessions.Sends.Clear();

        Assert.True(_trades.Cancel(1));
        Assert.Equal(new IServerMessage[] { new TradeClosed("Brann", TradeCloseReason.Cancelled) }, _sessions.SentTo(1));
        Assert.Equal(new IServerMessage[] { new TradeClosed("Ana", TradeCloseReason.PartnerCancelled) }, _sessions.SentTo(2));
        Assert.Equal(0, _trades.PendingRequestCount);
        _sessions.Sends.Clear();

        Assert.False(_trades.Cancel(1));
        AssertOnlyRejected(1, TradeRejectReason.NotTrading);
    }

    [Theory]
    [InlineData("dead", TradeCloseReason.Died)]
    [InlineData("far", TradeCloseReason.TooFar)]
    [InlineData("zone", TradeCloseReason.TooFar)]
    [InlineData("combat", TradeCloseReason.InCombat)]
    public void Check_CancelsTheOpenTrade_WithTheReason(string change, TradeCloseReason reason)
    {
        _ana.Give("tonico-de-cicatriz", 5);
        OpenAnaBrann();
        Assert.True(_trades.SetOffer(1, [new("tonico-de-cicatriz", 5)]));
        _sessions.Sends.Clear();

        _trades.Check();
        Assert.Empty(_sessions.Sends);

        switch (change)
        {
            case "dead": _brann.IsDead = true; break;
            case "far": _brann.Y = 9; break;
            case "zone": _brann.ZoneId = "outra-zona"; break;
            default: _ana.InCombat = true; break;
        }

        _trades.Check();

        Assert.Equal(new IServerMessage[] { new TradeClosed("Brann", reason) }, _sessions.SentTo(1));
        Assert.Equal(new IServerMessage[] { new TradeClosed("Ana", reason) }, _sessions.SentTo(2));
        Assert.False(_trades.IsTrading(1));
        Assert.Equal(5, _ana.Inventory.CountOf("tonico-de-cicatriz"));
    }

    [Fact]
    public void Remove_ClosesTheTrade_ForThePartnerOnly()
    {
        OpenAnaBrann();

        _trades.Remove(1);

        Assert.Empty(_sessions.SentTo(1));
        Assert.Equal(new IServerMessage[] { new TradeClosed("Ana", TradeCloseReason.Disconnected) }, _sessions.SentTo(2));
        Assert.Equal(0, _trades.OpenTradeCount);
    }

    [Fact]
    public void Remove_DropsTheRequests_MadeAndReceived()
    {
        _directory.Add(3, "Carla", x: 4, y: 4);
        Assert.True(_trades.Request(1, 0, "Brann"));
        _sessions.Sends.Clear();

        _trades.Remove(1);
        Assert.Equal(new IServerMessage[] { new TradeClosed("Ana", TradeCloseReason.Disconnected) }, _sessions.SentTo(2));
        Assert.Equal(0, _trades.PendingRequestCount);
        _sessions.Sends.Clear();

        Assert.True(_trades.Request(3, 0, "Brann"));
        _sessions.Sends.Clear();
        _trades.Remove(2);
        Assert.Equal(new IServerMessage[] { new TradeClosed("Brann", TradeCloseReason.Disconnected) }, _sessions.SentTo(3));
        Assert.Equal(0, _trades.PendingRequestCount);
    }

    [Fact]
    public void CommandsFromOutsideTheGame_AreIgnored()
    {
        Assert.False(_trades.Respond(99, true));
        Assert.False(_trades.SetOffer(99, []));
        Assert.False(_trades.Confirm(99, 1));
        Assert.False(_trades.Cancel(99));

        Assert.Empty(_sessions.Sends);
    }

    [Fact]
    public void LogLine_ListsEachSideOffer()
    {
        var a = new TraderInfo("Ana", 1, 7, new Inventory(TestGameData.Real), "z", 0, 0, false, false);
        var b = new TraderInfo("Brann", 2, 9, new Inventory(TestGameData.Real), "z", 0, 0, false, false);

        Assert.Equal(
            "Troca concluída: Ana (personagem 7) deu [espada-de-desbravador x1, tonico-de-cicatriz x2]; Brann (personagem 9) deu [].",
            TradeManager.LogLine(a, [new("espada-de-desbravador", 1), new("tonico-de-cicatriz", 2)], b, []));
    }
}

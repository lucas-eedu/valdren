using System.Diagnostics.CodeAnalysis;
using Valdren.Server.Characters;
using Valdren.Server.Shops;
using Valdren.Server.Trades;
using Valdren.Shared.Messages;
using Valdren.Shared.Shops;

namespace Valdren.Tests;

/// <summary>
/// Diretório falso das lojas: os mesmos jogadores do <see cref="FakeTradeDirectory"/>,
/// as zonas seguras e as placas ligadas, em ordem.
/// </summary>
public sealed class FakeShopDirectory(FakeTradeDirectory players) : IShopDirectory
{
    public HashSet<string> SafeZones { get; } = ["zona-de-teste"];

    public List<(long SessionId, PlayerShopKind Kind, string Title)> Signs { get; } = [];

    public bool TryGetPlayer(long sessionId, [NotNullWhen(true)] out TraderInfo? info) =>
        players.TryGetTrader(sessionId, out info);

    public bool IsInSafeZone(long sessionId) =>
        players.Players.TryGetValue(sessionId, out var p) && SafeZones.Contains(p.ZoneId);

    public CharacterSnapshot? Snapshot(long sessionId) => players.Snapshot(sessionId);

    public void SetShopSign(long sessionId, PlayerShopKind kind, string title) => Signs.Add((sessionId, kind, title));
}

/// <summary>O gerenciador de lojas de jogador (#237), sem rede, com relógio, diretório e gravador falsos.</summary>
public class PlayerShopManagerTests
{
    private const string Tonic = "tonico-de-cicatriz";
    private const string Sword = "espada-de-desbravador";
    private const string Gold = "ouro";

    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();
    private readonly FakeTradeDirectory _players = new();
    private readonly FakeShopDirectory _directory;
    private readonly RecordingSnapshotSink _saver = new();
    private readonly StringWriter _log = new();
    private readonly TradeManager _trades;
    private readonly PlayerShopManager _shops;
    private readonly FakeTrader _ana;
    private readonly FakeTrader _brann;

    public PlayerShopManagerTests()
    {
        _directory = new FakeShopDirectory(_players);
        _trades = new TradeManager(_clock, _sessions, _players, TestGameData.Real, _saver, _log);
        _shops = new PlayerShopManager(_clock, _sessions, _directory, TestGameData.Real, _trades, _saver, _log);
        _ana = _players.Add(1, "Ana");
        _brann = _players.Add(2, "Brann", x: 5, y: 3);
    }

    private T[] Sent<T>(long sessionId) => _sessions.SentTo(sessionId).OfType<T>().ToArray();

    private void AssertOnlyRejected(long sessionId, ShopRejectReason reason)
    {
        Assert.Equal([new ShopRejected(reason)], _sessions.SentTo(sessionId));
        _sessions.Sends.Clear();
    }

    /// <summary>Ana abre a loja de venda: 5 tônicos a 10 e a espada a 500; mensagens limpas.</summary>
    private int OpenAnaSellShop()
    {
        _ana.Give(Tonic, 5);
        _ana.Give(Sword, 1);
        Assert.True(_shops.Open(1, PlayerShopKind.Sell, " Barato ", [new ShopListing(Tonic, 5, 10), new ShopListing(Sword, 1, 500)]));
        _sessions.Sends.Clear();
        _directory.Signs.Clear();
        return _shops.ShopIdOf(1);
    }

    [Fact]
    public void Open_SendsTheContentsToTheOwner_AndTurnsTheSignOn()
    {
        _ana.Give(Tonic, 5);

        Assert.True(_shops.Open(1, PlayerShopKind.Sell, "  Barato  ", [new ShopListing(Tonic, 5, 10)]));

        Assert.True(_shops.HasShop(1));
        Assert.Equal(1, _shops.OpenShopCount);
        var id = _shops.ShopIdOf(1);
        Assert.True(id > 0);
        Assert.Equal(
            [new ShopContents(_ana.EntityId, id, PlayerShopKind.Sell, "Barato", "Ana", [new ShopListing(Tonic, 5, 10)])],
            _sessions.SentTo(1));
        Assert.Equal([(1L, PlayerShopKind.Sell, "Barato")], _directory.Signs);

        // A abertura não reserva nada: o inventário fica como estava.
        Assert.Equal(5, _ana.Inventory.CountOf(Tonic));
    }

    [Fact]
    public void Open_EachOpeningGetsANewId()
    {
        var first = OpenAnaSellShop();
        Assert.True(_shops.Close(1));

        Assert.True(_shops.Open(1, PlayerShopKind.Sell, "De novo", [new ShopListing(Tonic, 1, 10)]));

        Assert.NotEqual(first, _shops.ShopIdOf(1));
    }

    [Fact]
    public void Open_RejectsInTheOrderOfTheCriteria()
    {
        ShopListing[] listings = [new ShopListing(Tonic, 5, 10)];

        // 1. Tipo inválido vence tudo (morto, fora da zona segura, em combate).
        _ana.IsDead = true;
        _ana.InCombat = true;
        _ana.ZoneId = "campo";
        Assert.False(_shops.Open(1, PlayerShopKind.Unknown, "x", listings));
        AssertOnlyRejected(1, ShopRejectReason.InvalidKind);
        Assert.False(_shops.Open(1, (PlayerShopKind)7, "x", listings));
        AssertOnlyRejected(1, ShopRejectReason.InvalidKind);

        // 2. Morto.
        Assert.False(_shops.Open(1, PlayerShopKind.Sell, "x", listings));
        AssertOnlyRejected(1, ShopRejectReason.Dead);
        _ana.IsDead = false;

        // 3. Fora da zona segura.
        Assert.False(_shops.Open(1, PlayerShopKind.Sell, "x", listings));
        AssertOnlyRejected(1, ShopRejectReason.NotInSafeZone);
        _ana.ZoneId = "zona-de-teste";

        // 4. Em combate.
        Assert.False(_shops.Open(1, PlayerShopKind.Sell, "x", listings));
        AssertOnlyRejected(1, ShopRejectReason.InCombat);
        _ana.InCombat = false;

        // 6. Ocupado com troca (pedido feito).
        Assert.True(_trades.Request(1, _brann.EntityId, null));
        _sessions.Sends.Clear();
        Assert.False(_shops.Open(1, PlayerShopKind.Sell, "", []));
        AssertOnlyRejected(1, ShopRejectReason.Busy);
        Assert.True(_trades.Cancel(1));
        _sessions.Sends.Clear();

        // 7. Título inválido antes das entradas.
        Assert.False(_shops.Open(1, PlayerShopKind.Sell, "   ", []));
        AssertOnlyRejected(1, ShopRejectReason.InvalidTitle);
        Assert.False(_shops.Open(1, PlayerShopKind.Sell, new string('a', 25), []));
        AssertOnlyRejected(1, ShopRejectReason.InvalidTitle);

        // 8 a 15: as das entradas (ver ShopRulesTests).
        Assert.False(_shops.Open(1, PlayerShopKind.Sell, "x", []));
        AssertOnlyRejected(1, ShopRejectReason.NoListings);
        Assert.False(_shops.Open(1, PlayerShopKind.Sell, "x", listings));
        AssertOnlyRejected(1, ShopRejectReason.NotEnough);
        Assert.False(_shops.Open(1, PlayerShopKind.Buy, "x", listings));
        AssertOnlyRejected(1, ShopRejectReason.NotEnoughGold);

        // 5. Já aberta vence a troca e o título.
        _ana.Give(Tonic, 5);
        Assert.True(_shops.Open(1, PlayerShopKind.Sell, "x", listings));
        _sessions.Sends.Clear();
        Assert.False(_shops.Open(1, PlayerShopKind.Sell, "", []));
        AssertOnlyRejected(1, ShopRejectReason.AlreadyOpen);

        Assert.Equal(1, _shops.OpenShopCount);
        Assert.Equal(5, _ana.Inventory.CountOf(Tonic));
    }

    [Fact]
    public void Open_BusyAlsoWithAReceivedRequestOrAnOpenTrade()
    {
        _ana.Give(Tonic, 1);
        ShopListing[] listings = [new ShopListing(Tonic, 1, 10)];

        Assert.True(_trades.Request(2, _ana.EntityId, null));
        _sessions.Sends.Clear();
        Assert.False(_shops.Open(1, PlayerShopKind.Sell, "x", listings));
        AssertOnlyRejected(1, ShopRejectReason.Busy);

        Assert.True(_trades.Respond(1, accept: true));
        _sessions.Sends.Clear();
        Assert.False(_shops.Open(1, PlayerShopKind.Sell, "x", listings));
        AssertOnlyRejected(1, ShopRejectReason.Busy);
    }

    [Fact]
    public void Commands_FromOutsideTheGame_AreIgnored()
    {
        Assert.False(_shops.Open(9, PlayerShopKind.Sell, "x", [new ShopListing(Tonic, 1, 1)]));
        Assert.False(_shops.View(9, _ana.EntityId));
        Assert.False(_shops.Deal(9, _ana.EntityId, 1, 0, 1, 1));
        Assert.False(_shops.Close(9));

        Assert.Empty(_sessions.Sends);
    }

    [Fact]
    public void View_SendsTheContents_OrRejects()
    {
        var id = OpenAnaSellShop();

        // Brann vê.
        Assert.True(_shops.View(2, _ana.EntityId));
        Assert.Equal(
            [new ShopContents(_ana.EntityId, id, PlayerShopKind.Sell, "Barato", "Ana", [new ShopListing(Tonic, 5, 10), new ShopListing(Sword, 1, 500)])],
            _sessions.SentTo(2));
        _sessions.Sends.Clear();

        // A própria: o dono recebe o próprio conteúdo.
        Assert.True(_shops.View(1, _ana.EntityId));
        Assert.Single(Sent<ShopContents>(1));
        _sessions.Sends.Clear();

        // Sem loja.
        Assert.False(_shops.View(1, _brann.EntityId));
        AssertOnlyRejected(1, ShopRejectReason.ShopNotFound);

        // Longe (6 tiles) e em outra zona.
        _brann.X = 9;
        Assert.False(_shops.View(2, _ana.EntityId));
        AssertOnlyRejected(2, ShopRejectReason.TooFar);
        _brann.X = 5;
        _brann.ZoneId = "outra";
        Assert.False(_shops.View(2, _ana.EntityId));
        AssertOnlyRejected(2, ShopRejectReason.TooFar);
    }

    [Fact]
    public void Deal_Sell_FullSequence()
    {
        var id = OpenAnaSellShop();
        _brann.Give(Gold, 150);

        Assert.True(_shops.Deal(2, _ana.EntityId, id, 0, 2, 10));

        // Inventários.
        Assert.Equal(3, _ana.Inventory.CountOf(Tonic));
        Assert.Equal(20, _ana.Inventory.CountOf(Gold));
        Assert.Equal(2, _brann.Inventory.CountOf(Tonic));
        Assert.Equal(130, _brann.Inventory.CountOf(Gold));

        // Brann: espaços, negócio e conteúdo, nesta ordem.
        var toBrann = _sessions.SentTo(2);
        Assert.Equal(
            [
                new InventorySlotChanged(0, Gold, 130),
                new InventorySlotChanged(1, Tonic, 2),
                new ShopDealCompleted(_ana.EntityId, Tonic, 2, 20, 0, "Ana", false),
                new ShopContents(_ana.EntityId, id, PlayerShopKind.Sell, "Barato", "Ana", [new ShopListing(Tonic, 3, 10), new ShopListing(Sword, 1, 500)]),
            ],
            toBrann);

        // Ana: espaços, negócio e conteúdo.
        var toAna = _sessions.SentTo(1);
        Assert.Equal(
            [
                new InventorySlotChanged(0, Tonic, 3),
                new InventorySlotChanged(2, Gold, 20),
                new ShopDealCompleted(_ana.EntityId, Tonic, 2, 20, 0, "Brann", true),
                new ShopContents(_ana.EntityId, id, PlayerShopKind.Sell, "Barato", "Ana", [new ShopListing(Tonic, 3, 10), new ShopListing(Sword, 1, 500)]),
            ],
            toAna);

        // Log e gravação conjunta.
        Assert.Equal(
            "Negócio na loja de Ana (personagem 100): Ana (personagem 100) vendeu tonico-de-cicatriz x2 a Brann (personagem 200) por 20 de ouro (taxa 0)."
            + Environment.NewLine,
            _log.ToString());
        var group = Assert.Single(_saver.SubmittedTogether);
        Assert.Equal(new long[] { 100, 200 }, group.Select(s => s.CharacterId));
        Assert.Equal(_ana.Inventory.ToEntries(), group[0].Inventory);
        Assert.Equal(_brann.Inventory.ToEntries(), group[1].Inventory);
        Assert.True(_shops.HasShop(1));
    }

    [Fact]
    public void Deal_Buy_CustomerSells_AndPaysTheTax()
    {
        _ana.Give(Gold, 1000);
        Assert.True(_shops.Open(1, PlayerShopKind.Buy, "Compro", [new ShopListing(Tonic, 10, 50)]));
        var id = _shops.ShopIdOf(1);
        _brann.Give(Tonic, 4);
        _sessions.Sends.Clear();

        Assert.True(_shops.Deal(2, _ana.EntityId, id, 0, 4, 50));

        Assert.Equal(800, _ana.Inventory.CountOf(Gold));
        Assert.Equal(4, _ana.Inventory.CountOf(Tonic));
        Assert.Equal(196, _brann.Inventory.CountOf(Gold));
        Assert.Equal(0, _brann.Inventory.CountOf(Tonic));
        Assert.Equal([new ShopDealCompleted(_ana.EntityId, Tonic, 4, 200, 4, "Ana", false)], Sent<ShopDealCompleted>(2));
        Assert.Contains(
            "Negócio na loja de Ana (personagem 100): Brann (personagem 200) vendeu tonico-de-cicatriz x4 a Ana (personagem 100) por 200 de ouro (taxa 4).",
            _log.ToString(),
            StringComparison.Ordinal);
        Assert.Equal([new ShopListing(Tonic, 6, 50)], Sent<ShopContents>(1).Single().Listings);
    }

    [Fact]
    public void Deal_RejectsInTheOrderOfTheCriteria()
    {
        var id = OpenAnaSellShop();
        _brann.Give(Gold, 150);

        // 1. Quantidade inválida vence tudo.
        Assert.False(_shops.Deal(2, 999, 999, 9, 0, 1));
        AssertOnlyRejected(2, ShopRejectReason.InvalidQuantity);

        // 2. Sem loja.
        Assert.False(_shops.Deal(2, _brann.EntityId, id, 0, 1, 10));
        AssertOnlyRejected(2, ShopRejectReason.ShopNotFound);

        // 3. Loja mudou: id, índice ou preço; vem o conteúdo atual.
        foreach (var (shopId, index, price) in new[] { (id + 1, 0, 10), (id, 2, 10), (id, -1, 10), (id, 0, 11) })
        {
            Assert.False(_shops.Deal(2, _ana.EntityId, shopId, index, 1, price));
            var sent = _sessions.SentTo(2);
            Assert.Equal(new ShopRejected(ShopRejectReason.ShopChanged), sent[0]);
            Assert.IsType<ShopContents>(sent[1]);
            Assert.Equal(2, sent.Length);
            _sessions.Sends.Clear();
        }

        // 4. A própria loja.
        Assert.False(_shops.Deal(1, _ana.EntityId, id, 0, 1, 10));
        AssertOnlyRejected(1, ShopRejectReason.OwnShop);

        // 5. Morto, depois em combate.
        _brann.IsDead = true;
        _brann.InCombat = true;
        _brann.X = 20;
        Assert.False(_shops.Deal(2, _ana.EntityId, id, 0, 9, 10));
        AssertOnlyRejected(2, ShopRejectReason.Dead);
        _brann.IsDead = false;
        Assert.False(_shops.Deal(2, _ana.EntityId, id, 0, 9, 10));
        AssertOnlyRejected(2, ShopRejectReason.InCombat);
        _brann.InCombat = false;

        // 6. Longe.
        Assert.False(_shops.Deal(2, _ana.EntityId, id, 0, 9, 10));
        AssertOnlyRejected(2, ShopRejectReason.TooFar);
        _brann.X = 5;

        // 7. Mais que o resto; vem o conteúdo atual.
        Assert.False(_shops.Deal(2, _ana.EntityId, id, 0, 6, 10));
        var soldOut = _sessions.SentTo(2);
        Assert.Equal(new ShopRejected(ShopRejectReason.SoldOut), soldOut[0]);
        Assert.IsType<ShopContents>(soldOut[1]);
        _sessions.Sends.Clear();

        // Nada mudou.
        Assert.Equal(5, _ana.Inventory.CountOf(Tonic));
        Assert.Equal(150, _brann.Inventory.CountOf(Gold));
        Assert.Empty(_saver.SubmittedTogether);
        Assert.Empty(_log.ToString());
    }

    [Fact]
    public void Deal_ExchangeFailures_ChangeNothing()
    {
        var id = OpenAnaSellShop();

        // Sem ouro.
        Assert.False(_shops.Deal(2, _ana.EntityId, id, 0, 1, 10));
        AssertOnlyRejected(2, ShopRejectReason.NotEnoughGold);

        // O dono tirou os tônicos depois de abrir.
        _brann.Give(Gold, 100);
        Assert.True(_ana.Inventory.TryRemove(Tonic, 5).Success);
        Assert.False(_shops.Deal(2, _ana.EntityId, id, 0, 1, 10));
        AssertOnlyRejected(2, ShopRejectReason.OwnerUnavailable);

        Assert.Equal(100, _brann.Inventory.CountOf(Gold));
        Assert.Empty(_saver.SubmittedTogether);
        Assert.True(_shops.HasShop(1));
    }

    [Fact]
    public void Deal_EverythingSold_ClosesTheShopAsCompleted()
    {
        var id = OpenAnaSellShop();
        _brann.Give(Gold, 1000);

        Assert.True(_shops.Deal(2, _ana.EntityId, id, 0, 5, 10));
        Assert.True(_shops.HasShop(1));
        Assert.Equal(
            [new ShopListing(Tonic, 0, 10), new ShopListing(Sword, 1, 500)],
            Sent<ShopContents>(2).Last().Listings);

        Assert.True(_shops.Deal(2, _ana.EntityId, id, 1, 1, 500));

        Assert.False(_shops.HasShop(1));
        Assert.Equal([new ShopClosed(ShopCloseReason.Completed)], Sent<ShopClosed>(1));
        Assert.Equal([(1L, PlayerShopKind.Unknown, string.Empty)], _directory.Signs);
        Assert.Equal(2, _saver.SubmittedTogether.Count);
    }

    [Fact]
    public void Close_ByTheOwner_AndWithoutShop()
    {
        Assert.False(_shops.Close(1));
        AssertOnlyRejected(1, ShopRejectReason.ShopNotFound);

        OpenAnaSellShop();
        Assert.True(_shops.Close(1));

        Assert.False(_shops.HasShop(1));
        Assert.Equal([new ShopClosed(ShopCloseReason.Closed)], _sessions.SentTo(1));
        Assert.Equal([(1L, PlayerShopKind.Unknown, string.Empty)], _directory.Signs);
        Assert.Equal(5, _ana.Inventory.CountOf(Tonic));
    }

    [Fact]
    public void OwnerMoved_ClosesAsMoved()
    {
        Assert.False(_shops.OwnerMoved(1));
        OpenAnaSellShop();

        Assert.True(_shops.OwnerMoved(1));

        Assert.Equal([new ShopClosed(ShopCloseReason.Moved)], _sessions.SentTo(1));
        Assert.Equal([(1L, PlayerShopKind.Unknown, string.Empty)], _directory.Signs);
    }

    [Fact]
    public void Remove_ClosesWithoutMessageToTheOwner()
    {
        OpenAnaSellShop();

        _shops.Remove(1);

        Assert.False(_shops.HasShop(1));
        Assert.Empty(_sessions.SentTo(1));
        Assert.Equal([(1L, PlayerShopKind.Unknown, string.Empty)], _directory.Signs);
    }

    [Fact]
    public void Check_ClosesForDeathAndForAnotherZone()
    {
        OpenAnaSellShop();
        _brann.Give(Tonic, 1);
        Assert.True(_shops.Open(2, PlayerShopKind.Sell, "Brann", [new ShopListing(Tonic, 1, 1)]));
        _sessions.Sends.Clear();

        _shops.Check();
        Assert.Equal(2, _shops.OpenShopCount);

        _ana.IsDead = true;
        _brann.ZoneId = "outra";
        _shops.Check();

        Assert.Equal(0, _shops.OpenShopCount);
        Assert.Equal([new ShopClosed(ShopCloseReason.Died)], _sessions.SentTo(1));
        Assert.Equal([new ShopClosed(ShopCloseReason.Moved)], _sessions.SentTo(2));
    }

    [Fact]
    public void LogLine_HasTheFixedFormat()
    {
        var owner = new TraderInfo("Ana", 10, 100, _ana.Inventory, "z", 0, 0, false, false);
        var other = new TraderInfo("Brann", 20, 200, _brann.Inventory, "z", 0, 0, false, false);

        Assert.Equal(
            "Negócio na loja de Ana (personagem 100): Brann (personagem 200) vendeu ouro x3 a Ana (personagem 100) por 30 de ouro (taxa 0).",
            PlayerShopManager.LogLine(owner, other, owner, "ouro", 3, 30, 0));
    }
}

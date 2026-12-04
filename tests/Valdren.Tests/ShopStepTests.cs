using Valdren.Server;
using Valdren.Server.Network;
using Valdren.Server.World;
using Valdren.Shared;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;
using Valdren.Shared.Shops;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Lojas de jogador no passo do ciclo (#237), sem rede nem banco: fila,
/// handshake e zonas reais, rede e gravador que só registram. A zona
/// <c>vila</c> (20×5, segura) tem uma saída na coluna 19 para <c>campo</c>
/// (10×5, não segura).
/// </summary>
public class ShopStepTests
{
    private const string Tonic = "tonico-de-cicatriz";
    private const string Sword = "espada-de-desbravador";
    private const string Gold = "ouro";
    private const int Tick = 50;

    private readonly CommandQueue _commands = new();
    private readonly FakeAccountAuthenticator _accounts;
    private readonly FakeCharacterRequests _characters;
    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();
    private readonly RecordingSnapshotSink _saver = new();
    private readonly StringWriter _log = new();
    private readonly Zone _vila;
    private readonly Zone _campo;
    private readonly GameStep _step;

    public ShopStepTests()
    {
        var ids = new EntityIdAllocator();
        _accounts = new FakeAccountAuthenticator(_commands);
        _characters = new FakeCharacterRequests(_commands);
        var gate = new HandshakeGate(_clock, _sessions, _accounts, _characters);
        _vila = new Zone(
            "vila", Open(20, 5), 2, 2, _clock, _sessions, ids: ids, exits: [new ZoneExit(19, 0, 1, 5, "campo", 1, 2)], isSafe: true);
        _campo = new Zone(
            "campo", Open(10, 5), 5, 2, _clock, _sessions, ids: ids, exits: [new ZoneExit(9, 0, 1, 5, "vila", 2, 2)]);
        _step = new GameStep(
            _commands, gate, new GameWorld([_vila, _campo], "vila", TextWriter.Null), _saver, _clock, TestGameData.Real,
            _sessions, utcNow: () => new DateTimeOffset(2026, 12, 4, 12, 0, 0, TimeSpan.Zero), log: _log);
    }

    private static ZoneGrid Open(int width, int height) =>
        ZoneGrid.FromRows(Enumerable.Repeat(new string('.', width), height).ToArray());

    private void Send(long id, IMessage message) => Assert.True(_commands.TryWrite(IncomingCommand.Received(id, message)));

    private void Disconnect(long id) => Assert.True(_commands.TryWrite(IncomingCommand.Disconnected(id, "saiu")));

    private void Run()
    {
        _clock.Advance(TimeSpan.FromMilliseconds(Tick));
        _step.Run();
    }

    private void EnterGame(long id, string name, int x, string zoneId = "vila", params InventoryEntry[] inventory)
    {
        _characters.Seed(_accounts.IdOf(name), name, zoneId, x, 2, inventory: inventory);
        Assert.True(_commands.TryWrite(IncomingCommand.Connected(id)));
        Send(id, new ClientHello(Protocol.Version));
        Send(id, new LoginRequest(name, FakeAccountAuthenticator.GoodPassword));
        Run();
        Send(id, new EnterWorldRequest(name));
        Run();
    }

    private void LogInOnly(long id, string name)
    {
        _characters.Seed(_accounts.IdOf(name), name, "vila", 9, 2);
        Assert.True(_commands.TryWrite(IncomingCommand.Connected(id)));
        Send(id, new ClientHello(Protocol.Version));
        Send(id, new LoginRequest(name, FakeAccountAuthenticator.GoodPassword));
        Run();
    }

    private int EntityOf(long sessionId, Zone zone)
    {
        Assert.True(zone.TryGetEntity(sessionId, out var info));
        return info.EntityId;
    }

    private T[] Sent<T>(long id) => _sessions.SentTo(id).OfType<T>().ToArray();

    private InventoryEntry[] InventoryOf(long sessionId)
    {
        Assert.True(_step.Online.TryGet(sessionId, out var character));
        return character.Inventory.ToEntries();
    }

    /// <summary>
    /// Ana (1) em (2, 2) com 5 tônicos e a espada, Brann (2) em (3, 2) com 150 de
    /// ouro; Ana abre a loja de venda (tônicos a 10, espada a 500); mensagens e cópias limpas.
    /// </summary>
    private int OpenAnaSellShop()
    {
        EnterGame(1, "Ana", 2, inventory: [new InventoryEntry(0, Tonic, 5), new InventoryEntry(1, Sword, 1)]);
        EnterGame(2, "Brann", 3, inventory: [new InventoryEntry(0, Gold, 150)]);
        Send(1, new ShopOpen(PlayerShopKind.Sell, "Barato", [new ShopListing(Tonic, 5, 10), new ShopListing(Sword, 1, 500)]));
        Run();
        Assert.True(_step.Shops.HasShop(1));
        var id = _step.Shops.ShopIdOf(1);
        _sessions.Sends.Clear();
        _saver.Submitted.Clear();
        return id;
    }

    [Fact]
    public void OpenViewBuyAndClose_ThroughTheMessages()
    {
        EnterGame(1, "Ana", 2, inventory: [new InventoryEntry(0, Tonic, 5), new InventoryEntry(1, Sword, 1)]);
        EnterGame(2, "Brann", 3, inventory: [new InventoryEntry(0, Gold, 150)]);
        _sessions.Sends.Clear();
        var ana = EntityOf(1, _vila);

        Send(1, new ShopOpen(PlayerShopKind.Sell, "Barato", [new ShopListing(Tonic, 5, 10), new ShopListing(Sword, 1, 500)]));
        Run();

        var id = _step.Shops.ShopIdOf(1);
        var contents = new ShopContents(
            ana, id, PlayerShopKind.Sell, "Barato", "Ana", [new ShopListing(Tonic, 5, 10), new ShopListing(Sword, 1, 500)]);
        Assert.Equal([contents], Sent<ShopContents>(1));
        Assert.Equal([new ShopSign(ana, PlayerShopKind.Sell, "Barato")], Sent<ShopSign>(1));
        Assert.Equal([new ShopSign(ana, PlayerShopKind.Sell, "Barato")], Sent<ShopSign>(2));
        _sessions.Sends.Clear();

        Send(2, new ShopView(ana));
        Run();
        Assert.Equal([contents], Sent<ShopContents>(2));
        _sessions.Sends.Clear();

        Send(2, new ShopDeal(ana, id, 0, 2, 10));
        Run();

        Assert.Equal([new InventoryEntry(0, Tonic, 3), new InventoryEntry(1, Sword, 1), new InventoryEntry(2, Gold, 20)], InventoryOf(1));
        Assert.Equal([new InventoryEntry(0, Gold, 130), new InventoryEntry(1, Tonic, 2)], InventoryOf(2));
        Assert.Equal(
            [new InventorySlotChanged(0, Tonic, 3), new InventorySlotChanged(2, Gold, 20)],
            Sent<InventorySlotChanged>(1));
        Assert.Equal(
            [new InventorySlotChanged(0, Gold, 130), new InventorySlotChanged(1, Tonic, 2)],
            Sent<InventorySlotChanged>(2));
        Assert.Equal([new ShopDealCompleted(ana, Tonic, 2, 20, 0, "Brann", true)], Sent<ShopDealCompleted>(1));
        Assert.Equal([new ShopDealCompleted(ana, Tonic, 2, 20, 0, "Ana", false)], Sent<ShopDealCompleted>(2));
        Assert.Contains("Negócio na loja de Ana", _log.ToString(), StringComparison.Ordinal);
        var group = Assert.Single(_saver.SubmittedTogether);
        Assert.Equal(InventoryOf(1), group[0].Inventory);
        Assert.Equal(InventoryOf(2), group[1].Inventory);
        _sessions.Sends.Clear();

        Send(1, new ShopClose());
        Run();

        Assert.False(_step.Shops.HasShop(1));
        Assert.Equal([new ShopClosed(ShopCloseReason.Closed)], Sent<ShopClosed>(1));
        Assert.Equal([new ShopSign(ana, PlayerShopKind.Unknown, string.Empty)], Sent<ShopSign>(2));
    }

    [Fact]
    public void BuyShop_CustomerSellsTheItem()
    {
        EnterGame(1, "Ana", 2, inventory: [new InventoryEntry(0, Gold, 500)]);
        EnterGame(2, "Brann", 3, inventory: [new InventoryEntry(0, Sword, 1)]);
        Send(1, new ShopOpen(PlayerShopKind.Buy, "Compro espada", [new ShopListing(Sword, 1, 300)]));
        Run();
        var id = _step.Shops.ShopIdOf(1);
        _sessions.Sends.Clear();

        Send(2, new ShopDeal(EntityOf(1, _vila), id, 0, 1, 300));
        Run();

        Assert.Equal([new InventoryEntry(0, Gold, 200), new InventoryEntry(1, Sword, 1)], InventoryOf(1));
        Assert.Equal([new InventoryEntry(0, Gold, 294)], InventoryOf(2));

        // Tudo comprado: a loja fecha.
        Assert.False(_step.Shops.HasShop(1));
        Assert.Equal([new ShopClosed(ShopCloseReason.Completed)], Sent<ShopClosed>(1));
    }

    [Fact]
    public void Moving_ClosesTheShop_AndTheMoveStillHappens()
    {
        OpenAnaSellShop();

        Send(1, new MoveIntent(Direction.West));
        Run();

        Assert.False(_step.Shops.HasShop(1));
        Assert.Equal([new ShopClosed(ShopCloseReason.Moved)], Sent<ShopClosed>(1));
        for (var i = 0; i < 10; i++)
        {
            Run();
        }

        Assert.True(_vila.TryGetEntity(1, out var ana));
        Assert.True(ana.X < 2);
    }

    [Fact]
    public void StopIntent_DoesNotCloseTheShop()
    {
        OpenAnaSellShop();

        Send(1, new MoveIntent(Direction.None));
        Run();

        Assert.True(_step.Shops.HasShop(1));
    }

    [Fact]
    public void OwnerDisconnect_TurnsTheSignOffForTheCustomer()
    {
        OpenAnaSellShop();
        var ana = EntityOf(1, _vila);

        Disconnect(1);
        Run();

        Assert.False(_step.Shops.HasShop(1));
        Assert.Contains(new ShopSign(ana, PlayerShopKind.Unknown, string.Empty), Sent<ShopSign>(2));
        Assert.Empty(Sent<ShopClosed>(1));
    }

    [Fact]
    public void Open_OutsideTheSafeZone_IsRejected()
    {
        EnterGame(3, "Carla", 5, "campo", [new InventoryEntry(0, Tonic, 5)]);
        _sessions.Sends.Clear();

        Send(3, new ShopOpen(PlayerShopKind.Sell, "Barato", [new ShopListing(Tonic, 5, 10)]));
        Run();

        Assert.Equal([new ShopRejected(ShopRejectReason.NotInSafeZone)], Sent<ShopRejected>(3));
        Assert.False(_step.Shops.HasShop(3));
    }

    [Fact]
    public void Open_WhileTrading_IsBusy()
    {
        EnterGame(1, "Ana", 2, inventory: [new InventoryEntry(0, Tonic, 5)]);
        EnterGame(2, "Brann", 3);
        Send(1, new TradeRequest(EntityOf(2, _vila), null));
        Run();
        Send(2, new TradeRequestResponse(true));
        Run();
        Assert.True(_step.Trades.IsTrading(1));
        _sessions.Sends.Clear();

        Send(1, new ShopOpen(PlayerShopKind.Sell, "Barato", [new ShopListing(Tonic, 5, 10)]));
        Run();

        Assert.Equal([new ShopRejected(ShopRejectReason.Busy)], Sent<ShopRejected>(1));
        Assert.False(_step.Shops.HasShop(1));
    }

    [Fact]
    public void OwnerWithoutTheItemAnymore_DealFails_AndNothingChanges()
    {
        var id = OpenAnaSellShop();
        Assert.True(_step.Online.TryGet(1, out var owner));
        Assert.True(owner.Inventory.TryRemove(Tonic, 4).Success);
        var anaBefore = InventoryOf(1);
        var brannBefore = InventoryOf(2);

        Send(2, new ShopDeal(EntityOf(1, _vila), id, 0, 2, 10));
        Run();

        Assert.Equal([new ShopRejected(ShopRejectReason.OwnerUnavailable)], Sent<ShopRejected>(2));
        Assert.Equal(anaBefore, InventoryOf(1));
        Assert.Equal(brannBefore, InventoryOf(2));
        Assert.Empty(_saver.SubmittedTogether);
    }

    [Fact]
    public void TwoCustomersForTheLastUnit_FirstInOrderTakesIt()
    {
        var id = OpenAnaSellShop();
        EnterGame(3, "Carla", 4, inventory: [new InventoryEntry(0, Gold, 1000)]);
        _sessions.Sends.Clear();
        var ana = EntityOf(1, _vila);

        Send(3, new ShopDeal(ana, id, 1, 1, 500));
        Send(2, new ShopDeal(ana, id, 1, 1, 500));
        Run();

        Assert.Equal(1, InventoryOf(3).Where(e => e.ItemId == Sword).Sum(e => e.Quantity));
        Assert.DoesNotContain(InventoryOf(2), e => e.ItemId == Sword);
        Assert.Equal([new ShopRejected(ShopRejectReason.SoldOut)], Sent<ShopRejected>(2));
        Assert.Equal(1, InventoryOf(1).Concat(InventoryOf(2)).Concat(InventoryOf(3)).Count(e => e.ItemId == Sword));
    }

    [Fact]
    public void DealAndDisconnectInTheSameStep_JointSaveBeforeTheIndividualOne()
    {
        var id = OpenAnaSellShop();

        Send(2, new ShopDeal(EntityOf(1, _vila), id, 0, 1, 10));
        Disconnect(2);
        Run();

        var group = Assert.Single(_saver.SubmittedTogether);
        Assert.Equal(3, _saver.Submitted.Count);
        Assert.Equal(group[0], _saver.Submitted[0]);
        Assert.Equal(group[1], _saver.Submitted[1]);
        Assert.Equal(group[1], _saver.Submitted[2]);
    }

    [Fact]
    public void WhoArrivesLater_GetsTheSignRightAfterTheAppearance()
    {
        OpenAnaSellShop();
        var ana = EntityOf(1, _vila);

        EnterGame(3, "Carla", 6);

        var toCarla = _sessions.SentTo(3);
        var appearance = Array.FindIndex(toCarla, m => m is EntityAppearance a && a.EntityId == ana);
        Assert.True(appearance >= 0);
        Assert.Equal(new ShopSign(ana, PlayerShopKind.Sell, "Barato"), toCarla[appearance + 1]);
    }

    [Fact]
    public void ShopCommands_FromASessionOutsideTheGame_AreIgnored()
    {
        OpenAnaSellShop();
        LogInOnly(4, "Duda");
        _sessions.Sends.Clear();

        Send(4, new ShopOpen(PlayerShopKind.Sell, "x", [new ShopListing(Tonic, 1, 1)]));
        Send(4, new ShopView(EntityOf(1, _vila)));
        Send(4, new ShopDeal(EntityOf(1, _vila), 1, 0, 1, 10));
        Send(4, new ShopClose());
        Run();

        Assert.Empty(Sent<ShopRejected>(4));
        Assert.Empty(Sent<ShopContents>(4));
        Assert.False(_step.Shops.HasShop(4));
        Assert.Equal(5, InventoryOf(1).Where(e => e.ItemId == Tonic).Sum(e => e.Quantity));
    }
}

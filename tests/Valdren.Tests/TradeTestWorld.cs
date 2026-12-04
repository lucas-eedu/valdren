using Valdren.Server;
using Valdren.Server.Network;
using Valdren.Server.World;
using Valdren.Shared;
using Valdren.Shared.ActionBar;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Mundo de teste da troca (#236) pelo <see cref="GameStep"/>, sem rede nem
/// banco: fila, handshake e zonas reais, rede e gravador que só registram.
/// </summary>
/// <remarks>
/// Zona <c>a</c> (20×5, entrada em (2, 2)) tem uma saída na coluna 19 para
/// <c>b</c> (1, 2); zona <c>b</c> (10×5) tem uma saída na coluna 9 para <c>a</c>.
/// </remarks>
public sealed class TradeTestWorld
{
    public const string Tonic = "tonico-de-cicatriz";
    public const string Sword = "espada-de-desbravador";
    public const int Tick = 50;

    private readonly CommandQueue _commands = new();
    private readonly FakeAccountAuthenticator _accounts;
    private readonly FakeCharacterRequests _characters;

    public TradeTestWorld()
    {
        var ids = new EntityIdAllocator();
        _accounts = new FakeAccountAuthenticator(_commands);
        _characters = new FakeCharacterRequests(_commands);
        var gate = new HandshakeGate(Clock, Sessions, _accounts, _characters);
        A = new Zone("a", Open(20, 5), 2, 2, Clock, Sessions, ids: ids, exits: [new ZoneExit(19, 0, 1, 5, "b", 1, 2)]);
        B = new Zone("b", Open(10, 5), 5, 2, Clock, Sessions, ids: ids, exits: [new ZoneExit(9, 0, 1, 5, "a", 2, 2)]);
        Step = new GameStep(
            _commands, gate, new GameWorld([A, B], "a", TextWriter.Null), Saver, Clock, TestGameData.Real, Sessions,
            utcNow: () => Now, log: Log);
    }

    public static DateTimeOffset Now { get; } = new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);

    public FakeClock Clock { get; } = new();

    public RecordingSessionControl Sessions { get; } = new();

    public RecordingSnapshotSink Saver { get; } = new();

    public StringWriter Log { get; } = new();

    public Zone A { get; }

    public Zone B { get; }

    public GameStep Step { get; }

    private static ZoneGrid Open(int width, int height) =>
        ZoneGrid.FromRows(Enumerable.Repeat(new string('.', width), height).ToArray());

    public void Send(long id, IMessage message) => Assert.True(_commands.TryWrite(IncomingCommand.Received(id, message)));

    public void Disconnect(long id) => Assert.True(_commands.TryWrite(IncomingCommand.Disconnected(id, "saiu")));

    public void Run(int milliseconds = Tick)
    {
        Clock.Advance(TimeSpan.FromMilliseconds(milliseconds));
        Step.Run();
    }

    /// <summary>Só o login da conta, sem entrar no mundo.</summary>
    public void LogInOnly(long id, string name, int x)
    {
        _characters.Seed(_accounts.IdOf(name), name, "a", x, 2);
        Assert.True(_commands.TryWrite(IncomingCommand.Connected(id)));
        Send(id, new ClientHello(Protocol.Version));
        Send(id, new LoginRequest(name, FakeAccountAuthenticator.GoodPassword));
        Run();
    }

    public void EnterGame(
        long id,
        string name,
        int x,
        string zoneId = "a",
        IReadOnlyList<InventoryEntry>? inventory = null,
        IReadOnlyList<ActionBarEntry>? actionBar = null,
        int? currentHp = null)
    {
        _characters.Seed(_accounts.IdOf(name), name, zoneId, x, 2, currentHp, inventory: inventory, actionBar: actionBar);
        Assert.True(_commands.TryWrite(IncomingCommand.Connected(id)));
        Send(id, new ClientHello(Protocol.Version));
        Send(id, new LoginRequest(name, FakeAccountAuthenticator.GoodPassword));
        Run();
        Send(id, new EnterWorldRequest(name));
        Run();
    }

    public int EntityOf(long sessionId, Zone zone)
    {
        Assert.True(zone.TryGetEntity(sessionId, out var info));
        return info.EntityId;
    }

    public T[] Sent<T>(long id) => Sessions.SentTo(id).OfType<T>().ToArray();

    public InventoryEntry[] InventoryOf(long sessionId)
    {
        Assert.True(Step.Online.TryGet(sessionId, out var character));
        return character.Inventory.ToEntries();
    }

    /// <summary>Soma de cada item no inventário e no equipamento das sessões.</summary>
    public Dictionary<string, int> Totals(params long[] sessionIds)
    {
        var totals = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var sessionId in sessionIds)
        {
            Assert.True(Step.Online.TryGet(sessionId, out var character));
            foreach (var entry in character.Inventory.ToEntries())
            {
                totals[entry.ItemId] = totals.GetValueOrDefault(entry.ItemId) + entry.Quantity;
            }

            foreach (var entry in character.Equipment.ToEntries())
            {
                totals[entry.ItemId] = totals.GetValueOrDefault(entry.ItemId) + 1;
            }
        }

        return totals;
    }

    /// <summary>
    /// Ana (1) e Brann (2) na zona a; Ana com 5 tônicos (e o tônico na barra),
    /// Brann com a espada; troca aberta, mensagens e cópias limpas.
    /// </summary>
    public void OpenTrade(int anaX = 2, int brannX = 3, int? anaHp = null)
    {
        EnterGame(
            1,
            "Ana",
            anaX,
            inventory: [new InventoryEntry(0, Tonic, 5)],
            actionBar: [new ActionBarEntry(3, ActionBarSlotKind.Item, Tonic, true)],
            currentHp: anaHp);
        EnterGame(2, "Brann", brannX, inventory: [new InventoryEntry(0, Sword, 1)]);
        Send(1, new TradeRequest(EntityOf(2, A), null));
        Run();
        Send(2, new TradeRequestResponse(true));
        Run();
        Assert.True(Step.Trades.IsTrading(1));
        Sessions.Sends.Clear();
        Saver.Submitted.Clear();
    }

    /// <summary>As duas ofertas (as dadas, ou Ana: 3 tônicos e Brann: a espada) e a confirmação de Ana na revisão 3.</summary>
    public void OfferBothAndConfirmAna(TradeOfferItem[]? ana = null, TradeOfferItem[]? brann = null)
    {
        Send(1, new TradeSetOffer(ana ?? [new TradeOfferItem(Tonic, 3)]));
        Send(2, new TradeSetOffer(brann ?? [new TradeOfferItem(Sword, 1)]));
        Send(1, new TradeConfirm(3));
        Run();
        Assert.Equal(3, Step.Trades.RevisionOf(1));
        Sessions.Sends.Clear();
    }
}

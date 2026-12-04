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
/// Barra de ação e uso de consumível no passo do ciclo (#233), sem rede nem
/// banco: o <see cref="ActionBarState"/> na entrada, as respostas a
/// <see cref="SetActionBarSlot"/> e <see cref="MoveActionBarSlot"/>, a skill
/// aprendida no primeiro espaço vazio, a barra na cópia de salvamento e o
/// <see cref="UseItem"/> (aceito, cada recusa e a recarga na troca de zona).
/// </summary>
/// <remarks>
/// Zona <c>a</c> (10×5, entrada em (7, 2)) tem uma saída na coluna 9 para
/// <c>b</c> (1, 2); zona <c>b</c> tem uma saída na coluna 0 para <c>a</c>.
/// </remarks>
public class ActionBarStepTests
{
    private const string Tonic = "tonico-de-cicatriz";
    private const string Infusion = "infusao-de-vigilia";
    private const string Sword = "espada-de-desbravador";
    private const int Tick = 50;

    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();
    private readonly CommandQueue _commands = new();
    private readonly EntityIdAllocator _ids = new();
    private readonly FakeAccountAuthenticator _accounts;
    private readonly FakeCharacterRequests _characters;
    private readonly RecordingSnapshotSink _saver = new();
    private readonly HandshakeGate _gate;
    private readonly Zone _a;
    private readonly Zone _b;
    private readonly GameStep _step;

    public ActionBarStepTests()
    {
        _accounts = new FakeAccountAuthenticator(_commands);
        _characters = new FakeCharacterRequests(_commands);
        _gate = new HandshakeGate(_clock, _sessions, _accounts, _characters);
        _a = new Zone("a", Open(10, 5), 7, 2, _clock, _sessions, ids: _ids, exits: [new ZoneExit(9, 0, 1, 5, "b", 1, 2)]);
        _b = new Zone("b", Open(10, 5), 5, 2, _clock, _sessions, ids: _ids, exits: [new ZoneExit(0, 0, 1, 5, "a", 8, 2)]);
        _step = new GameStep(
            _commands, _gate, new GameWorld([_a, _b], "a", TextWriter.Null), _saver, _clock, TestGameData.Real, _sessions);
    }

    private static ZoneGrid Open(int width, int height) =>
        ZoneGrid.FromRows(Enumerable.Repeat(new string('.', width), height).ToArray());

    private void Send(long id, IMessage message) => Assert.True(_commands.TryWrite(IncomingCommand.Received(id, message)));

    private void Run(int milliseconds = Tick)
    {
        _clock.Advance(TimeSpan.FromMilliseconds(milliseconds));
        _step.Run();
    }

    private void EnterGame(
        long id,
        string name,
        int? currentHp = null,
        int? currentMp = null,
        IReadOnlyList<string>? learned = null,
        IReadOnlyList<InventoryEntry>? inventory = null,
        IReadOnlyList<ActionBarEntry>? actionBar = null)
    {
        _characters.Seed(
            _accounts.IdOf(name),
            name,
            "a",
            7,
            2,
            currentHp,
            currentMp,
            inventory: inventory,
            learnedSkills: learned,
            actionBar: actionBar);
        Assert.True(_commands.TryWrite(IncomingCommand.Connected(id)));
        Send(id, new ClientHello(Protocol.Version));
        Send(id, new LoginRequest(name, FakeAccountAuthenticator.GoodPassword));
        Run();
        Send(id, new EnterWorldRequest(name));
        Run();
    }

    private T[] Sent<T>(long id) => _sessions.SentTo(id).OfType<T>().ToArray();

    private static ActionBarEntry SkillAt(int slot, string id, bool auto = false) => new(slot, ActionBarSlotKind.Skill, id, auto);

    private static ActionBarEntry ItemAt(int slot, string id, bool auto = false) => new(slot, ActionBarSlotKind.Item, id, auto);

    // Entrada

    [Fact]
    public void EnterWorld_SendsActionBarStateRightAfterTheInventory_WithTheDefaultBar()
    {
        EnterGame(1, "Ana", learned: ["postura-de-muralha", "talho-firme"]);

        var sent = _sessions.SentTo(1);
        var inventory = Array.FindIndex(sent, m => m is InventoryState);
        Assert.True(inventory >= 0);
        Assert.Equal(
            new ActionBarState([SkillAt(0, "talho-firme"), SkillAt(1, "postura-de-muralha")]),
            sent[inventory + 1]);
        Assert.IsType<ActiveQuests>(sent[inventory + 2]);
        Assert.Single(sent.OfType<ActionBarState>());
    }

    [Fact]
    public void EnterWorld_WithASavedBar_SendsIt_WithoutTheInvalidEntries()
    {
        EnterGame(
            1,
            "Ana",
            learned: ["talho-firme"],
            actionBar: [ItemAt(12, Tonic, true), SkillAt(3, "talho-firme"), SkillAt(4, "seta-de-brasa"), ItemAt(5, Sword)]);

        Assert.Equal(
            new ActionBarState([SkillAt(3, "talho-firme"), ItemAt(12, Tonic, true)]),
            Assert.Single(Sent<ActionBarState>(1)));
    }

    [Fact]
    public void EnterWorld_WithAnEmptySavedBar_KeepsItEmpty()
    {
        EnterGame(1, "Ana", learned: ["talho-firme"], actionBar: []);

        Assert.Equal(new ActionBarState([]), Assert.Single(Sent<ActionBarState>(1)));
    }

    // SetActionBarSlot

    [Fact]
    public void SetSlot_Accepted_SendsTheChangedSlot()
    {
        EnterGame(1, "Ana", learned: ["talho-firme"]);
        _sessions.Sends.Clear();

        Send(1, new SetActionBarSlot(12, ActionBarSlotKind.Item, Tonic, true));
        Run();

        Assert.Equal([new ActionBarSlotChanged(12, ActionBarSlotKind.Item, Tonic, true)], Sent<ActionBarSlotChanged>(1));
        Assert.True(_step.Online.TryGet(1, out var online));
        Assert.Equal(ItemAt(12, Tonic, true), online.ActionBar.SlotAt(12));
    }

    [Fact]
    public void SetSlot_SameSkillElsewhere_SendsBothSlots()
    {
        EnterGame(1, "Ana", learned: ["talho-firme"]);
        _sessions.Sends.Clear();

        Send(1, new SetActionBarSlot(20, ActionBarSlotKind.Skill, "talho-firme", false));
        Run();

        Assert.Equal(
            [
                new ActionBarSlotChanged(20, ActionBarSlotKind.Skill, "talho-firme", false),
                new ActionBarSlotChanged(0, ActionBarSlotKind.Empty, string.Empty, false),
            ],
            Sent<ActionBarSlotChanged>(1));
    }

    [Theory]
    [InlineData(ActionBarSlotKind.Skill, "pancada-de-escudo")] // não aprendida
    [InlineData(ActionBarSlotKind.Skill, "seta-de-brasa")] // de outra classe
    [InlineData(ActionBarSlotKind.Skill, "nao-existe")]
    [InlineData(ActionBarSlotKind.Item, Sword)] // não é consumível
    [InlineData(ActionBarSlotKind.Item, "nao-existe")]
    [InlineData((ActionBarSlotKind)9, Tonic)] // tipo fora do enum
    public void SetSlot_Refused_SendsTheCurrentValue(ActionBarSlotKind kind, string refId)
    {
        EnterGame(1, "Ana", learned: ["talho-firme"]);
        _sessions.Sends.Clear();

        Send(1, new SetActionBarSlot(0, kind, refId, true));
        Run();

        Assert.Equal([new ActionBarSlotChanged(0, ActionBarSlotKind.Skill, "talho-firme", false)], Sent<ActionBarSlotChanged>(1));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(24)]
    public void SetSlot_OutOfRange_IsIgnoredWithoutAnswer(int slot)
    {
        EnterGame(1, "Ana", learned: ["talho-firme"]);
        _sessions.Sends.Clear();

        Send(1, new SetActionBarSlot(slot, ActionBarSlotKind.Item, Tonic, false));
        Run();

        Assert.Empty(Sent<ActionBarSlotChanged>(1));
        Assert.Empty(_sessions.Disconnects);
    }

    [Fact]
    public void SetSlot_Empty_ClearsTheSlot()
    {
        EnterGame(1, "Ana", learned: ["talho-firme"]);
        _sessions.Sends.Clear();

        Send(1, new SetActionBarSlot(0, ActionBarSlotKind.Empty, string.Empty, false));
        Run();

        Assert.Equal([new ActionBarSlotChanged(0, ActionBarSlotKind.Empty, string.Empty, false)], Sent<ActionBarSlotChanged>(1));
    }

    // MoveActionBarSlot

    [Fact]
    public void MoveSlot_SwapsAndSendsBoth()
    {
        EnterGame(1, "Ana", learned: ["talho-firme"], actionBar: [SkillAt(0, "talho-firme"), ItemAt(7, Tonic, true)]);
        _sessions.Sends.Clear();

        Send(1, new MoveActionBarSlot(0, 7));
        Run();

        Assert.Equal(
            [
                new ActionBarSlotChanged(0, ActionBarSlotKind.Item, Tonic, true),
                new ActionBarSlotChanged(7, ActionBarSlotKind.Skill, "talho-firme", false),
            ],
            Sent<ActionBarSlotChanged>(1));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-1, 3)]
    [InlineData(3, 24)]
    public void MoveSlot_Invalid_IsIgnoredWithoutAnswer(int from, int to)
    {
        EnterGame(1, "Ana", learned: ["talho-firme"]);
        _sessions.Sends.Clear();

        Send(1, new MoveActionBarSlot(from, to));
        Run();

        Assert.Empty(Sent<ActionBarSlotChanged>(1));
    }

    // Skill aprendida com o mestre

    /// <summary>
    /// Mundo com o Bram (mestre do DK) e a Ana, DK nível 5 que sabe o Talho
    /// Firme, com a barra salva: Talho no espaço 0 e tônico no 2.
    /// </summary>
    private (GameStep Step, Zone Zone, RecordingSessionControl Sessions, Action<IMessage> Send, Action Run) MastersWorld()
    {
        var commands = new CommandQueue();
        var accounts = new FakeAccountAuthenticator(commands);
        var characters = new FakeCharacterRequests(commands);
        var sessions = new RecordingSessionControl();
        var gate = new HandshakeGate(_clock, sessions, accounts, characters);
        var zone = Zone.FromMap(
            "zona-dos-mestres",
            MonsterTestWorld.Map(
                MonsterTestWorld.Open(40, 20),
                [
                    new ZonePoint(10, 10, ZonePointType.Npc, "mestre-bram"),
                    new ZonePoint(2, 2, ZonePointType.Entry, "entrada"),
                ]),
            _clock,
            sessions,
            ids: new EntityIdAllocator(),
            random: new FixedCombatRandom(10),
            gameData: TestGameData.Real,
            behaviorRandom: new FixedCombatRandom(0));
        var step = new GameStep(
            commands, gate, new GameWorld([zone], "zona-dos-mestres", TextWriter.Null), _saver, _clock, TestGameData.Real, sessions);
        void SendTo(IMessage message) => Assert.True(commands.TryWrite(IncomingCommand.Received(1, message)));
        void RunStep()
        {
            _clock.Advance(TimeSpan.FromMilliseconds(Tick));
            step.Run();
        }

        // Espaço 0 ocupado e espaço 1 vazio: a skill nova vai ao 1.
        characters.Seed(
            accounts.IdOf("Ana"),
            "Ana",
            "zona-dos-mestres",
            12,
            10,
            level: 5,
            learnedSkills: ["talho-firme"],
            actionBar: [SkillAt(0, "talho-firme"), ItemAt(2, Tonic)]);
        Assert.True(commands.TryWrite(IncomingCommand.Connected(1)));
        SendTo(new ClientHello(Protocol.Version));
        SendTo(new LoginRequest("Ana", FakeAccountAuthenticator.GoodPassword));
        RunStep();
        SendTo(new EnterWorldRequest("Ana"));
        RunStep();
        sessions.Sends.Clear();
        return (step, zone, sessions, SendTo, RunStep);
    }

    [Fact]
    public void LearnedSkill_GoesToTheFirstEmptySlot()
    {
        var (step, zone, sessions, send, run) = MastersWorld();

        send(new InteractWithEntity(Assert.Single(zone.NpcEntityIds)));
        send(new ChooseDialogOption(0));
        run();

        // Espaço 0 ocupado e espaço 1 vazio: a skill nova vai ao 1.
        Assert.Contains(new SkillLearned("postura-de-muralha"), sessions.SentTo(1));
        Assert.Equal(
            [new ActionBarSlotChanged(1, ActionBarSlotKind.Skill, "postura-de-muralha", false)],
            sessions.SentTo(1).OfType<ActionBarSlotChanged>());
        Assert.True(step.Online.TryGet(1, out var online));
        Assert.Equal(SkillAt(1, "postura-de-muralha"), online.ActionBar.SlotAt(1));
    }

    [Fact]
    public void SkillLearnedInTheZone_CountsBeforeItReachesTheCharacter_AndIsNotPlacedTwice()
    {
        var (step, zone, sessions, send, run) = MastersWorld();

        // Aprende e pede o espaço 23 no mesmo passo: a zona já sabe, o personagem ainda não.
        send(new InteractWithEntity(Assert.Single(zone.NpcEntityIds)));
        send(new ChooseDialogOption(0));
        send(new SetActionBarSlot(23, ActionBarSlotKind.Skill, "postura-de-muralha", true));
        run();

        Assert.Equal(
            [new ActionBarSlotChanged(23, ActionBarSlotKind.Skill, "postura-de-muralha", true)],
            sessions.SentTo(1).OfType<ActionBarSlotChanged>());
        Assert.True(step.Online.TryGet(1, out var online));
        Assert.Equal(23, online.ActionBar.IndexOf(ActionBarSlotKind.Skill, "postura-de-muralha"));
        Assert.True(online.ActionBar.SlotAt(1).IsEmpty);
    }

    // Cópia de salvamento

    [Fact]
    public void Snapshot_CarriesTheBar_WithoutSavingRightAway()
    {
        EnterGame(1, "Ana", learned: ["talho-firme"]);
        Send(1, new SetActionBarSlot(12, ActionBarSlotKind.Item, Tonic, true));
        Run();
        Assert.Empty(_saver.Submitted);

        Assert.True(_commands.TryWrite(IncomingCommand.Disconnected(1, "saiu")));
        Run();

        Assert.Equal([SkillAt(0, "talho-firme"), ItemAt(12, Tonic, true)], Assert.Single(_saver.Submitted).ActionBar);
    }

    // UseItem

    [Fact]
    public void UseItem_Accepted_RemovesOne_Restores_AndSendsItemUsedAndStatus()
    {
        EnterGame(1, "Ana", currentHp: 30, inventory: [new InventoryEntry(4, Tonic, 2)]);
        _sessions.Sends.Clear();

        Send(1, new UseItem(Tonic));
        Run();

        Assert.Equal([new InventorySlotChanged(4, Tonic, 1)], Sent<InventorySlotChanged>(1));
        Assert.Equal([new ItemUsed(Tonic, 10000)], Sent<ItemUsed>(1));
        Assert.Equal(90, Assert.Single(Sent<PlayerStatus>(1)).CurrentHp);
        Assert.Empty(Sent<ItemUseRejected>(1));
        Assert.True(_step.Online.TryGet(1, out var online));
        Assert.Equal(90, online.Vitals.CurrentHp);
        Assert.Equal([new InventoryEntry(4, Tonic, 1)], online.Inventory.ToEntries());
    }

    [Fact]
    public void UseItem_StopsAtTheMaximum_AndTheLastUnitEmptiesTheSlot()
    {
        EnterGame(1, "Ana", currentHp: 110, inventory: [new InventoryEntry(0, Tonic, 1)]);
        _sessions.Sends.Clear();

        Send(1, new UseItem(Tonic));
        Run();

        Assert.Equal([new InventorySlotChanged(0, string.Empty, 0)], Sent<InventorySlotChanged>(1));
        Assert.Equal(120, Assert.Single(Sent<PlayerStatus>(1)).CurrentHp);
    }

    [Fact]
    public void UseItem_Mana_RestoresMana()
    {
        EnterGame(1, "Ana", currentMp: 0, inventory: [new InventoryEntry(0, Infusion, 3)]);
        _sessions.Sends.Clear();

        Send(1, new UseItem(Infusion));
        Run();

        Assert.Equal(30, Assert.Single(Sent<PlayerStatus>(1)).CurrentMp);
    }

    [Theory]
    [InlineData(Sword, ItemUseRejectReason.NotUsable)]
    [InlineData("pedra-com-marca", ItemUseRejectReason.NotUsable)]
    [InlineData("nao-existe", ItemUseRejectReason.NotUsable)]
    [InlineData(Infusion, ItemUseRejectReason.NotInInventory)]
    public void UseItem_Refused_SpendsNothing(string itemId, ItemUseRejectReason reason)
    {
        EnterGame(
            1,
            "Ana",
            currentHp: 30,
            inventory: [new InventoryEntry(0, Tonic, 2), new InventoryEntry(1, Sword, 1), new InventoryEntry(2, "pedra-com-marca", 1)]);
        _sessions.Sends.Clear();

        Send(1, new UseItem(itemId));
        Run();

        Assert.Equal([new ItemUseRejected(itemId, reason)], Sent<ItemUseRejected>(1));
        Assert.Empty(Sent<InventorySlotChanged>(1));
        Assert.Empty(Sent<ItemUsed>(1));
    }

    [Fact]
    public void UseItem_FullHp_IsAlreadyFull_AndSpendsNothing()
    {
        EnterGame(1, "Ana", inventory: [new InventoryEntry(0, Tonic, 2)]);
        _sessions.Sends.Clear();

        Send(1, new UseItem(Tonic));
        Run();

        Assert.Equal([new ItemUseRejected(Tonic, ItemUseRejectReason.AlreadyFull)], Sent<ItemUseRejected>(1));
        Assert.True(_step.Online.TryGet(1, out var online));
        Assert.Equal(2, online.Inventory.CountOf(Tonic));
    }

    [Fact]
    public void UseItem_Twice_SecondIsOnCooldown_UntilItEnds()
    {
        EnterGame(1, "Ana", currentHp: 10, inventory: [new InventoryEntry(0, Tonic, 5)]);
        Send(1, new UseItem(Tonic));
        Run();
        _sessions.Sends.Clear();

        Send(1, new UseItem(Tonic));
        Run();
        Assert.Equal([new ItemUseRejected(Tonic, ItemUseRejectReason.OnCooldown)], Sent<ItemUseRejected>(1));

        // A recarga é por item: a infusão não está em recarga (nem no inventário).
        Send(1, new UseItem(Infusion));
        Run();
        Assert.Equal(ItemUseRejectReason.NotInInventory, Sent<ItemUseRejected>(1)[^1].Reason);

        _sessions.Sends.Clear();
        Run(10000);
        Send(1, new UseItem(Tonic));
        Run();
        Assert.Equal([new ItemUsed(Tonic, 10000)], Sent<ItemUsed>(1));
    }

    [Fact]
    public void UseItem_CooldownSurvivesTheZoneChange()
    {
        EnterGame(1, "Ana", currentHp: 10, inventory: [new InventoryEntry(0, Tonic, 5)]);
        Send(1, new UseItem(Tonic));
        Run();

        // Caminha até a saída leste da zona a.
        Send(1, new MoveIntent(Direction.East));
        for (var i = 0; i < 40 && !_b.HasSession(1); i++)
        {
            Run();
        }

        Assert.True(_b.HasSession(1));
        Send(1, new MoveIntent(Direction.None));
        Run();
        _sessions.Sends.Clear();

        Send(1, new UseItem(Tonic));
        Run();

        Assert.Equal([new ItemUseRejected(Tonic, ItemUseRejectReason.OnCooldown)], Sent<ItemUseRejected>(1));
    }
}

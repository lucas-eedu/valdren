using Valdren.Server;
using Valdren.Server.Network;
using Valdren.Server.World;
using Valdren.Shared;
using Valdren.Shared.Appearance;
using Valdren.Shared.Data;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;

namespace Valdren.Tests;

/// <summary>
/// Equipamento no passo do ciclo, sem rede nem banco: atributos com os bônus
/// na entrada, <see cref="EquipItem"/> e <see cref="UnequipItem"/> com um
/// <see cref="InventorySlotChanged"/> por espaço mudado, o
/// <see cref="EntityAppearance"/> a quem vê, o <see cref="PlayerStatus"/> sem
/// cura, o <see cref="EquipmentRejected"/> em toda recusa e a cópia de
/// salvamento com o equipamento.
/// </summary>
public class EquipmentStepTests
{
    private const string Sword = "espada-de-desbravador";
    private const string Bow = "arco-de-freixo";
    private const string Vest = "gibao-de-tharn";
    private const string Stone = "pedra-com-marca";

    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();
    private readonly CommandQueue _commands = new();
    private readonly FakeAccountAuthenticator _accounts;
    private readonly FakeCharacterRequests _characters;
    private readonly RecordingSnapshotSink _saver = new();
    private readonly HandshakeGate _gate;
    private readonly Zone _zone;
    private readonly GameStep _step;

    public EquipmentStepTests()
    {
        _accounts = new FakeAccountAuthenticator(_commands);
        _characters = new FakeCharacterRequests(_commands);
        _gate = new HandshakeGate(_clock, _sessions, _accounts, _characters);
        _zone = new Zone("zona-de-teste", TestZone.Grid, TestZone.EntryX, TestZone.EntryY, _clock, _sessions);
        _step = new GameStep(
            _commands, _gate, new GameWorld([_zone], "zona-de-teste", TextWriter.Null), _saver, _clock,
            TestGameData.Real, _sessions, utcNow: () => Now);
    }

    private static DateTimeOffset Now { get; } = new(2026, 12, 2, 17, 0, 0, TimeSpan.Zero);

    /// <summary>DK nível 1 sem nada equipado, cheio.</summary>
    private static PlayerStatus BareDk { get; } = new(1, 0, 120, 120, 30, 30, 12, 2, 10, 6, 1500, 1, 20, 5);

    private void Send(long id, IMessage message) => Assert.True(_commands.TryWrite(IncomingCommand.Received(id, message)));

    private void Run(int milliseconds = 50)
    {
        _clock.Advance(TimeSpan.FromMilliseconds(milliseconds));
        _step.Run();
    }

    private void LogIn(long id, string name)
    {
        Assert.True(_commands.TryWrite(IncomingCommand.Connected(id)));
        Send(id, new ClientHello(Protocol.Version));
        Send(id, new LoginRequest(name, FakeAccountAuthenticator.GoodPassword));
        Run();
    }

    private long EnterGame(
        long id,
        string name,
        InventoryEntry[]? inventory = null,
        EquipmentEntry[]? equipment = null,
        string classId = "dk",
        CharacterLook? look = null)
    {
        var characterId = _characters.Seed(
            _accounts.IdOf(name), name, classId: classId, inventory: inventory, equipment: equipment, look: look);
        LogIn(id, name);
        Send(id, new EnterWorldRequest(name));
        Run();
        return characterId;
    }

    private int EntityOf(long session)
    {
        Assert.True(_zone.TryGetEntity(session, out var entity));
        return entity.EntityId;
    }

    private static string[] Appearance(params (EquipmentSlot Slot, string ItemId)[] items)
    {
        var slots = Equipment.EmptyAppearance();
        foreach (var (slot, itemId) in items)
        {
            slots[(int)slot] = itemId;
        }

        return slots;
    }

    // Entrada

    [Fact]
    public void EnterWorld_StatsIncludeTheBonusesAndAppearanceComesRightAfterTheSpawn()
    {
        EnterGame(1, "Ana", equipment: [new(EquipmentSlot.MainHand, Sword), new(EquipmentSlot.Chest, Vest)]);

        var sent = _sessions.SentTo(1);
        var spawned = Array.FindIndex(sent, m => m is EntitySpawned { EntityId: 1 });
        Assert.Equal(
            new EntityAppearance(
                1, Appearance((EquipmentSlot.MainHand, Sword), (EquipmentSlot.Chest, Vest)), CharacterLookDefaults.Look),
            sent[spawned + 1]);

        // DK nível 1 com espada (+3 de ataque físico) e gibão (+10 de vida, +2 de defesa física), cheio.
        Assert.Equal(
            BareDk with { CurrentHp = 130, MaxHp = 130, PhysicalAttack = 15, PhysicalDefense = 12 },
            Assert.Single(sent.OfType<PlayerStatus>()));
    }

    [Fact]
    public void EnterWorld_OtherPlayerSeesTheAppearanceRightAfterTheSpawn()
    {
        EnterGame(1, "Ana");
        _sessions.Sends.Clear();

        EnterGame(2, "Brann", equipment: [new(EquipmentSlot.Chest, Vest)], look: TestAppearance.Other);

        Assert.Equal(
            new IServerMessage[]
            {
                new EntitySpawned(2, "Brann", 3, 3),
                new EntityAppearance(2, Appearance((EquipmentSlot.Chest, Vest)), TestAppearance.Other),
            },
            _sessions.SentTo(1));
    }

    [Fact]
    public void Equip_KeepsTheLookInTheNewAppearance()
    {
        EnterGame(1, "Ana", inventory: [new(0, Vest, 1)], look: TestAppearance.Other);
        EnterGame(2, "Brann");
        var ana = EntityOf(1);
        _sessions.Sends.Clear();

        Send(1, new EquipItem(0, EquipmentSlot.Chest));
        Run();

        var expected = new EntityAppearance(ana, Appearance((EquipmentSlot.Chest, Vest)), TestAppearance.Other);
        Assert.Contains(expected, _sessions.SentTo(1));
        Assert.Equal(new IServerMessage[] { expected }, _sessions.SentTo(2));
    }

    [Fact]
    public void EnterWorld_InvalidEquipment_ClosesSessionWithoutJoining()
    {
        EnterGame(1, "Ana", equipment: [new(EquipmentSlot.Helmet, Vest)]);

        Assert.False(_zone.HasSession(1));
        Assert.Equal(0, _step.Online.Count);
        Assert.Single(_sessions.Disconnects);
    }

    // Equipar e desequipar

    [Fact]
    public void Equip_SendsSlotChangeAppearanceToViewersAndStatusWithoutHealing()
    {
        EnterGame(1, "Ana", inventory: [new(0, Vest, 1)]);
        EnterGame(2, "Brann");
        var ana = EntityOf(1);
        _sessions.Sends.Clear();

        Send(1, new EquipItem(0, EquipmentSlot.Chest));
        Run();

        var appearance = new EntityAppearance(ana, Appearance((EquipmentSlot.Chest, Vest)), CharacterLookDefaults.Look);
        Assert.Equal(
            new IServerMessage[]
            {
                new InventorySlotChanged(0, string.Empty, 0),
                appearance,
                BareDk with { MaxHp = 130, PhysicalDefense = 12 },
            },
            _sessions.SentTo(1));
        Assert.Equal(new IServerMessage[] { appearance }, _sessions.SentTo(2));
        Assert.True(_step.Online.TryGet(1, out var character));
        Assert.Equal((120, 130), (character.Vitals.CurrentHp, character.Vitals.MaxHp));
        Assert.Equal([new EquipmentEntry(EquipmentSlot.Chest, Vest)], character.Equipment.ToEntries());
        Assert.Empty(character.Inventory.ToEntries());
    }

    [Fact]
    public void Unequip_CutsCurrentHpToTheNewMaxAndSendsTheItemSlot()
    {
        EnterGame(1, "Ana", inventory: [new(0, Stone, 3)], equipment: [new(EquipmentSlot.Chest, Vest)]);
        var ana = EntityOf(1);
        _sessions.Sends.Clear();

        Send(1, new UnequipItem(EquipmentSlot.Chest));
        Run();

        Assert.Equal(
            new IServerMessage[]
            {
                new InventorySlotChanged(1, Vest, 1),
                TestAppearance.Empty(ana),
                BareDk,
            },
            _sessions.SentTo(1));
        Assert.True(_zone.TryGetEntity(1, out var entity));
        Assert.Equal((120, 120), (entity.CurrentHp!.Value, entity.MaxHp!.Value));
    }

    [Fact]
    public void UnequipThenEquipAgain_SendsTheSameSlotBackAndForth()
    {
        EnterGame(1, "Ana", equipment: [new(EquipmentSlot.Chest, Vest)]);
        _sessions.Sends.Clear();

        Send(1, new UnequipItem(EquipmentSlot.Chest));
        Run();
        Send(1, new EquipItem(0, EquipmentSlot.Chest));
        Run();

        Assert.Equal(
            [new InventorySlotChanged(0, Vest, 1), new InventorySlotChanged(0, string.Empty, 0)],
            _sessions.SentTo(1).OfType<InventorySlotChanged>().ToArray());
        Assert.Equal(2, _sessions.SentTo(1).OfType<EntityAppearance>().Count());
    }

    // Recusas

    public static TheoryData<IMessage, EquipmentRejectReason> Refusals => new()
    {
        { new EquipItem(-1, EquipmentSlot.MainHand), EquipmentRejectReason.InvalidSlot },
        { new EquipItem(0, (EquipmentSlot)8), EquipmentRejectReason.InvalidSlot },
        { new EquipItem(9, EquipmentSlot.MainHand), EquipmentRejectReason.EmptySource },
        { new EquipItem(2, EquipmentSlot.Chest), EquipmentRejectReason.NotEquipment },
        { new EquipItem(0, EquipmentSlot.OffHand), EquipmentRejectReason.WrongSlot },
        { new EquipItem(1, EquipmentSlot.MainHand), EquipmentRejectReason.WrongClass },
        { new UnequipItem(EquipmentSlot.Helmet), EquipmentRejectReason.EmptySource },
        { new UnequipItem((EquipmentSlot)8), EquipmentRejectReason.InvalidSlot },
    };

    [Theory]
    [MemberData(nameof(Refusals))]
    public void Refused_AnswersWithTheReasonAndChangesNothing(IMessage request, EquipmentRejectReason reason)
    {
        EnterGame(
            1,
            "Ana",
            inventory: [new(0, Sword, 1), new(1, Bow, 1), new(2, Stone, 5)],
            equipment: [new(EquipmentSlot.Chest, Vest)]);
        Assert.True(_step.Online.TryGet(1, out var character));
        var inventoryBefore = character.Inventory.ToEntries();
        var equipmentBefore = character.Equipment.ToEntries();
        _sessions.Sends.Clear();

        Send(1, request);
        Run();

        Assert.Equal(new IServerMessage[] { new EquipmentRejected(reason) }, _sessions.SentTo(1));
        Assert.Equal(inventoryBefore, character.Inventory.ToEntries());
        Assert.Equal(equipmentBefore, character.Equipment.ToEntries());
    }

    [Fact]
    public void LevelTooLow_IsRefused()
    {
        EnterGame(1, "Ana", inventory: [new(0, "capa-de-viagem", 1)]);
        _sessions.Sends.Clear();

        Send(1, new EquipItem(0, EquipmentSlot.Cloak));
        Run();

        Assert.Equal(new IServerMessage[] { new EquipmentRejected(EquipmentRejectReason.LevelTooLow) }, _sessions.SentTo(1));
    }

    [Fact]
    public void DeadPlayer_IsRefusedWithDead()
    {
        EnterGame(1, "Ana", inventory: [new(0, Vest, 1)], equipment: [new(EquipmentSlot.MainHand, Sword)]);
        Assert.True(_step.Online.TryGet(1, out var character));
        character.Vitals.TakeDamage(10_000);
        _sessions.Sends.Clear();

        Send(1, new EquipItem(0, EquipmentSlot.Chest));
        Send(1, new UnequipItem(EquipmentSlot.MainHand));
        Run();

        Assert.Equal(
            new IServerMessage[]
            {
                new EquipmentRejected(EquipmentRejectReason.Dead),
                new EquipmentRejected(EquipmentRejectReason.Dead),
            },
            _sessions.SentTo(1));
        Assert.Equal([new EquipmentEntry(EquipmentSlot.MainHand, Sword)], character.Equipment.ToEntries());
    }

    [Fact]
    public void SessionOutsideTheGame_GetsNoEquipmentAnswer()
    {
        // Na seleção de personagem o handshake trata a mensagem (fecha a
        // sessão); o passo nunca responde equipamento a quem não está no jogo.
        LogIn(1, "Ana");
        _sessions.Sends.Clear();

        Send(1, new EquipItem(0, EquipmentSlot.Chest));
        Send(1, new UnequipItem(EquipmentSlot.Chest));
        Run();

        Assert.DoesNotContain(_sessions.SentTo(1), m => m is EquipmentRejected or InventorySlotChanged or EntityAppearance);
        Assert.Equal(0, _step.Online.Count);
    }

    // Gravação

    [Fact]
    public void Equip_DoesNotSaveRightAwayAndTheSnapshotCarriesTheEquipment()
    {
        var anaId = EnterGame(1, "Ana", inventory: [new(0, Vest, 1), new(3, Stone, 2)]);

        Send(1, new EquipItem(0, EquipmentSlot.Chest));
        Run();
        Assert.Empty(_saver.Submitted);

        Assert.Equal(1, _step.SnapshotAll());
        var snapshot = Assert.Single(_saver.Submitted);
        Assert.Equal(anaId, snapshot.CharacterId);
        Assert.Equal([new InventoryEntry(3, Stone, 2)], snapshot.Inventory);
        Assert.Equal([new EquipmentEntry(EquipmentSlot.Chest, Vest)], snapshot.Equipment);
        Assert.Equal(120, snapshot.CurrentHp);
    }

    [Fact]
    public void ZoneTransferState_CarriesTheAppearance()
    {
        EnterGame(1, "Ana", equipment: [new(EquipmentSlot.Chest, Vest)]);

        Assert.True(_zone.TryGetTransferState(1, out var combat, out _));

        Assert.Equal(Appearance((EquipmentSlot.Chest, Vest)), combat!.Appearance);
    }
}
